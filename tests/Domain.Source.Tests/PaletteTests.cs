using Domain.Source.Rendering;
using Domain.Source.Styling;

namespace Domain.Source.Tests;

/// <summary>The palette: named colors with a light and a dark value (Matt, 2026-12-26).</summary>
public class PaletteTests
{
    [Fact]
    public void Moving_the_colors_into_the_palette_names_them_and_keeps_both_themes_the_same()
    {
        var root = TestRepo.Copy();
        var before = SourceRepo.Load(root).Theme;
        var (colors, props) = new ThemeEditor(root).MoveColorsIntoPalette();
        var theme = SourceRepo.Load(root).Theme;

        Assert.True(colors >= 13);
        Assert.True(props > 10);
        Assert.Equal("#f4edda", theme.Palette["sidebar"]["light"]);
        Assert.Equal("#2c261d", theme.Palette["sidebar"]["dark"]);
        Assert.Equal("sidebar", theme.Presets["sidebar"].Get("background"));
        Assert.Equal("page", Palette.Entries(theme).First(e => e.Name == "page").Name);
        Assert.Empty(ThemeEditor.LooseColors(theme));
        Assert.Empty(theme.Schemes.GetValueOrDefault("dark") ?? new());
        Assert.DoesNotContain(Display.Problems(theme), p => p.Error);

        // The page reads the same: the light colors come from the palette's variables, and dark
        // gives each its dark value, for presets and the page's own colors alike.
        var css = ThemeCss.Generate(theme);
        Assert.Contains("--pal-sidebar: #f4edda;", css);
        Assert.Contains("background: var(--pal-sidebar)", css);
        var dark = Display.SchemesCss(theme, css + PageAssets.BaseCss);
        Assert.Contains("--pal-sidebar: #2c261d", dark);
        Assert.Contains("html.scheme-dark { background: #12100d; }", dark);
        Assert.Contains("html.scheme-dark { background: #12100d; }", Display.SchemesCss(before, ThemeCss.Generate(before) + PageAssets.BaseCss));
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
