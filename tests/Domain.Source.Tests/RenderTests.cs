using System.Text.RegularExpressions;
using Domain.Source.Rendering;
using Domain.Source.Styling;

namespace Domain.Source.Tests;

/// <summary>The milestone's "done when" checks, plus the elements the test chapter needs.</summary>
public class RenderTests
{
    static string Render(string root) => HtmlRenderer.RenderPage(SourceRepo.Load(root));

    [Fact]
    public void Page_has_every_element_the_test_chapter_needs()
    {
        var html = Render(TestRepo.RealRoot);
        Assert.Contains("<span class=\"title-fit\">1: Branching Into New Domains</span>", html);
        Assert.Contains("<span class=\"title-fit\">2: The Essence of Domain</span>", html);
        Assert.Contains("<h2 class=\"headline\" id=\"h.roleplaying\">What is roleplaying?</h2>", html);
        Assert.Matches("<ol class=\"body\"", html);
        Assert.Matches("<ul class=\"body\"", html);
        Assert.Contains("<strong>Fortune adds extra dice to your roll</strong>.", html);
        Assert.Matches("<p class=\"preset-callout\"[^>]*>Roll a d12", html);
        Assert.Equal(5, Regex.Matches(html, "class=\"box preset-sidebar placement-margin\"").Count);
        Assert.Single(Regex.Matches(html, "class=\"box preset-endnote placement-chapter-end\""));
        Assert.Matches("class=\"box preset-table grid\" style=\"--cols: 4\"", html);
        Assert.Equal(4, Regex.Matches(html, "class=\"box preset-cell placement-inline\"").Count);
        Assert.Contains("id=\"glossary-domain.body\"", html);
    }

    [Fact]
    public void Drop_word_only_on_each_chapter_opener()
    {
        var html = Render(TestRepo.RealRoot);
        var drops = Regex.Matches(html, "<span class=\"dropword preset-dropword\">([^<]+)</span>").Select(m => m.Groups[1].Value);
        Assert.Equal(["Imagine", "Welcome"], drops);
    }

    [Fact]
    public void End_note_is_placed_at_the_end_of_its_chapter()
    {
        var html = Render(TestRepo.RealRoot);
        var chapter1 = html[html.IndexOf("id=\"chapter.branching\"")..html.IndexOf("id=\"chapter.essence\"")];
        var endnote = chapter1.IndexOf("preset-endnote");
        Assert.True(endnote > chapter1.LastIndexOf("</div>\n<div class=\"passage\"") && endnote > chapter1.LastIndexOf("Keep an eye out"));
    }

    [Fact]
    public void Changing_the_sidebar_background_changes_every_margin_note()
    {
        var root = TestRepo.Copy();
        var themePath = Path.Combine(root, "theme.yaml");
        File.WriteAllText(themePath, ThemeFile.SetPresetProps(File.ReadAllText(themePath), "sidebar",
            new Dictionary<string, string> { ["background"] = "#123456" }));

        var html = Render(root);
        // One rule styles every margin note; no margin note carries its own background.
        Assert.Matches(@"\.preset-sidebar \{[^}]*background: #123456", html);
        Assert.DoesNotContain("#f4edda; /* sidebar", html);
        Assert.Equal(5, Regex.Matches(html, "class=\"box preset-sidebar ").Count);
        Assert.DoesNotMatch("class=\"box preset-sidebar[^\"]*\"[^>]*style=", html);
    }

    [Fact]
    public void Changing_the_body_record_changes_every_BODY()
    {
        var root = TestRepo.Copy();
        var body = Path.Combine(root, "data", "domains", "body.yaml");
        File.WriteAllText(body, File.ReadAllText(body).Replace("glyph: \"▲\"", "glyph: \"♦\"").Replace("#b0442c", "#0a7d3c"));

        var html = Render(root);
        var refs = Regex.Matches(html, "<a class=\"domain-ref preset-domain\" href=\"#glossary-domain.body\"[^>]*>(.*?)</a>");
        Assert.Equal(8, refs.Count);   // every BODY in the sample: 6 in chapter 1, 2 in chapter 2
        Assert.All(refs, m =>
        {
            Assert.Contains("--domain-color: #0a7d3c", m.Value);
            Assert.Contains("<span class=\"glyph\" aria-hidden=\"true\">♦</span><span class=\"word\">BODY</span>", m.Value);
        });
        Assert.DoesNotContain("▲", html);
    }
}
