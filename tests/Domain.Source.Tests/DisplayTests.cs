using System.Net.Http;
using System.Text.Json;
using Domain.Source.Checking;
using Domain.Source.Rendering;
using Domain.Source.Server;
using Domain.Source.Styling;

namespace Domain.Source.Tests;

/// <summary>Slice 7: contexts (where the publication is read) and reading themes, from theme.yaml.</summary>
public class DisplayTests
{
    [Fact]
    public void Contexts_and_schemes_load_from_the_theme()
    {
        var theme = SourceRepo.Load(TestRepo.SampleRoot).Theme;
        Assert.Equal(["hardcover", "tablet", "phone", "app"], Display.Contexts(theme).Select(c => c.Name));
        var phone = Display.Context(theme, "phone")!;
        Assert.Equal((390, (int?)null, 0.95, "inline"), (phone.Width, phone.Height, phone.Scale, phone.Sidebars));
        Assert.Equal(1056, Display.Context(theme, "hardcover")!.Height);
        // Dark comes from the theme's own colors: each palette color's dark value, or schemes: dark.
        var dark = Display.Schemes(theme)["dark"];
        Assert.NotEmpty(dark);
        Assert.All(Palette.Swaps(theme), kv => Assert.Equal(kv.Value, dark[kv.Key]));
        Assert.Equal(4, theme.With(new ThemeDrafts()).Contexts.Count);   // the format editor's live copy keeps them
    }

    [Fact]
    public void A_scheme_swaps_only_the_rules_that_use_its_colors()
    {
        var theme = SourceRepo.Load(TestRepo.SampleRoot).Theme;
        var css = Display.SchemesCss(theme, ThemeCss.Generate(theme) + PageAssets.BaseCss);
        // The sidebar's own settings, each gone dark, so Matt can restyle the sidebar without this
        // test pinning its colors or border: a palette color through its variable, a color written
        // out through the swap list.
        var sidebar = theme.Presets["sidebar"];
        var swaps = Display.Schemes(theme)["dark"];
        string[] keys = ["color", "background", "border_color"];
        if (keys.All(k => Palette.IsRef(theme, sidebar.Get(k)!)))
            foreach (var name in keys.SelectMany(k => Palette.Names(sidebar.Get(k)!)))
                Assert.Matches($@"html\.scheme-dark \{{[^}}]*--pal-{name}: {theme.Palette[name]["dark"]}", css);
        else
        {
            string Dark(string key) => swaps[sidebar.Get(key)!.ToLowerInvariant()];
            Assert.Contains($"html.scheme-dark .preset-sidebar {{ color: {Dark("color")}; background: {Dark("background")}; " +
                            $"border: {sidebar.Get("border_width")} solid {Dark("border_color")}; }}", css);
        }
        // The page's own backdrop (written out in the base styles) swaps too.
        Assert.Contains($"html.scheme-dark {{ background: {swaps["#e9e1cc"]}; }}", css);
        // The same again for devices set to dark, unless the page is held to light.
        Assert.Contains("@media (prefers-color-scheme: dark) {\nhtml:not(.scheme-light) ", css);
        Assert.Contains($"html:not(.scheme-light) {{ background: {swaps["#e9e1cc"]}; }}", css);
        Assert.DoesNotContain(".title", css);
        Assert.DoesNotContain("@font-face", css);
    }

    [Fact]
    public void A_context_sets_the_type_scale_and_the_sidebar_rule()
    {
        var theme = SourceRepo.Load(TestRepo.SampleRoot).Theme;
        Assert.Equal("html { font-size: 95%; }\n.placement-margin { float: none !important; width: auto !important; margin: 1.2rem 0 !important; }\n",
                     Display.ContextCss(theme, "phone").Replace("\r\n", "\n"));
        Assert.Equal("", Display.ContextCss(theme, "tablet"));
        Assert.Equal("", Display.ContextCss(theme, "nowhere"));
    }

    [Fact]
    public void The_page_follows_the_device_unless_held_to_a_theme()
    {
        var repo = SourceRepo.Load(TestRepo.SampleRoot);
        var page = HtmlRenderer.RenderPage(repo);
        Assert.Contains("<html lang=\"en\">", page);
        Assert.Contains("<style id=\"scheme-css\">", page);
        Assert.DoesNotContain("context-css", page);
        var held = HtmlRenderer.RenderPage(repo, new HtmlOptions { Scheme = "light", Context = "phone" });
        Assert.Contains("<html lang=\"en\" class=\"scheme-light\">", held);
        Assert.Contains("<style id=\"context-css\">", held);
        Assert.DoesNotContain("class=\"scheme-", HtmlRenderer.RenderPage(repo, new HtmlOptions { Scheme = "x\" onload=\"y" }));
    }

    [Fact]
    public void Check_reports_a_context_or_scheme_it_cannot_use()
    {
        var root = TestRepo.Copy();
        var path = Path.Combine(root, "theme.yaml");
        // A scheme entry of the test's own that swaps something that isn't a color.
        var text = File.ReadAllText(path).Replace("    width: 390\n", "    width: tiny\n    sparkle: yes\n");
        const string bad = "  dark:\n    \"plum\": \"#2a2419\"\n";
        text = text.Contains("\nschemes:\n  dark:\n") ? text.Replace("\nschemes:\n  dark:\n", "\nschemes:\n" + bad)
             : text.Contains("\nschemes:\n") ? text.Replace("\nschemes:\n", "\nschemes:\n" + bad)
             : text + "\nschemes:\n" + bad;
        File.WriteAllText(path, text);
        var d = Checker.Check(SourceRepo.Load(root)).Diagnostics;
        Assert.Contains(d, x => x.Severity == Severity.Error && x.Message.Contains("Context phone: width"));
        Assert.Contains(d, x => x.Severity == Severity.Warning && x.Message.Contains("sparkle isn't a context setting"));
        Assert.Contains(d, x => x.Severity == Severity.Error && x.Message.Contains("plum isn't a color"));
    }

    [Fact]
    public void The_bundle_carries_the_contexts_and_schemes()
    {
        var repo = SourceRepo.Load(TestRepo.SampleRoot);
        var json = BundleWriter.Build(repo);
        Assert.Equal(390, (int)json["display"]!["contexts"]!["phone"]!["width"]!);
        var dark = Display.Schemes(repo.Theme)["dark"];
        Assert.NotEmpty(dark);
        Assert.All(dark, kv => Assert.Equal(kv.Value, (string)json["display"]!["schemes"]!["dark"]![kv.Key]!));
    }

    [Fact]
    public async Task The_editor_lists_contexts_and_draws_the_preview_in_one()
    {
        var root = TestRepo.Copy();
        var server = new FormatServer(root, FormatServer.FreePort());
        var url = server.Start();
        try
        {
            using var http = new HttpClient { BaseAddress = new Uri(url) };
            using var display = JsonDocument.Parse(await http.GetStringAsync("/api/display"));
            Assert.Equal(4, display.RootElement.GetProperty("contexts").GetArrayLength());
            Assert.Equal(["light", "dark"], display.RootElement.GetProperty("schemes").EnumerateArray().Select(x => x.GetString()));   // the preview's switch offers dark
            var phone = await http.GetStringAsync("/preview?context=phone");
            Assert.Contains("<html lang=\"en\" class=\"scheme-light\">", phone);
            Assert.Contains("html { font-size: 95%; }", phone);
        }
        finally
        {
            server.Stop();
        }
    }
}
