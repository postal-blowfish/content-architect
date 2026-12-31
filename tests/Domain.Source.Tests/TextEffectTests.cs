using Domain.Source.Checking;
using Domain.Source.Prose;
using Domain.Source.Rendering;
using Domain.Source.Styling;

namespace Domain.Source.Tests;

/// <summary>Shadows and outlines on the letters themselves (Matt, 2026-12-31), for text over art.</summary>
public class TextEffectTests
{
    [Fact]
    public void A_text_shadow_and_outline_take_their_parts_and_a_palette_color()
    {
        var theme = SourceRepo.Load(TestRepo.SampleRoot).Theme;
        Assert.Null(Formats.Problem(theme, "text_shadow", "2px 2px 0px #000000b3"));
        Assert.Null(Formats.Problem(theme, "text_shadow", "-1px 2px black"));
        Assert.Null(Formats.Problem(theme, "text_shadow", "1px 1px 0px parchment 40%"));
        Assert.Null(Formats.Problem(theme, "text_shadow", "none"));
        Assert.NotNull(Formats.Problem(theme, "text_shadow", "2px #000"));
        Assert.Null(Formats.Problem(theme, "text_outline", "1px #000000"));
        Assert.Null(Formats.Problem(theme, "text_outline", "0.5pt ink 60%"));
        Assert.NotNull(Formats.Problem(theme, "text_outline", "#000 1px"));

        var css = Formats.Css(theme, new Dictionary<string, string> { ["text_shadow"] = "2px 2px 0px #000000b3", ["text_outline"] = "1px #000000" });
        Assert.Contains("text-shadow: 2px 2px 0px #000000b3", css);
        // Drawn behind the letters at twice the width, so the width given is what shows round them.
        Assert.Contains("-webkit-text-stroke: calc(1px * 2) #000000", css);
        Assert.Contains("paint-order: stroke fill", css);
    }

    [Fact]
    public void A_preset_and_a_box_carry_them_and_check_reports_a_bad_one()
    {
        var root = TestRepo.Copy();
        var theme = Path.Combine(root, "theme.yaml");
        File.WriteAllText(theme, ThemeFile.SetPresetProps(File.ReadAllText(theme), "callout",
            new Dictionary<string, string> { ["text_shadow"] = "1px 1px 0px #00000080", ["text_outline"] = "1px #ffffff" }));
        var generated = ThemeCss.Generate(SourceRepo.Load(root).Theme);
        Assert.Matches(@"\.preset-callout \{[^}]*text-shadow: 1px 1px 0px #00000080[^}]*-webkit-text-stroke: calc\(1px \* 2\) #ffffff", generated);

        Properties.Set(root, "passage.essence.basic-principle", "text_shadow", "2px 2px 0px #000000b3");
        var repo = SourceRepo.Load(root);
        var shadow = Properties.Describe(repo, "passage.essence.basic-principle")!.Fields.Single(f => f.Key == "text_shadow");
        Assert.Equal("shadow", shadow.Type);
        Assert.Equal("2px 2px 0px #000000b3", shadow.Value);
        // It passes down to the text inside, as color does.
        Assert.Contains(Properties.Describe(repo, "p.ir83")!.Fields, f => f.Key == "text_shadow" && f.Inherited == "2px 2px 0px #000000b3");
        Assert.Contains("text-shadow: 2px 2px 0px #000000b3", HtmlRenderer.RenderPage(repo));
        Assert.Throws<BlockEditException>(() => Properties.Set(root, "passage.essence.basic-principle", "text_outline", "thick"));

        File.WriteAllText(theme, ThemeFile.SetPresetProps(File.ReadAllText(theme), "callout", new Dictionary<string, string> { ["text_outline"] = "thick white" }));
        Assert.Contains(Checker.Check(SourceRepo.Load(root)).Diagnostics, d => d.Message.Contains("Preset callout: Text outline"));
    }
}
