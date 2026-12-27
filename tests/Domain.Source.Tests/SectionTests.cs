using Domain.Source.Checking;
using Domain.Source.Prose;
using Domain.Source.Rendering;

namespace Domain.Source.Tests;

/// <summary>Milestone 3's chapter layout: paragraphs.txt, section and sidebar files, and migrate.</summary>
public class SectionTests
{
    /// <summary>Adds a chapter in the first layout (passage files) to a copy of the repo.</summary>
    static string WithPassageChapter()
    {
        var root = TestRepo.Copy();
        var dir = Path.Combine(root, "text", "ch09-old");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "chapter.yaml"), "# An old-layout chapter.\nid: chapter.old\nnumber: 9\ntitle: The Old Way\npassages:\n  - first\n  - second\n");
        File.WriteAllText(Path.Combine(dir, "first.passage"), """
            ---
            id: passage.old.first
            ---
            # The Old Way ^h.old-way

            <!-- a note to self -->

            Opening words about @[domain.body],
            over two lines. ^p.old1

            ::: sidebar ^p.old2
            A sidebar paragraph. ^p.old3

            A second one, with no ID yet.
            :::

            - one
            - two ^p.old4
            """.Replace("            ", ""));
        File.WriteAllText(Path.Combine(dir, "second.passage"), """
            ---
            id: passage.old.second
            ---
            ## Second ^sec.old.second

            :::: table ^p.old5
            ::: cell ^p.old6
            - **A:** cell text ^p.old7
            :::
            ::::

            ::: endnote ^p.old8
            An end note. ^p.old9
            :::
            """.Replace("            ", ""));
        var pub = Path.Combine(root, BookLoader.PublicationPath(root)!);
        YamlLines.InsertInList(pub, "chapters", "ch09-old", "ch03-marshall");
        return root;
    }

    static string ChapterHtml(string root, string id)
    {
        var html = HtmlRenderer.RenderPage(SourceRepo.Load(root));
        var start = html.IndexOf($"<section class=\"chapter\" id=\"{id}\"", StringComparison.Ordinal);
        return html[start..html.IndexOf("</section>", start, StringComparison.Ordinal)];
    }

    [Fact]
    public void Migrate_moves_passages_to_sections_and_draws_the_same_page()
    {
        var root = WithPassageChapter();
        var before = ChapterHtml(root, "chapter.old");
        var report = Migrator.Run(root);
        Assert.Equal(1, report.IdsAdded);

        var dir = Path.Combine(root, "text", "ch09-old");
        Assert.Equal(2, Directory.GetFiles(Path.Combine(dir, "sections")).Length);
        Assert.Equal(2, Directory.GetFiles(Path.Combine(dir, "sidebars")).Length);   // the sidebar and the end note; the table stays a box
        Assert.False(File.Exists(Path.Combine(dir, "first.passage")));
        Assert.Contains("sections:\n  - first\n  - second", File.ReadAllText(Path.Combine(dir, "chapter.yaml")));
        var para = File.ReadAllText(Path.Combine(dir, "paragraphs.txt"));
        Assert.Contains("Opening words about @[domain.body],\nover two lines. ^p.old1", para);   // text exactly as written
        Assert.Contains("<!-- a note to self -->", para);
        Assert.Contains(":::: table ^p.old5", para);
        Assert.DoesNotContain("::: sidebar", para);
        Assert.Contains("id: p.old2\nname: The Old Way sidebar\npreset: sidebar\nblocks:\n  - p.old3\n  - p.",
                        File.ReadAllText(Path.Combine(dir, "sidebars", "first-sidebar.sidebar")));
        Assert.Contains("id: passage.old.first\nname: The Old Way\nblocks:\n  - h.old-way\n  - p.old1\n  - p.old2\n  - p.old4\n",
                        File.ReadAllText(Path.Combine(dir, "sections", "first.section")));

        var repo = SourceRepo.Load(root);
        var check = Checker.Check(repo);
        Assert.DoesNotContain(check.Diagnostics, TestRepo.IsNew);
        Assert.Empty(check.MissingIds);
        // The block that had no ID got one in migrate, so the only change on the page is that ID.
        var after = ChapterHtml(root, "chapter.old");
        var newId = repo.Book.Chapters.Single(c => c.Id == "chapter.old").Sidebars.Single(s => s.Id == "p.old2").BlockIds[1];
        Assert.Equal(before.Replace("<p class=\"body\">A second one", $"<p class=\"body\" id=\"{newId}\">A second one"), after);
    }

    [Fact]
    public void Migrate_has_nothing_to_do_twice()
    {
        var root = WithPassageChapter();
        Migrator.Run(root);
        Assert.Throws<InvalidOperationException>(() => Migrator.Run(root));
    }

    [Fact]
    public void The_old_publication_file_name_still_loads()
    {
        var root = TestRepo.Copy();
        var pub = Path.Combine(root, "text", "publication.yaml");
        if (File.Exists(pub)) File.Move(pub, Path.Combine(root, "text", "book.yaml"));
        var repo = SourceRepo.Load(root);
        Assert.Equal(3, repo.Book.Chapters.Count);
        Assert.Equal("text/book.yaml", repo.Book.File);
    }

    [Fact]
    public void Check_reports_what_a_section_lists_wrong()
    {
        var root = WithPassageChapter();
        Migrator.Run(root);
        var dir = Path.Combine(root, "text", "ch09-old");
        var first = Path.Combine(dir, "sections", "first.section");
        File.AppendAllText(first, "  - p.nope\n  - p.old5\n  - p.old7\n");
        File.WriteAllText(Path.Combine(dir, "sections", "spare.section"), "id: passage.old.spare\nblocks: []\n");
        File.WriteAllText(Path.Combine(dir, "sidebars", "unused.sidebar"), "id: p.oldx\nblocks: []\n");

        var diags = Checker.Check(SourceRepo.Load(root)).Diagnostics;
        Assert.Contains(diags, d => d.Severity == Severity.Error && d.Message.Contains("p.nope isn't a paragraph in text/ch09-old/paragraphs.txt"));
        Assert.Contains(diags, d => d.Severity == Severity.Error && d.Message.Contains("p.old5 is already listed in text/ch09-old/sections/second.section")
                                                                 || d.Message.Contains("p.old5 is already listed in text/ch09-old/sections/first.section"));
        Assert.Contains(diags, d => d.Severity == Severity.Error && d.Message.Contains("p.old7 sits inside a box"));
        Assert.Contains(diags, d => d.Severity == Severity.Warning && d.Message.Contains("spare.section is in the folder but not in the chapter's section order"));
        Assert.Contains(diags, d => d.Severity == Severity.Warning && d.Message.Contains("No section places sidebar p.oldx"));
    }

    [Fact]
    public void A_new_paragraph_joins_the_section_of_the_block_before_it()
    {
        var root = WithPassageChapter();
        Migrator.Run(root);
        var dir = Path.Combine(root, "text", "ch09-old");
        var paraPath = Path.Combine(dir, "paragraphs.txt");
        File.WriteAllText(paraPath, File.ReadAllText(paraPath).Replace("over two lines. ^p.old1\n", "over two lines. ^p.old1\n\nA new paragraph typed by hand.\n"));

        var repo = SourceRepo.Load(root);
        var check = Checker.Check(repo);
        Assert.Contains(check.Diagnostics, d => d.Severity == Severity.Warning && d.Message.Contains("A new block isn't in any section"));
        Assert.Single(check.Unplaced);
        IdWriter.AddMissing(repo, check.MissingIds);
        Assert.Equal(1, SectionFiles.PlaceUnlisted(SourceRepo.Load(root)));

        repo = SourceRepo.Load(root);
        var newId = repo.Book.Chapters.Single(c => c.Id == "chapter.old").Passages[0].Blocks[2].Id;
        Assert.Contains($"  - p.old1\n  - {newId}\n  - p.old2\n", File.ReadAllText(Path.Combine(dir, "sections", "first.section")));
        Assert.DoesNotContain(Checker.Check(repo).Diagnostics, TestRepo.IsNew);
        Assert.Contains("A new paragraph typed by hand.", ChapterHtml(root, "chapter.old"));
    }

    [Fact]
    public void A_section_headline_draws_above_its_blocks()
    {
        var root = WithPassageChapter();
        Migrator.Run(root);
        var second = Path.Combine(root, "text", "ch09-old", "sections", "second.section");
        File.WriteAllText(second, File.ReadAllText(second).Replace("name: Second\n", "name: Second\nheadline: Tables and Notes\n"));
        Assert.Contains("<div class=\"passage\" id=\"passage.old.second\" data-columns=\"1\">\n<h2 class=\"headline\">Tables and Notes</h2>", ChapterHtml(root, "chapter.old"));
    }
}
