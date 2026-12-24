using Domain.Source.Server;

namespace Domain.Source.Tests;

/// <summary>The editor window's dark theme, made from each page's light CSS (Matt, 2026-12-24).</summary>
public class UiThemeTests
{
    [Fact]
    public void Light_surfaces_go_dark_and_ink_goes_light_with_the_hue_kept()
    {
        var css = UiTheme.DarkOverrides(".card { background: #fcf9f1; color: #221c12; border: 1px solid #e0d5b8; }");
        Assert.Contains("html.ui-dark .card {", css);
        var bg = System.Text.RegularExpressions.Regex.Match(css, @"background: (#\w+)").Groups[1].Value;
        var fg = System.Text.RegularExpressions.Regex.Match(css, @"color: (#\w+)").Groups[1].Value;
        Assert.True(Convert.ToInt32(bg[1..3], 16) < 0x30, bg);
        Assert.True(Convert.ToInt32(fg[1..3], 16) > 0xc0, fg);
    }

    [Fact]
    public void Dark_surfaces_and_marked_previews_are_left_alone()
    {
        var css = UiTheme.DarkOverrides(
            "header { background: #2b2418; color: #fcf9f1; } header button { color: #e6dcc4; } " +
            ".drawn { background: #fcf9f1; /*light*/ } .x:hover { background: #7a2e1c; } .x { background: #fff; }");
        Assert.DoesNotContain("header", css);
        Assert.DoesNotContain(".drawn", css);
        Assert.Contains("html.ui-dark .x {", css);
    }

    [Fact]
    public void Every_editor_page_is_served_with_its_dark_theme_and_switch()
    {
        foreach (var page in new[] { AppPage.Html, RecordsPage.Html, EditorPage.Html })
        {
            var html = UiTheme.WithDark(page);
            Assert.Contains("<style id=\"ui-dark\">", html);
            Assert.Contains("localStorage.getItem('ui.theme')", html);
            Assert.True(html.IndexOf("id=\"ui-dark\"") < html.IndexOf("</head>"));
        }
        Assert.Contains("id=\"ui-dark-toggle\"", AppPage.Html);
    }
}
