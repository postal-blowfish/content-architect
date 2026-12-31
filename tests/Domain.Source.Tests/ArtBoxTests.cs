using Domain.Source.Checking;
using Domain.Source.Projects;
using Domain.Source.Prose;
using Domain.Source.Rendering;
using Domain.Source.Styling;

namespace Domain.Source.Tests;

/// <summary>Art boxes and art pages (Matt, 2026-12-31).</summary>
public class ArtBoxTests
{
    static string Page(string root, HtmlOptions? options = null) => HtmlRenderer.RenderPage(SourceRepo.Load(root), options);

    static readonly byte[] Png = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");

    [Fact]
    public void An_art_value_is_a_picture_in_the_book_and_the_settings_are_shares()
    {
        var theme = SourceRepo.Load(TestRepo.SampleRoot).Theme;
        Assert.Null(Formats.Problem(theme, "art", "art/species/opener.png"));
        Assert.NotNull(Formats.Problem(theme, "art", "../outside.png"));
        Assert.NotNull(Formats.Problem(theme, "art", "art/notes.txt"));
        Assert.NotNull(Formats.Problem(theme, "art", "/art/x.png"));
        Assert.Null(Formats.Problem(theme, "art_zoom", "120%"));
        Assert.NotNull(Formats.Problem(theme, "art_zoom", "120"));
        Assert.Null(Formats.Problem(theme, "art_x", "0%"));
        Assert.NotNull(Formats.Problem(theme, "art_y", "101%"));
        Assert.Null(Formats.Problem(theme, "bleed", "top-and-sides"));
        Assert.NotNull(Formats.Problem(theme, "bleed", "everywhere"));
    }

    [Fact]
    public void A_section_with_art_draws_its_picture_under_its_text_or_a_placeholder_until_the_file_is_there()
    {
        var root = TestRepo.Copy();
        Properties.Set(root, "passage.essence.basic-principle", "art", "art/essence/basic.png");
        Properties.Set(root, "passage.essence.basic-principle", "height", "33%");
        Properties.Set(root, "passage.essence.basic-principle", "vertical_align", "bottom");
        Properties.Set(root, "passage.essence.basic-principle", "art_zoom", "150%");
        Properties.Set(root, "passage.essence.basic-principle", "bleed", "top-and-sides");
        var page = Page(root);
        var at = page.IndexOf("id=\"passage.essence.basic-principle\"", StringComparison.Ordinal);
        var tag = page[page.LastIndexOf('<', at)..page.IndexOf('>', at)];
        Assert.Contains("artbox artbox-flow", tag);
        Assert.Contains("--art-zoom: 1.5", tag);
        Assert.Contains("--art-h: 0.33", tag);
        Assert.Contains("justify-content: flex-end", tag);
        Assert.Contains("data-bleed=\"top-and-sides\"", tag);
        Assert.Contains("art-layer missing", page[at..(at + 600)]);
        Assert.Contains(Checker.Check(SourceRepo.Load(root)).Diagnostics, d => d.Message.Contains("art/essence/basic.png isn't in the book yet"));

        // With the picture in the book it's drawn: written into the page, or asked of the editor's server.
        Directory.CreateDirectory(Path.Combine(root, "art", "essence"));
        File.WriteAllBytes(Path.Combine(root, "art", "essence", "basic.png"), Png);
        Assert.Contains("<div class=\"art-layer\" aria-hidden=\"true\"><img src=\"data:image/png;base64,", Page(root));
        Assert.Contains("src=\"/api/art/file?path=art%2Fessence%2Fbasic.png&amp;t=", Page(root, new HtmlOptions { ArtBase = "/api/art/file?path=" }));
        Assert.DoesNotContain(Checker.Check(SourceRepo.Load(root)).Diagnostics, d => d.Message.Contains("isn't in the book yet"));
    }

    [Fact]
    public void An_art_page_is_a_page_like_any_other_with_boxes_over_its_art()
    {
        var root = TestRepo.Copy();
        Properties.Set(root, "chapter.inside-cover", "art", "art/inside-cover.png");
        var id = Organizer.NewSection(root, "chapter.inside-cover", "Over the art", null);
        var repo = SourceRepo.Load(root);
        var page = repo.Book.All.Single(c => c.Id == "chapter.inside-cover");
        Assert.True(page.UsesSections);
        Assert.Equal([id], page.Passages.Select(p => p.Id));
        var html = Page(root);
        Assert.Contains("matter-page kind-art artbox", html);
        Assert.Contains("Over the art", html[html.IndexOf("kind-art", StringComparison.Ordinal)..]);
        Assert.DoesNotContain("Insert art", html);
        // Nothing to migrate on a page with no boxes yet.
        Assert.Throws<InvalidOperationException>(() => Migrator.Run(TestRepo.Copy()));
    }

    [Fact]
    public void The_properties_panel_offers_art_on_boxes_and_laid_out_pages_and_a_height_once_a_box_has_art()
    {
        var root = TestRepo.Copy();
        var repo = SourceRepo.Load(root);
        string[] Art(string id) => Properties.Describe(repo, id)!.Fields.Where(f => f.Group == "art").Select(f => f.Key).ToArray();
        Assert.Equal(["art", "art_zoom", "art_x", "art_y", "bleed"], Art("passage.essence.basic-principle"));
        Assert.Equal(["art", "art_zoom", "art_x", "art_y", "bleed"], Art("p.j0fr"));
        Assert.Equal(["art", "art_zoom", "art_x", "art_y", "bleed"], Art("chapter.inside-cover"));
        Assert.Empty(Art("chapter.essence"));
        Assert.DoesNotContain(Properties.Describe(repo, "p.j0fr")!.Fields, f => f.Key == "height");

        Properties.Set(root, "p.j0fr", "art", "art/essence/note.png");
        var after = Properties.Describe(SourceRepo.Load(root), "p.j0fr")!;
        Assert.Contains(after.Fields, f => f.Key == "height");
        Assert.Contains(after.Fields, f => f.Key == "vertical_align");
        Assert.Equal("100%", after.Fields.Single(f => f.Key == "art_zoom").Inherited);
    }

    [Fact]
    public void A_new_picture_goes_in_the_books_art_folder_and_the_box_shows_it()
    {
        var root = TestRepo.Copy();
        var info = ArtBoxes.Describe(SourceRepo.Load(root), "passage.essence.basic-principle");
        Assert.Null(info.Picture);
        Assert.Equal("art/essence/basic-principle.png", info.Suggested);

        var rel = ArtBoxes.Upload(root, "passage.essence.basic-principle", "painting.jpg", Png);
        Assert.Equal("art/essence/basic-principle.jpg", rel);
        Assert.True(File.Exists(Path.Combine(root, rel)));
        info = ArtBoxes.Describe(SourceRepo.Load(root), "passage.essence.basic-principle");
        Assert.Equal(rel, info.Picture);
        Assert.True(info.Exists);
        Assert.Contains(rel, info.Pictures);

        // A box that already names its picture gets it at that place.
        Properties.Set(root, "chapter.inside-cover", "art", "art/covers/inside.png");
        Assert.Equal("art/covers/inside.webp", ArtBoxes.Upload(root, "chapter.inside-cover", "x.webp", Png));
        Assert.Throws<ArtBoxException>(() => ArtBoxes.Upload(root, "chapter.inside-cover", "notes.txt", Png));
    }

    [Fact]
    public void The_print_pages_keep_an_art_box_whole_and_run_its_art_past_the_margins()
    {
        Assert.Contains("!el.classList.contains('artbox')", PrintLayout.Script);
        Assert.Contains("[data-bleed]", PrintLayout.Script);
        // Pages are laid out only once the preview has a size: a hidden tab's preview waits (Matt, 2026-12-31).
        Assert.Contains("whenSized(start)", PrintLayout.Script);
        Assert.Contains("align-items: safe center", PrintLayout.Css);
        var body = PrintLayout.BodySize(SourceRepo.Load(TestRepo.SampleRoot).Theme);
        Assert.True(body.W > 0 && body.H > body.W);
    }
}
