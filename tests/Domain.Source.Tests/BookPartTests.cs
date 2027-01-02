using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Domain.Source.Checking;
using Domain.Source.Projects;
using Domain.Source.Prose;
using Domain.Source.Rendering;

namespace Domain.Source.Tests;

/// <summary>
/// Book parts (Matt, 2027-01-01): a folder in the chapters: list with kind: part heads the chapters
/// after it, up to the next part. Chapters before the first part sit in none. A part has no text,
/// draws no page, shows in the contents above its chapters, and folds them in the project tree.
/// </summary>
public class BookPartTests
{
    /// <summary>The sample with two parts: Part 1 before the Essence chapter and Part 2 before the Marshall, so Branching is in none.</summary>
    static string WithParts()
    {
        var root = TestRepo.Copy();
        var one = Organizer.NewPart(root, "Players and Characters", "chapter.branching");
        var two = Organizer.NewPart(root, "Rules for Everyone", "chapter.essence");
        Assert.Equal("part.players-and-characters", one);
        Assert.Equal("part.rules-for-everyone", two);
        return root;
    }

    [Fact]
    public void A_part_heads_the_chapters_after_it_and_chapters_before_the_first_part_are_in_none()
    {
        var root = WithParts();
        var book = SourceRepo.Load(root).Book;
        // The parts aren't chapters: the chapters keep their numbers and stay three.
        Assert.Equal(["chapter.branching", "chapter.essence", "chapter.marshall"], book.Chapters.Select(c => c.Id));
        Assert.Equal(["part.players-and-characters", "part.rules-for-everyone"], book.BookParts.Select(p => p.Id));
        Assert.Equal([1, 2], book.BookParts.Select(p => p.Number!.Value));
        Assert.Equal("Part 1: Players and Characters", book.BookParts[0].DisplayTitle);
        Assert.Null(book.Chapters[0].BookPart);
        Assert.Equal("part.players-and-characters", book.Chapters[1].BookPart?.Id);
        Assert.Equal("part.rules-for-everyone", book.Chapters[2].BookPart?.Id);
        Assert.False(book.BookParts[0].HasText);
        Assert.False(book.BookParts[0].IsMain);
        // Its folder is plain files, as if written by hand.
        var yaml = File.ReadAllText(Path.Combine(root, "text", "part1-players-and-characters", "chapter.yaml"));
        Assert.Contains("kind: part", yaml);
        Assert.Contains("number: 1", yaml);
        Assert.Contains("  - part1-players-and-characters\n  - ch02-essence", File.ReadAllText(Path.Combine(root, "text", "publication.yaml")).Replace("\r\n", "\n"));
        Assert.DoesNotContain(Checker.Check(SourceRepo.Load(root)).Diagnostics, TestRepo.IsNew);
    }

    [Fact]
    public void The_contents_show_each_part_above_its_chapters_and_the_book_draws_no_page_for_it()
    {
        var root = WithParts();
        var html = HtmlRenderer.RenderPage(SourceRepo.Load(root), new HtmlOptions());
        var toc = html[html.IndexOf("<ol class=\"contents\">", StringComparison.Ordinal)..];
        toc = toc[..toc.IndexOf("</section>", StringComparison.Ordinal)];
        int At(string s) => toc.IndexOf(s, StringComparison.Ordinal);
        Assert.True(At("Branching") < At("Part 1: Players and Characters"));
        Assert.True(At("Part 1: Players and Characters") < At("2: The Essence"));
        Assert.True(At("2: The Essence") < At("Part 2: Rules for Everyone"));
        Assert.True(At("Part 2: Rules for Everyone") < At("3: The Marshall"));
        // A part's line goes to its first chapter, so the print version gives it that chapter's page.
        Assert.Matches("preset-contents-part\" href=\"#chapter.essence\"", toc);
        Assert.Equal(2, Regex.Matches(toc, "class=\"contents-entry contents-part\"").Count);
        Assert.DoesNotContain("id=\"part.players-and-characters\"", html);
    }

    [Fact]
    public void A_link_to_a_part_goes_to_its_first_chapter()
    {
        var root = WithParts();
        var essence = SourceRepo.Load(root).Book.Chapters[1];
        var para = essence.Passages.SelectMany(p => p.Blocks).OfType<Paragraph>().First(b => b.Id is not null).Id!;
        BlockEditor.Save(root, para, "See @[part.players-and-characters] for the start. ^" + para);
        var html = HtmlRenderer.RenderPage(SourceRepo.Load(root), new HtmlOptions());
        Assert.Contains("<a class=\"ref\" href=\"#chapter.essence\">Part 1: Players and Characters</a>", html);
        Assert.DoesNotContain(Checker.Check(SourceRepo.Load(root)).Diagnostics, d => d.Severity == Severity.Error && d.Message.Contains("part.players"));
    }

    [Fact]
    public void Moving_a_chapter_past_a_part_takes_it_in_or_out_and_the_tree_and_bundle_know()
    {
        var root = WithParts();
        Organizer.MoveChapter(root, "chapter.essence", -1);   // up past Part 1's heading: now before it
        var repo = SourceRepo.Load(root);
        Assert.Null(repo.Book.Chapters.Single(c => c.Id == "chapter.essence").BookPart);
        // Part 1 now heads nothing, and the check says so.
        Assert.Contains(Checker.Check(repo).Diagnostics, d => d.Message.Contains("Part 1: Players and Characters has no chapters"));

        var outline = ProjectOutline.Of(repo);
        Assert.Equal("part.rules-for-everyone", outline.Chapters.Single(c => c.Id == "chapter.marshall").BookPart);
        Assert.Equal(PageKinds.Part, outline.Chapters.Single(c => c.Id == "part.rules-for-everyone").Kind);

        var bundle = BundleWriter.Build(repo);
        var chapters = bundle["prose"]!["chapters"]!.AsArray();
        Assert.Equal("part.rules-for-everyone", chapters.Single(c => (string?)c!["id"] == "chapter.marshall")!["book_part"]!.GetValue<string>());
        Assert.Equal("part", chapters.Single(c => (string?)c!["id"] == "part.rules-for-everyone")!["kind"]!.GetValue<string>());
        Assert.Null(chapters.Single(c => (string?)c!["id"] == "chapter.marshall")!["part"]);
    }

    [Fact]
    public void A_new_chapter_after_a_part_joins_it_and_numbers_among_the_chapters()
    {
        var root = WithParts();
        var id = Organizer.NewChapter(root, "The Ranger", "part.rules-for-everyone");
        var repo = SourceRepo.Load(root);
        var ranger = repo.Book.Chapters.Single(c => c.Id == id);
        Assert.Equal(4, ranger.Number);
        Assert.Equal("part.rules-for-everyone", ranger.BookPart?.Id);
        Assert.Equal([id, "chapter.marshall"], repo.Book.ChaptersIn(repo.Book.BookParts[1]).Select(c => c.Id));
        // A third part numbers after the others; an empty part can be deleted.
        var three = Organizer.NewPart(root, "The Game Master", null);
        Assert.Equal(3, SourceRepo.Load(root).Book.BookParts.Single(p => p.Id == three).Number);
        Organizer.DeleteEmptyChapter(root, three);
        Assert.Equal(2, SourceRepo.Load(root).Book.BookParts.Count);
    }

    [Fact]
    public void A_part_outside_the_chapters_list_is_an_error_and_its_properties_say_what_it_holds()
    {
        var root = WithParts();
        var d = Properties.Describe(SourceRepo.Load(root), "part.players-and-characters")!;
        Assert.Contains(d.Info, r => r.Label == "Kind" && r.Value == "Book part");
        Assert.Contains(d.Info, r => r.Label == "Number" && r.Value == "Part 1");
        Assert.Contains(d.Info, r => r.Label == "Chapters" && r.Value == "2: The Essence of Domain");
        Assert.DoesNotContain(d.Fields, f => f.Group == "format");
        Assert.Contains(Properties.Describe(SourceRepo.Load(root), "chapter.essence")!.Info, r => r.Label == "Book part" && r.Value == "Part 1: Players and Characters");

        var pub = Path.Combine(root, "text", "publication.yaml");
        File.WriteAllText(pub, File.ReadAllText(pub).Replace("back:\n", "back:\n  - part1-players-and-characters\n"));
        Assert.Contains(Checker.Check(SourceRepo.Load(root)).Diagnostics, x => x.Severity == Severity.Error && x.Message.Contains("A book part goes in the chapters: list"));
    }
}
