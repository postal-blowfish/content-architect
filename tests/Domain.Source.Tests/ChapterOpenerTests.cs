using Domain.Source.Checking;
using Domain.Source.Projects;
using Domain.Source.Prose;
using Domain.Source.Rendering;

namespace Domain.Source.Tests;

/// <summary>
/// Chapter openers (Matt, 2026-12-27): a section starting each chapter, across the page above its
/// columns, holding the chapter's title as a data token in the title preset to start.
/// </summary>
public class ChapterOpenerTests
{
    static string ChapterHtml(string html, string id)
    {
        var start = html.IndexOf($"<section class=\"chapter\" id=\"{id}\"", StringComparison.Ordinal);
        Assert.True(start >= 0, $"{id} isn't drawn.");
        return html[start..html.IndexOf("\n</section>", start, StringComparison.Ordinal)];
    }

    [Fact]
    public void A_chapter_without_an_opener_draws_its_title_as_before()
    {
        var html = HtmlRenderer.RenderPage(SourceRepo.Load(TestRepo.SampleRoot));
        Assert.Contains("<h1 class=\"title\"><span class=\"title-fit\">1: Branching Into New Domains</span></h1>", ChapterHtml(html, "chapter.branching"));
    }

    [Fact]
    public void Adding_openers_gives_each_chapter_one_with_its_title_as_a_token()
    {
        var root = TestRepo.Copy();
        var given = ChapterOpeners.AddMissing(root);
        Assert.Equal(["1: Branching Into New Domains", "2: The Essence of Domain", "3: The Marshall", "Appendix A"], given);
        Assert.Empty(ChapterOpeners.AddMissing(root));   // once is enough

        var repo = SourceRepo.Load(root);
        Assert.DoesNotContain(Checker.Check(repo).Diagnostics, TestRepo.IsNew);
        var chapter = repo.Book.Chapters[0];
        var opener = ChapterOpeners.Of(chapter)!;
        Assert.Equal(("passage.branching.opener", "Opener"), (opener.Id, opener.Name));
        Assert.Equal("opener", File.ReadAllText(Path.Combine(root, "text", "ch01-branching", "chapter.yaml")).Split("sections:\n  - ")[1].Split('\n')[0]);
        Assert.StartsWith("<!-- Section: Opener -->\n[title] {chapter.title} ^", File.ReadAllText(Path.Combine(root, "text", "ch01-branching", "paragraphs.txt")));

        var html = ChapterHtml(HtmlRenderer.RenderPage(repo), "chapter.branching");
        Assert.DoesNotContain("<h1 class=\"title\">", html);
        Assert.Contains("<div class=\"passage opener\" id=\"passage.branching.opener\" data-columns=\"1\">\n<p class=\"preset-title\"", html);
        Assert.Contains("<span class=\"value\" title=\"The chapter&#39;s title\">Branching Into New Domains</span>", html);
        // The chapter's opening word stays in its first paragraph of text, not in the opener.
        Assert.DoesNotContain("dropword", html[..html.IndexOf("</div>", StringComparison.Ordinal)]);
        Assert.Contains("dropword", html);
        // The contents list the chapter's sections, not its opener.
        Assert.DoesNotContain("passage.branching.opener", HtmlRenderer.RenderPage(repo).Split("kind-contents")[1].Split("</section>")[0]);

        // The title is a token: renaming the chapter renames its opener.
        Properties.Set(root, chapter.Id, "title", "Roots and Branches");
        Assert.Contains(">Roots and Branches</span>", ChapterHtml(HtmlRenderer.RenderPage(SourceRepo.Load(root)), "chapter.branching"));
        // The text panel draws it too.
        Assert.Contains("Roots and Branches", string.Concat(HtmlRenderer.RenderFragments(SourceRepo.Load(root), opener.Id).Html.Values));
    }

    [Fact]
    public void A_new_chapter_starts_with_its_opener_and_can_still_be_deleted_empty()
    {
        var root = TestRepo.Copy();
        var id = Organizer.NewChapter(root, "The Ranger", "chapter.marshall");
        var chapter = SourceRepo.Load(root).Book.Chapters.Single(c => c.Id == id);
        Assert.NotNull(ChapterOpeners.Of(chapter));
        Organizer.DeleteEmptyChapter(root, id);
        Assert.DoesNotContain(SourceRepo.Load(root).Book.All, c => c.Id == id);
    }

    [Fact]
    public void A_chapter_token_outside_a_chapter_is_drawn_as_broken_and_check_accepts_both()
    {
        var root = TestRepo.Copy();
        TestRepo.AddBlocks(root, "ch03-marshall", "powers", "Chapter {chapter.number}: {chapter.title}. ^p.tok1", "p.tok1");
        var repo = SourceRepo.Load(root);
        Assert.DoesNotContain(Checker.Check(repo).Diagnostics, TestRepo.IsNew);
        Assert.Contains(">3</span>: <span class=\"value\" title=\"The chapter&#39;s title\">The Marshall</span>", HtmlRenderer.RenderPage(repo));
    }
}
