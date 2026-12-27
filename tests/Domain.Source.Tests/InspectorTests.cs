using System.Net.Http;
using System.Text.Json;
using Domain.Source.Checking;
using Domain.Source.Prose;
using Domain.Source.Rendering;
using Domain.Source.Server;
using Domain.Source.Styling;

namespace Domain.Source.Tests;

/// <summary>Slice 5: formatting that passes down, the properties panel, and sections made by the drag box.</summary>
public class InspectorTests
{
    static string Chapter3(string root, string file) => Path.Combine(root, "text", "ch03-marshall", file);

    [Fact]
    public void Formatting_set_on_a_level_is_kept_in_its_file_and_drawn_on_its_element()
    {
        var root = TestRepo.Copy();
        Properties.Set(root, "chapter.marshall", "role", "table");
        Properties.Set(root, "passage.marshall.powers", "background", "#eef3e6");
        Properties.Set(root, "p.b06y", "padding", "2rem");
        var section = File.ReadAllText(Chapter3(root, "sections/powers.section"));
        Assert.Contains("name: Powers\nformat:\n  background: \"#eef3e6\"\nblocks:\n", section);
        Assert.StartsWith("# Section of chapter 3", section);   // the comment stays

        var repo = SourceRepo.Load(root);
        Assert.False(Checker.Check(repo).Diagnostics.HasErrors);
        var page = HtmlRenderer.RenderPage(repo);
        Assert.Contains("<section class=\"chapter\" id=\"chapter.marshall\" style=\"font-family: var(--role-table-font); font-weight: var(--role-table-weight); font-size: var(--role-table-size)\" data-columns=\"1\" data-title=\"The Marshall\">", page);
        Assert.Contains("<div class=\"passage\" id=\"passage.marshall.powers\" style=\"background: #eef3e6\" data-columns=\"1\">", page);
        Assert.Contains("style=\"padding: 2rem\" id=\"p.b06y\"", page);

        Properties.Set(root, "passage.marshall.powers", "background", null);
        Assert.DoesNotContain("format:", File.ReadAllText(Chapter3(root, "sections/powers.section")));
    }

    [Fact]
    public void A_property_shows_what_it_inherits_and_from_where()
    {
        var root = TestRepo.Copy();
        Properties.Set(root, "chapter.marshall", "role", "table");
        var repo = SourceRepo.Load(root);
        PropField F(string id, string key) => Properties.Describe(repo, id)!.Fields.Single(f => f.Key == key);

        Assert.Equal(("table", "theme"), (F("chapter.marshall", "role").Value, F("chapter.marshall", "role").From));
        var size = F("passage.marshall.powers", "size");
        Assert.Null(size.Value);
        Assert.Equal("0.98rem", size.Inherited);
        Assert.Equal("chapter 3: The Marshall (font role table)", size.From);
        // A sidebar's preset comes before the levels above it; box properties don't pass down.
        Assert.Equal((repo.Theme.Presets["sidebar"].Get("background"), "preset sidebar"), (F("p.b06y", "background").Inherited, F("p.b06y", "background").From));
        Assert.Null(F("passage.marshall.powers", "background").Inherited);
        // A paragraph shows its formatting but changes it through its preset and section.
        var callout = F("p.rq1w", "text_align");
        Assert.False(callout.Editable);
        Assert.Equal(("center", "preset callout"), (callout.Inherited, callout.From));
        Assert.Equal("callout", F("p.rq1w", "preset").Value);
        Assert.Null(Properties.Describe(repo, "p.nowhere"));
    }

    [Fact]
    public void Names_headlines_presets_and_bad_values()
    {
        var root = TestRepo.Copy();
        Properties.Set(root, "passage.marshall.powers", "headline", "Powers of the Marshall");
        Properties.Set(root, "p.gfg9", "preset", "sidebar");
        Properties.Set(root, "p.rq1w", "preset", null);
        Properties.Set(root, "p.e5u7", "preset", "callout");
        var repo = SourceRepo.Load(root);
        Assert.Equal("Powers of the Marshall", repo.Book.Chapters[2].Passages[1].Headline);
        Assert.Equal("sidebar", repo.Book.Chapters[2].Sidebars.Single(s => s.Id == "p.gfg9").Preset);
        var text = File.ReadAllText(Chapter3(root, "paragraphs.txt"));
        Assert.Contains("\nMost of the Marshall's power lands while other people are acting. ^p.rq1w", text);
        Assert.Matches(@"\n\[callout\] [^\n]*\^p\.e5u7", text);

        Assert.Throws<BlockEditException>(() => Properties.Set(root, "chapter.marshall", "columns", "9"));
        Assert.Throws<BlockEditException>(() => Properties.Set(root, "chapter.marshall", "role", "fancy"));
        Assert.Throws<BlockEditException>(() => Properties.Set(root, "chapter.marshall", "color", "red; display: none"));
        Assert.Throws<BlockEditException>(() => Properties.Set(root, "p.e5u7", "color", "red"));
        Assert.Throws<BlockEditException>(() => Properties.Set(root, "passage.marshall.powers", "name", ""));
    }

    [Fact]
    public void Check_reports_a_format_value_typed_by_hand()
    {
        var root = TestRepo.Copy();
        File.AppendAllText(Chapter3(root, "chapter.yaml"), "format:\n  columns: lots\n  sparkle: yes\n");
        var d = Checker.Check(SourceRepo.Load(root)).Diagnostics;
        Assert.Contains(d, x => x.Severity == Severity.Error && x.Message.Contains("Columns in print is a whole number"));
        Assert.Contains(d, x => x.Severity == Severity.Warning && x.Message.Contains("sparkle isn't a format property"));
    }

    [Fact]
    public void The_drag_box_makes_a_section_without_changing_the_reading_order()
    {
        var root = TestRepo.Copy();
        // From the middle of Powers to its end (the end note stays, as it's drawn at the chapter's end).
        var id = SectionMaker.Create(root, ["p.ehof", "p.pj1b"]);
        Assert.Equal("sec.marshall.4", id);
        var chapter = SourceRepo.Load(root).Book.Chapters[2];
        Assert.Equal(["Marshall", "Powers", "Section 4", "Foes"], chapter.Passages.Select(p => p.Name));
        Assert.Equal(["sec.marshall.powers", "p.lli5", "p.e6k4", "p.gfg9"], chapter.Passages[1].Blocks.Select(b => b.Id));
        Assert.Equal(["p.ehof", "p.pj1b"], chapter.Passages[2].Blocks.Select(b => b.Id));
        Assert.False(Checker.Check(SourceRepo.Load(root)).Diagnostics.HasErrors);

        // From the start of a section: the new one goes before it.
        SectionMaker.Create(root, ["sec.marshall.foes"]);
        chapter = SourceRepo.Load(root).Book.Chapters[2];
        Assert.Equal(["Marshall", "Powers", "Section 4", "Section 5", "Foes"], chapter.Passages.Select(p => p.Name));

        // From the end of one section into the start of the next.
        SectionMaker.Create(root, ["p.e1yg", "p.b06y", "sec.marshall.powers"]);
        chapter = SourceRepo.Load(root).Book.Chapters[2];
        Assert.Equal(["Marshall", "Section 6", "Powers", "Section 4", "Section 5", "Foes"], chapter.Passages.Select(p => p.Name));
        Assert.Equal(["p.e1yg", "p.b06y", "sec.marshall.powers"], chapter.Passages[1].Blocks.Select(b => b.Id));
    }

    [Fact]
    public void The_drag_box_turns_down_a_run_that_would_scramble_or_empty_a_section()
    {
        var root = TestRepo.Copy();
        Assert.Contains("read out of order", Assert.Throws<BlockEditException>(() => SectionMaker.Create(root, ["p.lli5"])).Message);
        Assert.Contains("already the whole", Assert.Throws<BlockEditException>(() => SectionMaker.Create(root, ["sec.marshall.foes", "p.nbzk", "p.cj2r"])).Message);
        Assert.Contains("follow one another", Assert.Throws<BlockEditException>(() => SectionMaker.Create(root, ["p.lli5", "p.ehof"])).Message);
        Assert.Contains("all of Powers", Assert.Throws<BlockEditException>(() =>
            SectionMaker.Create(root, ["p.b06y", "sec.marshall.powers", "p.lli5", "p.e6k4", "p.ehof", "p.pj1b", "sec.marshall.foes"])).Message);
        Assert.Contains("all of Marshall", Assert.Throws<BlockEditException>(() =>
            SectionMaker.Create(root, ["h.marshall", "p.e5u7", "p.rq1w", "p.om8v", "p.e1yg", "p.b06y", "sec.marshall.powers"])).Message);
        Assert.Equal(3, Directory.GetFiles(Chapter3(root, "sections")).Length);
    }

    [Fact]
    public void Inline_css_is_built_only_from_safe_values()
    {
        var theme = SourceRepo.Load(TestRepo.SampleRoot).Theme;
        // Columns are for print: the page's layout draws them, so they're no style on screen (Matt, 2026-12-27).
        Assert.Equal("font-size: 1.2rem; color: #222",
                     Formats.Css(theme, new Dictionary<string, string> { ["size"] = "1.2rem", ["color"] = "#222", ["columns"] = "2", ["padding"] = "1rem; x" }));
        Assert.Equal("border: 2px solid #bfa877", Formats.Css(theme, new Dictionary<string, string> { ["border_width"] = "2px", ["border_color"] = "#bfa877" }));
    }

    [Fact]
    public async Task The_server_shows_and_changes_properties_and_makes_sections()
    {
        var root = TestRepo.Copy();
        var server = new FormatServer(root, FormatServer.FreePort());
        var url = server.Start();
        try
        {
            using var http = new HttpClient { BaseAddress = new Uri(url) };
            http.DefaultRequestHeaders.Add("X-Domain-Editor", "1");
            using var props = JsonDocument.Parse(await http.GetStringAsync("/api/props?id=p.b06y"));
            Assert.Equal("sidebar", props.RootElement.GetProperty("kind").GetString());
            Assert.Contains(props.RootElement.GetProperty("fields").EnumerateArray(), f => f.GetProperty("key").GetString() == "background");
            Assert.Equal(System.Net.HttpStatusCode.NotFound, (await http.GetAsync("/api/props?id=nope")).StatusCode);

            var set = await http.PostAsync("/api/props", new StringContent(JsonSerializer.Serialize(new { id = "book.domain", key = "line_height", value = "1.7" })));
            Assert.True(set.IsSuccessStatusCode);
            Assert.Contains("format:\n  line_height: \"1.7\"", File.ReadAllText(Path.Combine(root, "text", "publication.yaml")));
            var bad = await http.PostAsync("/api/props", new StringContent(JsonSerializer.Serialize(new { id = "book.domain", key = "columns", value = "0" })));
            Assert.Equal(System.Net.HttpStatusCode.BadRequest, bad.StatusCode);

            var made = await http.PostAsync("/api/section/new", new StringContent(JsonSerializer.Serialize(new { ids = new[] { "p.nbzk", "p.cj2r" } })));
            using var res = JsonDocument.Parse(await made.Content.ReadAsStringAsync());
            Assert.Equal("sec.marshall.4", res.RootElement.GetProperty("ids")[0].GetString());
            using var outline = JsonDocument.Parse(await http.GetStringAsync("/api/project"));
            Assert.Equal("book.domain", outline.RootElement.GetProperty("id").GetString());
        }
        finally
        {
            server.Stop();
        }
    }
}
