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
        var page = Render(TestRepo.SampleRoot);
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
        var html = Render(TestRepo.SampleRoot);
        var drops = Regex.Matches(html, "<span class=\"dropword preset-dropword\">([^<]+)</span>").Select(m => m.Groups[1].Value);
        Assert.Equal(["Imagine", "Welcome", "Placeholder"], drops);
    }

    [Fact]
    public void End_note_is_placed_at_the_end_of_its_chapter()
    {
        var html = Render(TestRepo.SampleRoot);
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
        var body = Path.Combine(TestRepo.Rules(root), "data", "domains", "body.yaml");
        File.WriteAllText(body, File.ReadAllText(body).Replace("#b0442c", "#0a7d3c"));

        var html = Render(root);
        var refs = Regex.Matches(Bs3(html), "<a class=\"domain-ref preset-domain\" href=\"#glossary-domain.body\"[^>]*>(.*?)</a>");
        Assert.Equal(8, refs.Count);   // every BODY in the sample: 6 in chapter 1, 2 in chapter 2
        Assert.All(refs, m =>
        {
            Assert.Contains("--domain-color: #0a7d3c", m.Value);
            Assert.Matches("<svg class=\"glyph symbol\" aria-hidden=\"true\" style=\"[^\"]*\"><use href=\"#symbol-body\"[^>]*/></svg><span class=\"word\">BODY</span>", m.Value);
        });
        Assert.DoesNotContain("#b0442c", html);
    }

    [Fact]
    public void Each_symbol_is_defined_once_and_draws_in_its_record_color()
    {
        var html = Render(TestRepo.SampleRoot);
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
        TestRepo.AddBlocks(root, "ch01-branching", "unique", "Roll @[attr.physique] or @[attr.empathy]. ^p.tst1", "p.tst1");
        var body = Path.Combine(TestRepo.Rules(root), "data", "domains", "body.yaml");
        File.WriteAllText(body, File.ReadAllText(body).Replace("#b0442c", "#0a7d3c"));

        var html = Render(root);
        var physique = Regex.Match(html, "<a class=\"domain-ref preset-domain\" href=\"#glossary-attr.physique\"[^>]*>(.*?)</a>").Value;
        Assert.Contains("--domain-color: #0a7d3c", physique);   // BODY's color, changed: attributes follow it
        Assert.Contains("<use href=\"#symbol-attributes-physique\" xlink:href=\"#symbol-attributes-physique\" width=\"100%\" height=\"100%\"/></svg><span class=\"word\">Physique</span>", physique);
        Assert.Matches("href=\"#glossary-attr.empathy\"[^>]*--domain-color: #3a8a4c", html);   // EGO's green
        Assert.Single(Regex.Matches(html, "<symbol id=\"symbol-attributes-physique\" viewBox="));
        Assert.Matches("id=\"glossary-attr.physique\"[^>]* style=\"--domain-color: #0a7d3c\"", html);
    }

    [Fact]
    public void Outcomes_and_currencies_draw_as_symbols_with_glossary_groups()
    {
        var root = TestRepo.Copy();
        TestRepo.AddBlocks(root, "ch01-branching", "unique", "A @[outcome.messy] result costs @[currency.inspiration]. ^p.tst2", "p.tst2");

        var html = Render(root);
        Assert.Matches("<a class=\"domain-ref preset-domain\" href=\"#glossary-outcome.messy\"[^>]*--domain-color: #cf6420[^>]*>" +
                       "<svg class=\"glyph symbol\"[^>]*><use href=\"#symbol-outcomes-messy\"[^>]*/></svg><span class=\"word\">Messy</span></a>", html);
        Assert.Contains("href=\"#glossary-currency.inspiration\"", html);
        var glossary = html[html.IndexOf("id=\"glossary\"", StringComparison.Ordinal)..];
        Assert.Contains("<h3 class=\"header glossary-group\">Outcomes</h3>", glossary);
        Assert.Contains("<h3 class=\"header glossary-group\">Currencies</h3>", glossary);
        Assert.True(glossary.IndexOf(">Currencies<", StringComparison.Ordinal) < glossary.IndexOf(">Domains<", StringComparison.Ordinal));
    }

    [Fact]
    public void A_symbol_can_mark_out_its_icon_or_its_text_with_a_color_of_its_own()
    {
        var root = TestRepo.Copy();
        var body = Path.Combine(TestRepo.Rules(root), "data", "domains", "body.yaml");
        File.WriteAllText(body, File.ReadAllText(body) + "icon_color: \"#112233\"\n");
        var mind = Path.Combine(TestRepo.Rules(root), "data", "domains", "mind.yaml");
        File.WriteAllText(mind, File.ReadAllText(mind) + "text_color: \"#445566\"\n");

        var html = Render(root);
        var bodyRef = Regex.Match(html, "<a class=\"domain-ref preset-domain\" href=\"#glossary-domain.body\"[^>]*>(.*?)</a>").Value;
        Assert.Contains("--domain-color: #b0442c", bodyRef);                    // the word keeps the whole symbol's color
        Assert.Matches("<svg class=\"glyph symbol\"[^>]*style=\"[^\"]*; color: #112233\"", bodyRef);
        var mindRef = Regex.Match(html, "<a class=\"domain-ref preset-domain\" href=\"#glossary-domain.mind\"[^>]*>(.*?)</a>").Value;
        Assert.Contains("<span class=\"word\" style=\"color: #445566\">MIND</span>", mindRef);
        Assert.DoesNotContain("; color:", mindRef);
    }

    [Fact]
    public void The_symbol_sample_shows_every_symbol_and_its_glossary_entry()
    {
        var html = HtmlRenderer.RenderSymbolSample(SourceRepo.Load(TestRepo.SampleRoot));
        Assert.Equal(18, Regex.Matches(html, "<a class=\"domain-ref").Count);   // 3 domains, 6 attributes, 6 outcomes, 3 currencies
        Assert.Equal(18, Regex.Matches(html, "class=\"glossary-entry\"").Count);
        Assert.Contains("<use href=\"#symbol-currency-skill-point\"", html);
    }

    [Fact]
    public void Black_and_white_is_a_switch_on_the_page()
    {
        var repo = SourceRepo.Load(TestRepo.SampleRoot);
        var color = HtmlRenderer.RenderPage(repo);
        var mono = HtmlRenderer.RenderPage(repo, new HtmlOptions { Mono = true });
        Assert.Contains("<body>", color);
        Assert.Contains("<body class=\"mono\">", mono);
        // One rule set turns every color to the ink, so the editor can flip the class without a rebuild.
        Assert.Contains("body.mono .domain-ref, body.mono .glossary-entry { --domain-color: var(--mono-ink) !important; }", mono);
        Assert.Equal(color.Replace("<body>", "<body class=\"mono\">"), mono);
    }

    [Fact]
    public void A_symbol_is_placed_by_its_own_viewbox_once_and_keeps_its_files_paint()
    {
        var html = HtmlRenderer.RenderSymbolTest(SourceRepo.Load(TestRepo.SampleRoot));
        // The box round a reference has no viewBox of its own: giving it the file's viewBox too drew
        // the symbol shifted by the viewBox's origin (BODY, MIND and EGO by different amounts).
        Assert.DoesNotMatch("<svg class=\"glyph symbol\"[^>]*viewBox", html);
        Assert.Contains("<symbol id=\"symbol-body\" viewBox=\"97 60 106 106\">", html);   // square, centred on the drop
        // The outcomes set fill="none" stroke="currentColor" on their own <svg>; that paint is kept.
        Assert.Matches("<symbol id=\"symbol-outcomes-expert\" viewBox=\"-36 -36 72 72\"><g fill=\"none\" stroke=\"currentColor\" stroke-width=\"6\"", html);
        Assert.Equal(18, Regex.Matches(html, "<symbol id=").Count);
        Assert.Equal(54, Regex.Matches(html, "<a class=\"domain-ref").Count);   // every symbol at three sizes
    }

    [Fact]
    public void A_record_without_a_symbol_falls_back_to_its_text_glyph()
    {
        var root = TestRepo.Copy();
        var body = Path.Combine(TestRepo.Rules(root), "data", "domains", "body.yaml");
        File.WriteAllText(body, File.ReadAllText(body).Replace("symbol: body.svg\n", "").Replace("glyph: \"▲\"", "glyph: \"♦\""));

        var html = Render(root);
        Assert.Contains("<span class=\"glyph\" aria-hidden=\"true\">♦</span><span class=\"word\">BODY</span>", html);
        Assert.DoesNotContain("symbol-body", html);
        Assert.Contains("<use href=\"#symbol-mind\"", html);
    }

    [Fact]
    public void The_Marshall_chapter_draws_cards_stat_blocks_values_and_rolls()
    {
        var html = Render(TestRepo.SampleRoot);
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
        Assert.Equal("3,3", Costs(Render(TestRepo.SampleRoot)));

        var root = TestRepo.Copy();
        var path = Path.Combine(TestRepo.Rules(root), "data", "powers", "uppercut.yaml");
        File.WriteAllText(path, File.ReadAllText(path).Replace("cost: 3", "cost: 4"));
        var html = Render(root);
        Assert.Equal("4,4", Costs(html));
        Assert.Matches("data-record=\"power.uppercut\">[\\s\\S]*?<dt>Cost</dt><dd>4</dd>", html);
    }
}

/// <summary>The automatic drop word written into the text, so markup mode shows it (Matt, 2026-12-26).</summary>
public class DropWordMarkupTests
{
    [Fact]
    public void Check_writes_each_chapter_opening_as_dropword_markup_and_the_page_draws_the_same()
    {
        var root = TestRepo.Copy();
        var before = HtmlRenderer.RenderPage(SourceRepo.Load(root));
        var result = Domain.Source.Checking.Checker.Check(SourceRepo.Load(root));
        Assert.Equal(["Imagine", "Welcome", "Placeholder"], result.MissingDropWords.Select(m => m.Word));

        Assert.Equal(3, Domain.Source.Checking.DropWordWriter.WriteIn(result.MissingDropWords));
        var text = string.Concat(Directory.EnumerateFiles(Path.Combine(root, "text"), "paragraphs.txt", SearchOption.AllDirectories).Select(File.ReadAllText));
        Assert.Contains("{dropword:Imagine}", text);
        Assert.Empty(Domain.Source.Checking.Checker.Check(SourceRepo.Load(root)).MissingDropWords);

        var after = HtmlRenderer.RenderPage(SourceRepo.Load(root));
        var drops = Regex.Matches(after, "<span class=\"dropword preset-dropword\">([^<]+)</span>").Select(m => m.Groups[1].Value);
        Assert.Equal(["Imagine", "Welcome", "Placeholder"], drops);
        Assert.Equal(Regex.Matches(before, "dropword").Count, Regex.Matches(after, "dropword").Count);
    }

    [Fact]
    public void Dropword_markup_parses_and_reads_as_its_word()
    {
        var inlines = Domain.Source.Prose.InlineParser.Parse("{dropword:Marshalls} fight from the front.");
        Assert.Equal(new Domain.Source.Prose.DropWord("Marshalls"), inlines[0]);
        Assert.Equal("Marshalls fight from the front.", Domain.Source.Prose.InlineParser.Plain(inlines));
    }
}
