using System.Text.RegularExpressions;
using Domain.Source.Checking;
using Domain.Source.Projects;
using Domain.Source.Prose;
using Domain.Source.Rendering;
using Domain.Source.Styling;

namespace Domain.Source.Tests;

/// <summary>
/// The covers, front matter and back matter (Matt, 2026-12-26), and justified text: the title
/// page laid out in boxes, the contents and glossary built from the project, the spine drawn two
/// ways, the book's details as records, and justify turning on hyphens.
/// </summary>
public class MatterTests
{
    static string Page(string root, bool covers = false) =>
        HtmlRenderer.RenderPage(SourceRepo.Load(root), new HtmlOptions { Covers = covers });

    static string Section(string html, string id)
    {
        var start = html.IndexOf($"id=\"{id}\"", StringComparison.Ordinal);
        Assert.True(start >= 0, $"{id} isn't drawn.");
        start = html.LastIndexOf("<section", start, StringComparison.Ordinal);
        return html[start..html.IndexOf("\n</section>", start, StringComparison.Ordinal)];
    }

    [Fact]
    public void The_parts_load_in_reading_order_and_the_chapters_stay_the_chapters()
    {
        var book = SourceRepo.Load(TestRepo.SampleRoot).Book;
        Assert.Equal(["chapter.branching", "chapter.essence", "chapter.marshall"], book.Chapters.Select(c => c.Id));
        Assert.Equal(["chapter.cover", "chapter.spine"], book.All.Where(c => c.Part == Parts.Covers).Select(c => c.Id));
        Assert.Equal(["chapter.inside-cover", "chapter.title-page", "chapter.contents"], book.All.Where(c => c.Part == Parts.Front).Select(c => c.Id));
        Assert.Equal(["chapter.appendix-a", "chapter.glossary", "chapter.index", "chapter.credits"], book.All.Where(c => c.Part == Parts.Back).Select(c => c.Id));
        Assert.Equal([PageKinds.Art, PageKinds.Page, PageKinds.Contents], book.All.Where(c => c.Part == Parts.Front).Select(c => c.Kind));
        Assert.All(book.All.Where(c => !c.IsMain), c => Assert.Null(c.Number));
    }

    [Fact]
    public void The_book_draws_front_matter_then_chapters_then_back_matter_and_leaves_the_covers_out()
    {
        var html = Page(TestRepo.SampleRoot);
        int At(string id) => html.IndexOf($"id=\"{id}\"", StringComparison.Ordinal);
        var order = new[] { "chapter.inside-cover", "chapter.title-page", "chapter.contents", "chapter.branching", "chapter.marshall",
                            "chapter.appendix-a", "chapter.glossary", "chapter.index", "chapter.credits" }.Select(At).ToList();
        Assert.All(order, i => Assert.True(i >= 0));
        Assert.Equal(order.Order(), order);
        Assert.DoesNotContain("id=\"chapter.spine\"", html);
        Assert.DoesNotContain("class=\"covers\"", html);
        // The glossary is drawn once, as its back matter page.
        Assert.Single(Regex.Matches(html, "id=\"glossary\""));
        Assert.Contains("id=\"glossary-domain.body\"", Section(html, "chapter.glossary"));
        // The appendix reads like a chapter but opens with no drop word.
        Assert.DoesNotContain("dropword", Section(html, "chapter.appendix-a"));
        // The art page is a page like any other now (Matt, 2026-12-31): laid out, with no picture set yet.
        Assert.Contains("matter-page kind-art", html);
        Assert.Contains("matter-placeholder", Section(html, "chapter.index"));
    }

    [Fact]
    public void The_title_page_is_laid_out_in_boxes_printing_the_book_details()
    {
        var page = Section(Page(TestRepo.SampleRoot), "chapter.title-page");
        Assert.Contains("class=\"chapter matter matter-page kind-page\"", page);
        Assert.Contains("id=\"passage.title-page.title\" style=\"flex: 0 0 67%; justify-content: center\"", page);
        Assert.Contains("id=\"passage.title-page.byline\" style=\"flex: 0 0 auto; justify-content: flex-start\"", page);
        Assert.Contains("id=\"passage.title-page.system-info\" style=\"flex: 1 1 0; justify-content: center\"", page);
        Assert.Matches("<p class=\"preset-title\"[^>]*><span class=\"value\"[^>]*>Core Codex</span>", page);
        Assert.Contains(">M. Rohner<", page);
        Assert.Matches("<aside class=\"box preset-systeminfo placement-inline\"[^>]*>\n<p class=\"preset-system\"[^>]*><span[^>]*>Domain Roleplaying System</span>", page);
        Assert.Contains("Version <span class=\"value\"", page);
        Assert.Contains("Published <span class=\"value\"", page);
        Assert.Contains("Placeholder: write the copyright line here.", page);
        // The box sizes to its widest line and sits centered; what's in it lines up on the left.
        var css = ThemeCss.Generate(SourceRepo.Load(TestRepo.SampleRoot).Theme);
        Assert.Matches(@"\.preset-systeminfo \{[^}]*text-align: left[^}]*width: fit-content[^}]*margin: 1\.2rem auto", css);
        Assert.Contains("--page-aspect: 816 / 1056;", css);
    }

    [Fact]
    public void The_contents_lists_the_chapters_their_sections_and_the_back_matter_with_a_place_for_page_numbers()
    {
        var toc = Section(Page(TestRepo.SampleRoot), "chapter.contents");
        var names = Regex.Matches(toc, "preset-contents-chapter\" href=\"#([^\"]+)\"").Select(m => m.Groups[1].Value);
        Assert.Equal(["chapter.branching", "chapter.essence", "chapter.marshall", "chapter.appendix-a", "chapter.glossary", "chapter.index", "chapter.credits"], names);
        Assert.Contains("href=\"#passage.marshall.powers\"><span class=\"contents-name\">Powers</span><span class=\"contents-leader\"", toc);
        Assert.Equal(names.Count() + Regex.Matches(toc, "preset-contents-section").Count, Regex.Matches(toc, "class=\"contents-page\"").Count);
    }

    [Fact]
    public void The_preview_draws_the_cover_and_the_spine_lying_flat_and_standing_up()
    {
        var html = Page(TestRepo.SampleRoot, covers: true);
        // The covers have a view of their own (Matt, 2026-12-27): none of the book is drawn with them.
        Assert.Contains("class=\"covers\"", html);
        Assert.DoesNotContain("id=\"chapter.inside-cover\"", html);
        Assert.DoesNotContain("id=\"chapter.branching\"", html);
        Assert.Contains("class=\"chapter matter matter-page kind-cover box preset-cover\"", Section(html, "chapter.cover"));
        var spine = Section(html, "chapter.spine");
        Assert.Contains("spine-flat\" style=\"width: 1056px; height: 1in\"", spine);
        Assert.Contains("spine-shelf\" style=\"width: 1in; height: 1056px\"", spine);
        Assert.Equal(2, Regex.Matches(spine, "<p class=\"preset-spine-title\"").Count);
        // The paragraphs' IDs are on the first drawing only, so the editor finds each once.
        var ids = Regex.Matches(spine, " id=\"(p\\.[^\"]+)\"").Select(m => m.Groups[1].Value).ToList();
        Assert.Equal(3, ids.Count);
        Assert.Equal(ids.Distinct(), ids);
        Assert.Contains(".spine-shelf { writing-mode: vertical-rl;", PageAssets.BaseCss);
        Assert.Contains("DRS-01-CC", spine);
        // Matt's layout (2026-12-26): each section a box along the spine, the system against its top
        // end, the title centered between two boxes that share what's left evenly, the code at the bottom.
        var flat = spine[..spine.IndexOf("spine-shelf", StringComparison.Ordinal)];
        var areas = Regex.Matches(flat, "<div class=\"spine-area\" style=\"([^\"]*)\">\n<p class=\"preset-(spine-[a-z]+)\"")
                         .Select(m => (m.Groups[2].Value, m.Groups[1].Value)).ToList();
        Assert.Equal([("spine-system", "flex: 1 1 0; justify-content: flex-start"), ("spine-title", "flex: 0 0 auto; justify-content: center"),
                      ("spine-code", "flex: 1 1 0; justify-content: flex-end")], areas);
    }

    [Fact]
    public void A_spine_section_takes_a_height_and_vertical_align_like_a_cover_box()
    {
        var repo = SourceRepo.Load(TestRepo.SampleRoot);
        var fields = Properties.Describe(repo, "passage.spine.system")!.Fields.Select(f => f.Key).ToList();
        Assert.Contains("height", fields);
        Assert.Contains("vertical_align", fields);
    }

    [Fact]
    public void Justified_text_turns_on_hyphens_unless_told_otherwise()
    {
        Assert.Equal("-webkit-hyphens: auto; hyphens: auto", ThemeCss.Hyphens("justify", null));
        Assert.Equal("-webkit-hyphens: none; hyphens: none", ThemeCss.Hyphens("justify", "none"));
        Assert.Null(ThemeCss.Hyphens("left", null));
        var root = TestRepo.Copy();
        Properties.Set(root, "book.domain", "text_align", "justify");
        var repo = SourceRepo.Load(root);
        Assert.Contains("text-align: justify; -webkit-hyphens: auto; hyphens: auto", Formats.Css(repo.Theme, repo.Book.Format));
        Assert.Contains("<html lang=\"en\"", Page(root));
        Assert.Contains(StyleCatalog.Preset, p => p.Key == "hyphens");
    }

    [Fact]
    public void Page_boxes_have_a_height_and_alignment_and_the_book_details_are_edited_with_the_pages()
    {
        var root = TestRepo.Copy();
        var repo = SourceRepo.Load(root);
        var box = Properties.Describe(repo, "passage.title-page.title")!;
        Assert.Contains(box.Fields, f => f.Key == "height" && f.Value == "67%");
        Assert.Contains(box.Fields, f => f.Key == "vertical_align" && f.Value == "middle");
        Assert.DoesNotContain(Properties.Describe(repo, "passage.marshall.powers")!.Fields, f => f.Key is "height" or "vertical_align");
        Assert.Contains("Height is auto", Assert.Throws<BlockEditException>(() => Properties.Set(root, "passage.title-page.title", "height", "tall")).Message);
        Properties.Set(root, "passage.title-page.title", "height", "50%");

        var details = Properties.Describe(repo, "chapter.title-page")!.Fields.Where(f => f.Group == "details").ToList();
        Assert.Contains(details, f => f.Key == "record:product.core-codex:byline" && f.Value == "M. Rohner");
        Assert.Contains(details, f => f.Key == "record:ruleset.domain:revision");
        Assert.Contains(details, f => f.Key == "record:product.core-codex:copyright");
        Assert.Contains(Properties.Describe(repo, "book.domain")!.Fields, f => f.Group == "details");
        Assert.DoesNotContain(Properties.Describe(repo, "chapter.marshall")!.Fields, f => f.Group == "details");

        Properties.Set(root, "chapter.title-page", "record:product.core-codex:byline", "A. N. Other");
        var page = Page(root);
        Assert.Contains(">A. N. Other<", page);
        Assert.Contains("flex: 0 0 50%", page);
        Assert.DoesNotContain(Checker.Check(SourceRepo.Load(root)).Diagnostics, TestRepo.IsNew);
    }

    [Fact]
    public void Pages_move_within_their_part_and_a_chapter_after_the_back_matter_is_an_appendix()
    {
        var root = TestRepo.Copy();
        Organizer.MoveChapter(root, "chapter.contents", -1);
        var repo = SourceRepo.Load(root);
        Assert.Equal(["chapter.inside-cover", "chapter.contents", "chapter.title-page"], repo.Book.All.Where(c => c.Part == Parts.Front).Select(c => c.Id));
        Assert.Contains("first page of the front matter", Assert.Throws<ProjectException>(() => Organizer.MoveChapter(root, "chapter.inside-cover", -1)).Message);
        Assert.Contains("no sections", Assert.Throws<ProjectException>(() => Organizer.NewSection(root, "chapter.contents", "More", null)).Message);

        var b = Organizer.NewChapter(root, "Appendix B", "chapter.appendix-a");
        repo = SourceRepo.Load(root);
        var appendix = repo.Book.All.Single(c => c.Id == b);
        Assert.Equal(Parts.Back, appendix.Part);
        Assert.Null(appendix.Number);
        Assert.Equal(["chapter.appendix-a", b, "chapter.glossary", "chapter.index", "chapter.credits"], repo.Book.All.Where(c => c.Part == Parts.Back).Select(c => c.Id));
        Assert.Equal(3, repo.Book.Chapters.Count);
        // Chapters still number among themselves.
        var ch4 = Organizer.NewChapter(root, "The Ranger", null);
        Assert.Equal(4, SourceRepo.Load(root).Book.All.Single(c => c.Id == ch4).Number);
        Assert.DoesNotContain(Checker.Check(SourceRepo.Load(root)).Diagnostics, TestRepo.IsNew);
    }

    [Fact]
    public void The_standard_pages_are_added_to_a_project_without_them_once()
    {
        var folder = Path.Combine(Path.GetTempPath(), "domainsrc-matter-" + Guid.NewGuid().ToString("N")[..8]);
        var root = ProjectMaker.Create(folder, "The Lost Mines", TestRepo.SampleRoot);
        var added = MatterMaker.AddStandard(root);
        Assert.Contains("Front matter: Title page", added);
        Assert.Contains("schemas/ruleset.yaml", added);
        var repo = SourceRepo.Load(root);
        Assert.Equal(9, repo.Book.All.Count(c => !c.IsMain));
        Assert.Equal(["First Chapter"], repo.Book.Chapters.Select(c => c.Title));
        var pub = File.ReadAllText(Path.Combine(root, "text", "publication.yaml"));
        Assert.True(pub.IndexOf("covers:") < pub.IndexOf("front:") && pub.IndexOf("front:") < pub.IndexOf("chapters:") && pub.IndexOf("chapters:") < pub.IndexOf("back:"), pub);
        var d = Checker.Check(repo).Diagnostics;
        Assert.False(d.HasErrors, string.Join("\n", d));
        // The one warning is the inside cover's art, which waits for its picture (Matt, 2026-12-31).
        Assert.Equal(["format: the art box's picture art/inside-cover.png isn't in the book yet, so it draws a placeholder. Add it under Art in the editor's properties panel."],
                     d.Where(x => x.Severity == Severity.Warning).Select(x => x.Message));
        Assert.Empty(MatterMaker.AddStandard(root));
    }
}
