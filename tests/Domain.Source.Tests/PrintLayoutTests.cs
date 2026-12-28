using System.Text.RegularExpressions;
using Domain.Source.Checking;
using Domain.Source.Prose;
using Domain.Source.Rendering;
using Domain.Source.Styling;

namespace Domain.Source.Tests;

/// <summary>
/// The print version (Matt, 2026-12-27): the hardcover preview drawn as real pages, with margins,
/// columns set for print only, page breaks, a header, a footer and page numbers; and boxes that keep
/// to a side of their column at a width of their own.
/// </summary>
public class PrintLayoutTests
{
    static string Hardcover(string root) =>
        HtmlRenderer.RenderPage(SourceRepo.Load(root), new HtmlOptions { Context = "hardcover" });

    static string Chapter3(string root, string file) => Path.Combine(root, "text", "ch03-marshall", file);

    [Fact]
    public void A_printed_page_context_draws_real_pages_and_screens_do_not()
    {
        var html = Hardcover(TestRepo.SampleRoot);
        Assert.Contains("<html lang=\"en\" class=\"print-layout\">", html);
        Assert.Contains("<script id=\"print-settings\" type=\"application/json\">", html);
        Assert.Contains("\"margin_inside\":\"0.875in\"", html);
        Assert.Contains("\"header\":\"book-and-chapter\"", html);
        Assert.Contains("\"bookTitle\":\"Core Codex\"", html);
        // The type takes each role's print size there.
        Assert.Contains("html.print-layout { --role-headline-size: 22pt; --role-header-size: 14pt; --role-body-size: 10.5pt; --role-table-size: 9pt; }", html);

        foreach (var screen in new[] { "tablet", "phone" })
        {
            var page = HtmlRenderer.RenderPage(SourceRepo.Load(TestRepo.SampleRoot), new HtmlOptions { Context = screen });
            Assert.DoesNotContain("print-layout\"", page);
            Assert.DoesNotContain("print-settings", page);
        }
        // The covers' view is no book page, so it isn't laid out in pages either.
        Assert.DoesNotContain("print-settings", HtmlRenderer.RenderPage(SourceRepo.Load(TestRepo.SampleRoot), new HtmlOptions { Context = "hardcover", Covers = true }));
    }

    [Fact]
    public void Columns_are_set_for_the_book_changed_per_chapter_and_section_and_never_drawn_on_screen()
    {
        var root = TestRepo.Copy();
        Properties.Set(root, "book.domain", "columns", "2");
        Properties.Set(root, "chapter.essence", "columns", "3");
        Properties.Set(root, "passage.marshall.powers", "columns", "1");
        var html = Hardcover(root);
        Assert.Matches("<section class=\"chapter\" id=\"chapter.branching\"[^>]* data-columns=\"2\"", html);
        Assert.Matches("<section class=\"chapter\" id=\"chapter.essence\"[^>]* data-columns=\"3\"", html);
        Assert.Matches("<div class=\"passage\" id=\"passage.marshall.powers\"[^>]* data-columns=\"1\"", html);
        Assert.Matches("<div class=\"passage\" id=\"passage.marshall.marshall\"[^>]* data-columns=\"2\"", html);
        // A screen page carries the same marks for nobody: no column-count anywhere.
        Assert.DoesNotContain("column-count", HtmlRenderer.RenderPage(SourceRepo.Load(root)));

        // The properties panel shows where a chapter's columns come from.
        var f = Properties.Describe(SourceRepo.Load(root), "chapter.branching")!.Fields.Single(x => x.Key == "columns");
        Assert.Equal(("2", "the publication", "Columns in print"), (f.Inherited, f.From, f.Label));
        // Columns are offered on the publication, chapters and sections, not on a sidebar.
        Assert.DoesNotContain(Properties.Describe(SourceRepo.Load(root), "p.lswf")?.Fields ?? [], x => x.Key == "columns");
    }

    [Fact]
    public void An_end_note_keeps_the_columns_of_the_section_that_lists_it()
    {
        // Matt, 2026-12-27: an end note from a one-column section still came out in the chapter's two
        // columns, since it's drawn after the chapter's sections. It carries its section's columns now.
        var root = TestRepo.Copy();
        Properties.Set(root, "chapter.branching", "columns", "2");
        Properties.Set(root, "passage.branching.using-this-book", "columns", "1");
        Properties.Set(root, "chapter.marshall", "columns", "2");
        var html = Hardcover(root);
        Assert.Matches("<aside class=\"box preset-endnote[^\"]*\" id=\"p.z8zl\" data-in=\"passage.branching.using-this-book\" data-columns=\"1\"", html);
        Assert.Matches("<aside class=\"box preset-endnote[^\"]*\" id=\"p.gfg9\" data-in=\"passage.marshall.powers\" data-columns=\"2\"", html);
        // The page script pours a block that carries columns into a band of its own columns.
        Assert.Contains("el.hasAttribute('data-columns') ? cols(el)", html);
    }

    [Fact]
    public void Only_a_band_at_the_top_of_a_page_loses_its_first_block_s_top_margin()
    {
        // An end note across the columns opens a band of its own; its margin above it stays unless
        // it starts the page (Matt, 2026-12-27).
        var html = Hardcover(TestRepo.SampleRoot);
        Assert.Contains(".band.top > :first-child", html);
        Assert.DoesNotContain(".band > :first-child", html);
        Assert.Contains("(page.used < 1 ? ' top' : '')", html);
    }

    [Fact]
    public void A_chapter_section_or_sidebar_can_start_on_a_new_page_or_column()
    {
        var root = TestRepo.Copy();
        Properties.Set(root, "chapter.marshall", "break_before", "right");
        Properties.Set(root, "passage.marshall.powers", "break_before", "page");
        var html = Hardcover(root);
        Assert.Matches("id=\"chapter.marshall\"[^>]* data-break=\"right\"", html);
        Assert.Matches("id=\"passage.marshall.powers\"[^>]* data-break=\"page\"", html);
        Assert.Throws<BlockEditException>(() => Properties.Set(root, "book.domain", "break_before", "page"));
        Assert.Throws<BlockEditException>(() => Properties.Set(root, "chapter.marshall", "break_before", "sideways"));
    }

    [Fact]
    public void A_break_in_the_text_starts_a_new_page_or_column_in_print_and_shows_in_the_text_panel()
    {
        var root = TestRepo.Copy();
        TestRepo.AddBlocks(root, "ch03-marshall", "powers", "@@break[page] ^p.brk1\n\n@@break[column] ^p.brk2", "p.brk1", "p.brk2");
        var repo = SourceRepo.Load(root);
        Assert.DoesNotContain(Checker.Check(repo).Diagnostics, TestRepo.IsNew);
        var html = HtmlRenderer.RenderPage(repo);
        Assert.Contains("<div class=\"break break-page\" id=\"p.brk1\"><span>Page break</span></div>", html);
        Assert.Contains("<div class=\"break break-column\" id=\"p.brk2\"><span>Column break</span></div>", html);
        // The book on a screen reads on past it.
        Assert.Contains("main .break { display: none; }", PageAssets.BaseCss);
        // The text panel draws it on its own, with its label.
        Assert.Contains("Page break", HtmlRenderer.RenderFragments(repo, "passage.marshall.powers").Html["p.brk1"]);

        TestRepo.AddBlocks(root, "ch03-marshall", "powers", "@@break[sideways] ^p.brk3", "p.brk3");
        Assert.Contains(Checker.Check(SourceRepo.Load(root)).Diagnostics, d => d.Severity == Severity.Error && d.Message.Contains("@@break[sideways] isn't a break"));
    }

    [Fact]
    public void The_print_page_settings_are_the_publications_and_saved_with_the_hardcover_page()
    {
        var root = TestRepo.Copy();
        var fields = Properties.Describe(SourceRepo.Load(root), "book.domain")!.Fields.Where(f => f.Group == "print").ToList();
        Assert.Equal(PrintLayout.Settings.Select(s => "print:" + s.Key), fields.Select(f => f.Key));
        Assert.All(fields, f => Assert.Null(f.Value));
        Assert.Equal("0.75in", fields.Single(f => f.Key == "print:margin_top").Inherited);

        Properties.Set(root, "book.domain", "print:margin_inside", "1in");
        Properties.Set(root, "book.domain", "print:page_numbers", "bottom-center");
        var theme = File.ReadAllText(Path.Combine(root, "theme.yaml"));
        Assert.Contains("    height: 1056               # page lines in the preview\n    margin_inside: 1in\n    page_numbers: bottom-center\n  tablet:", theme);
        var html = Hardcover(root);
        Assert.Contains("\"margin_inside\":\"1in\"", html);
        Assert.Contains("\"page_numbers\":\"bottom-center\"", html);
        Assert.DoesNotContain(Checker.Check(SourceRepo.Load(root)).Diagnostics, TestRepo.IsNew);

        Assert.Throws<BlockEditException>(() => Properties.Set(root, "book.domain", "print:margin_top", "wide"));
        Assert.Throws<BlockEditException>(() => Properties.Set(root, "book.domain", "print:header", "everything"));
        Assert.Throws<BlockEditException>(() => Properties.Set(root, "chapter.marshall", "print:margin_top", "1in"));
        // Taking one away goes back to its default.
        Properties.Set(root, "book.domain", "print:margin_inside", null);
        Assert.DoesNotContain("margin_inside", File.ReadAllText(Path.Combine(root, "theme.yaml")));
    }

    [Fact]
    public void Check_reports_a_print_setting_typed_by_hand()
    {
        var root = TestRepo.Copy();
        var path = Path.Combine(root, "theme.yaml");
        File.WriteAllText(path, File.ReadAllText(path)
            .Replace("    height: 1056               # page lines in the preview\n", "    height: 1056\n    margin_top: lots\n")
            .Replace("    font_scale: 0.95\n", "    font_scale: 0.95\n    margin_top: 1in\n"));
        var d = Checker.Check(SourceRepo.Load(root)).Diagnostics;
        Assert.Contains(d, x => x.Severity == Severity.Error && x.Message.Contains("Context hardcover: Top margin is a length"));
        Assert.Contains(d, x => x.Severity == Severity.Warning && x.Message.Contains("Context phone: margin_top is a print page setting"));
    }

    [Fact]
    public void A_margin_box_flows_in_its_column_in_print_at_its_print_width_against_its_side()
    {
        var root = TestRepo.Copy();
        var path = Path.Combine(root, "theme.yaml");
        File.WriteAllText(path, File.ReadAllText(path).Replace("    width: 15rem\n", "    width: 15rem\n    print_width: 88%\n    box_side: right\n"));
        var css = ThemeCss.Generate(SourceRepo.Load(root).Theme);
        Assert.Contains("html.print-layout .preset-sidebar { float: none; clear: none; width: var(--print-width, 88%); max-width: 100%; margin: var(--box-margin, 1.2rem 0 1.2rem auto); }", css);
        // On a wide screen it still sits beside the text.
        Assert.Contains("@media (min-width: 1100px) { .preset-sidebar { float: right;", css);

        // A sidebar's own settings win, carried to the printed page.
        var sidebar = SourceRepo.Load(root).Book.Chapters.SelectMany(c => c.Sidebars).First(s => s.Preset == "sidebar");
        Properties.Set(root, sidebar.Id, "print_width", "70%");
        Properties.Set(root, sidebar.Id, "box_side", "left");
        var html = HtmlRenderer.RenderPage(SourceRepo.Load(root));
        Assert.Contains("style=\"--print-width: 70%; --box-margin: 1.2rem auto 1.2rem 0\" id=\"" + sidebar.Id + "\"", html);
        Assert.Throws<BlockEditException>(() => Properties.Set(root, sidebar.Id, "print_width", "most of it"));
    }

    [Fact]
    public void A_box_in_the_text_keeps_to_its_side_and_a_box_set_to_span_runs_across_the_columns()
    {
        var root = TestRepo.Copy();
        var path = Path.Combine(root, "theme.yaml");
        File.WriteAllText(path, File.ReadAllText(path)
            .Replace("  systeminfo:\n    kind: container\n    placement: inline\n", "  systeminfo:\n    kind: container\n    placement: inline\n    box_side: right\n    margin: 2rem 1rem\n")
            .Replace("  table:\n    kind: table\n", "  table:\n    kind: table\n    span: all\n"));
        var repo = SourceRepo.Load(root);
        var css = ThemeCss.Generate(repo.Theme);
        Assert.Matches(@"\.preset-systeminfo \{[^}]*margin: 2rem 1rem 2rem auto;", css);
        Assert.Matches(@"\.preset-table \{[^}]*break-inside: avoid", css);
        Assert.Matches("<div class=\"box preset-table grid span-all\"", HtmlRenderer.RenderPage(repo));
    }

    [Fact]
    public void A_box_margin_with_a_side_sets_the_far_side_to_auto()
    {
        Assert.Equal("1rem auto 1rem 0", Formats.BoxMargin("1rem 0", "left", "0"));
        Assert.Equal("1.2rem 0 1.2rem auto", Formats.BoxMargin(null, "right", "1.2rem 0"));
        Assert.Equal("1px auto 3px auto", Formats.BoxMargin("1px 2px 3px", "center", "0"));
        Assert.Equal("1px 2px 3px 4px", Formats.BoxMargin("1px 2px 3px 4px", null, "0"));
    }

    [Fact]
    public void The_page_script_is_valid_and_keeps_ids_and_symbols()
    {
        // The parts of the layout the editor leans on: a block split across a page keeps its ID on the
        // first part and carries it as data-cont after; the symbols' definitions stay in the page.
        Assert.Contains("b.setAttribute('data-cont', el.id)", PrintLayout.Script);
        Assert.Contains("symbol-defs", PrintLayout.Script);
        Assert.Contains("window.dispatchEvent(new Event('domain-paged'))", PrintLayout.Script);
        Assert.Contains("@media print", PrintLayout.Css);
    }
}
