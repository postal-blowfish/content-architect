using Domain.Source.Rendering;
using Domain.Source.Styling;

namespace Domain.Source.Tests;

/// <summary>The palette: named colors with a light and a dark value (Matt, 2026-12-26).</summary>
public class PaletteTests
{
    [Fact]
    public void Moving_the_colors_into_the_palette_names_them_and_keeps_both_themes_the_same()
    {
        // Colors of the test's own, written out the way a theme was before the palette: a preset
        // with a color as hex and one at an opacity, and a dark scheme swap with a comment that
        // names it. Matt's own theme has moved its colors already, so the test doesn't use them.
        var root = TestRepo.Copy();
        var path = Path.Combine(root, "theme.yaml");
        var y = ThemeFile.AddItem(File.ReadAllText(path), "presets", "testbox", new Dictionary<string, string>
        {
            ["kind"] = "container", ["placement"] = "inline", ["role"] = "body",
            ["background"] = "#123456", ["border_width"] = "1px", ["border_color"] = "#abcdef80",
        });
        const string swap = "    \"#123456\": \"#654321\"       # test box\n";
        y = y.Contains("\nschemes:\n  dark:\n") ? y.Replace("\nschemes:\n  dark:\n", "\nschemes:\n  dark:\n" + swap)
          : y.Contains("\nschemes:\n") ? y.Replace("\nschemes:\n", "\nschemes:\n  dark:\n" + swap)
          : y + "\nschemes:\n  dark:\n" + swap;
        File.WriteAllText(path, y);
        var before = SourceRepo.Load(root).Theme;
        Assert.Equal(["#123456", "#abcdef"], ThemeEditor.LooseColors(before).Order());

        var (colors, props) = new ThemeEditor(root).MoveColorsIntoPalette();
        var theme = SourceRepo.Load(root).Theme;

        Assert.Equal(2, colors);
        Assert.Equal(2, props);
        var box = theme.Presets["testbox"];
        Assert.Equal("test-box", box.Get("background"));   // named by the scheme's comment
        Assert.Equal("#123456", theme.Palette["test-box"]["light"]);
        Assert.Equal("#654321", theme.Palette["test-box"]["dark"]);
        var border = Assert.Single(Palette.Names(box.Get("border_color")!));
        Assert.Equal($"{border} 50%", box.Get("border_color"));   // the opacity carries over
        Assert.Equal("#abcdef", theme.Palette[border]["light"]);
        Assert.Matches("^#[0-9a-f]{6}$", theme.Palette[border]["dark"]);
        Assert.Empty(ThemeEditor.LooseColors(theme));
        Assert.Empty(theme.Schemes.GetValueOrDefault("dark") ?? new());
        Assert.DoesNotContain(Display.Problems(theme), p => p.Error);

        // The page reads the same: the light colors come from the palette's variables, and dark
        // gives each its dark value, for presets and the page's own colors alike.
        var css = ThemeCss.Generate(theme);
        Assert.Contains("--pal-test-box: #123456;", css);
        Assert.Contains("background: var(--pal-test-box)", css);
        var dark = Display.SchemesCss(theme, css + PageAssets.BaseCss);
        Assert.Contains("--pal-test-box: #654321", dark);
        var backdrop = $"html.scheme-dark {{ background: {Display.Schemes(before)["dark"]["#e9e1cc"]}; }}";
        Assert.Contains(backdrop, Display.SchemesCss(before, ThemeCss.Generate(before) + PageAssets.BaseCss));
        Assert.Contains(backdrop, dark);
    }

    [Fact]
    public void A_name_at_an_opacity_mixes_with_transparent_and_a_hex_with_opacity_keeps_it_in_dark()
    {
        var theme = new Theme();
        theme.Palette["parchment"] = new() { ["light"] = "#f4edda", ["dark"] = "#2c261d" };
        Assert.Equal("var(--pal-parchment)", Palette.Css(theme, "parchment"));
        Assert.Equal("color-mix(in srgb, var(--pal-parchment) 85%, transparent)", Palette.Css(theme, "parchment 85%"));
        Assert.Equal("2px 2px 0px color-mix(in srgb, var(--pal-parchment) 40%, transparent)", Palette.Css(theme, "2px 2px 0px parchment 40%"));
        Assert.Equal("#123456", Palette.Css(theme, "#123456"));

        theme.Presets["box"] = new Preset { Name = "box", Props = new() { ["kind"] = "container", ["background"] = "#f4edda80" } };
        var dark = Display.SchemesCss(theme, ThemeCss.Generate(theme));
        Assert.Contains("background: #2c261d80", dark);
    }

    [Fact]
    public void Suggested_dark_and_light_counterparts_undo_each_other()
    {
        foreach (var use in new[] { "surface", "line", "text" })
            foreach (var hex in new[] { "#f4edda", "#7a2e1c", "#bfa877", "#2b2418" })
            {
                var back = ColorMath.ToLight(ColorMath.ToDark(hex, use), use);
                var (r1, g1, b1) = ColorMath.Rgb(hex);
                var (r2, g2, b2) = ColorMath.Rgb(back);
                Assert.True(Math.Abs(r1 - r2) + Math.Abs(g1 - g2) + Math.Abs(b1 - b2) < 0.08, $"{hex} {use} came back as {back}");
            }
    }

    [Fact]
    public void A_palette_color_in_use_cant_be_deleted_and_a_rename_carries_the_presets()
    {
        var root = TestRepo.Copy();
        var editor = new ThemeEditor(root);
        editor.MoveColorsIntoPalette();
        Assert.Throws<ThemeEditException>(() => editor.DeletePaletteColor("sidebar"));
        editor.RenamePaletteColor("sidebar", "parchment");
        var theme = SourceRepo.Load(root).Theme;
        Assert.Equal("parchment", theme.Presets["sidebar"].Get("background"));
        Assert.Equal("parchment", theme.Presets["endnote"].Get("background"));
        editor.AddPaletteColor("spare", "#ffffff", "#000000");
        editor.SetPaletteColor("spare", null, "#111111");
        Assert.Equal("#111111", SourceRepo.Load(root).Theme.Palette["spare"]["dark"]);
        editor.DeletePaletteColor("spare");
        Assert.False(SourceRepo.Load(root).Theme.Palette.ContainsKey("spare"));
    }
}

/// <summary>Sharp shadows on boxes: a drop shadow and an inner one (Matt, 2026-12-26).</summary>
public class ShadowTests
{
    [Fact]
    public void A_preset_draws_its_drop_and_inner_shadow_and_a_section_can_set_its_own()
    {
        var theme = new Theme();
        theme.Palette["ink"] = new() { ["light"] = "#221c12", ["dark"] = "#e6dccb" };
        theme.Presets["note"] = new Preset { Name = "note", Props = new() { ["kind"] = "container", ["drop_shadow"] = "2px 2px 0px ink 15%", ["inner_shadow"] = "1px 1px 0px #00000026" } };
        Assert.Contains("box-shadow: 2px 2px 0px color-mix(in srgb, var(--pal-ink) 15%, transparent), inset 1px 1px 0px #00000026", ThemeCss.Generate(theme));
        Assert.Contains("box-shadow: 3px 3px 0px #00000033", Formats.Css(theme, new Dictionary<string, string> { ["drop_shadow"] = "3px 3px 0px #00000033" }));
        Assert.Contains(StyleCatalog.Preset, s => s.Key == "drop_shadow" && s.Default.Contains(" 0px "));
    }
}
