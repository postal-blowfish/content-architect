using System.Text.RegularExpressions;
using Domain.Source.Rendering;
using Domain.Source.Styling;

namespace Domain.Source.Tests;

/// <summary>The milestone's "done when" checks, plus the elements the test chapter needs.</summary>
public class RenderTests
{
    static string Render(string root) => HtmlRenderer.RenderPage(SourceRepo.Load(root));

    /// <summary>Chapters 1 and 2 only: the bs3 test chapters, whose counts these tests pin.</summary>
    static string Bs3(string html) => html[..html.IndexOf("id=\"chapter.marshall\"", StringComparison.Ordinal)];

    [Fact]
    public void Page_has_every_element_the_test_chapter_needs()
    {
        var page = Render(TestRepo.RealRoot);
        Assert.Contains("id=\"glossary-domain.body\"", page);
        var html = Bs3(page);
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
    }

    [Fact]
    public void Drop_word_only_on_each_chapter_opener()
    {
        var html = Render(TestRepo.RealRoot);
        var drops = Regex.Matches(html, "<span class=\"dropword preset-dropword\">([^<]+)</span>").Select(m => m.Groups[1].Value);
        Assert.Equal(["Imagine", "Welcome", "Placeholder"], drops);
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
        Assert.Equal(6, Regex.Matches(html, "class=\"box preset-sidebar ").Count);   // 5 in the bs3 chapters, 1 in the Marshall chapter
        Assert.DoesNotMatch("class=\"box preset-sidebar[^\"]*\"[^>]*style=", html);
    }

    [Fact]
    public void Changing_the_body_record_changes_every_BODY()
    {
        var root = TestRepo.Copy();
        var body = Path.Combine(root, "data", "domains", "body.yaml");
        File.WriteAllText(body, File.ReadAllText(body).Replace("#b0442c", "#0a7d3c"));

        var html = Render(root);
        var refs = Regex.Matches(Bs3(html), "<a class=\"domain-ref preset-domain\" href=\"#glossary-domain.body\"[^>]*>(.*?)</a>");
        Assert.Equal(8, refs.Count);   // every BODY in the sample: 6 in chapter 1, 2 in chapter 2
        Assert.All(refs, m =>
        {
            Assert.Contains("--domain-color: #0a7d3c", m.Value);
            Assert.Matches("<svg class=\"glyph symbol\" aria-hidden=\"true\" viewBox=\"110 56 80 112\"[^>]*><use href=\"#symbol-body\"/></svg><span class=\"word\">BODY</span>", m.Value);
        });
        Assert.DoesNotContain("#b0442c", html);
    }

    [Fact]
    public void Each_symbol_is_defined_once_and_draws_in_its_record_color()
    {
        var html = Render(TestRepo.RealRoot);
        foreach (var slug in new[] { "body", "mind", "ego" })
            Assert.Single(Regex.Matches(html, $"<symbol id=\"symbol-{slug}\" viewBox="));
        // The symbol files carry no color: every shape takes the text color.
        var defs = html[html.IndexOf("<svg class=\"symbol-defs\"", StringComparison.Ordinal)..html.IndexOf("</svg>", StringComparison.Ordinal)];
        Assert.DoesNotMatch("fill=\"#", defs);
        Assert.DoesNotContain("metadata", defs);
        // The eye's clip path is renamed so another symbol's IDs can't clash with it.
        Assert.Contains("<clipPath id=\"symbol-ego-split\">", defs);
        Assert.Contains("clip-path=\"url(#symbol-ego-split)\"", defs);
        Assert.Contains("--domain-color: #3a8a4c", html);   // EGO's green
    }

    [Fact]
    public void An_attribute_draws_its_symbol_in_its_domains_color()
    {
        var root = TestRepo.Copy();
        var passage = Path.Combine(root, "text", "ch01-branching", "unique.passage");
        File.WriteAllText(passage, File.ReadAllText(passage) + "\nRoll @[attr.physique] or @[attr.empathy]. ^p.tst1\n");
        var body = Path.Combine(root, "data", "domains", "body.yaml");
        File.WriteAllText(body, File.ReadAllText(body).Replace("#b0442c", "#0a7d3c"));

        var html = Render(root);
        var physique = Regex.Match(html, "<a class=\"domain-ref preset-domain\" href=\"#glossary-attr.physique\"[^>]*>(.*?)</a>").Value;
        Assert.Contains("--domain-color: #0a7d3c", physique);   // BODY's color, changed: attributes follow it
        Assert.Contains("<use href=\"#symbol-attributes-physique\"/></svg><span class=\"word\">Physique</span>", physique);
        Assert.Matches("href=\"#glossary-attr.empathy\"[^>]*--domain-color: #3a8a4c", html);   // EGO's green
        Assert.Single(Regex.Matches(html, "<symbol id=\"symbol-attributes-physique\" viewBox="));
        Assert.Matches("id=\"glossary-attr.physique\" style=\"--domain-color: #0a7d3c\"", html);
    }

    [Fact]
    public void A_record_without_a_symbol_falls_back_to_its_text_glyph()
    {
        var root = TestRepo.Copy();
        var body = Path.Combine(root, "data", "domains", "body.yaml");
        File.WriteAllText(body, File.ReadAllText(body).Replace("symbol: body.svg\n", "").Replace("glyph: \"▲\"", "glyph: \"♦\""));

        var html = Render(root);
        Assert.Contains("<span class=\"glyph\" aria-hidden=\"true\">♦</span><span class=\"word\">BODY</span>", html);
        Assert.DoesNotContain("symbol-body", html);
        Assert.Contains("<use href=\"#symbol-mind\"/>", html);
    }

    [Fact]
    public void The_Marshall_chapter_draws_cards_stat_blocks_values_and_rolls()
    {
        var html = Render(TestRepo.RealRoot);
        var ch3 = html[html.IndexOf("id=\"chapter.marshall\"", StringComparison.Ordinal)..];
        Assert.Contains("<span class=\"title-fit\">3: The Marshall</span>", ch3);
        Assert.Equal(2, Regex.Matches(ch3, "<div class=\"card card-power\"").Count);
        Assert.Single(Regex.Matches(ch3, "<div class=\"card statblock card-creature\""));
        Assert.Single(Regex.Matches(ch3, "<div class=\"card card-power nested\" data-record=\"power.ash-wolf-bite\""));
        Assert.Contains("<button type=\"button\" class=\"roll\" data-roll=\"2d20 + PHY | DEF\">", ch3);
        Assert.Contains("<button type=\"button\" class=\"roll\" data-roll=\"2d20 + TAL\">", ch3);
        Assert.Contains("<a class=\"ref\" href=\"#sec.marshall.powers\">Powers</a>", ch3);
        Assert.Contains("<a class=\"ref\" href=\"#glossary-power.uppercut\" data-ref=\"power.uppercut\">the uppercut</a>", ch3);
        Assert.DoesNotContain("embed-placeholder", ch3);
    }

    /// <summary>Milestone 2's "done when": one YAML edit changes the chapter on rebuild.</summary>
    [Fact]
    public void Changing_Uppercuts_cost_updates_the_Marshall_chapter()
    {
        string Costs(string html) => string.Join(",", Regex.Matches(html, "title=\"From power.uppercut.cost\">(\\d+)<").Select(m => m.Groups[1].Value));
        Assert.Equal("3,3", Costs(Render(TestRepo.RealRoot)));

        var root = TestRepo.Copy();
        var path = Path.Combine(root, "data", "powers", "uppercut.yaml");
        File.WriteAllText(path, File.ReadAllText(path).Replace("cost: 3", "cost: 4"));
        var html = Render(root);
        Assert.Equal("4,4", Costs(html));
        Assert.Matches("data-record=\"power.uppercut\">[\\s\\S]*?<dt>Cost</dt><dd>4</dd>", html);
    }
}
