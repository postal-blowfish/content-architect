using System.Net.Http;
using System.Text.Json;
using Domain.Source.Prose;
using Domain.Source.Rendering;
using Domain.Source.Server;

namespace Domain.Source.Tests;

/// <summary>Slice 3: the outline the project tree shows, the text panel's markup, and the server behind the window.</summary>
public class EditorTests
{
    [Fact]
    public void The_outline_lists_chapters_sections_and_sidebars_in_order()
    {
        var outline = ProjectOutline.Of(SourceRepo.Load(TestRepo.SampleRoot));
        Assert.Equal("text/publication.yaml", outline.File);
        var main = outline.Chapters.Where(c => c.Part == Parts.Main).ToList();
        Assert.Equal(["chapter.branching", "chapter.essence", "chapter.marshall"], main.Select(c => c.Id));
        var marshall = main[2];
        Assert.Equal(["Marshall", "Powers", "Foes"], marshall.Sections.Select(s => s.Name));
        Assert.Equal("text/ch03-marshall/sections/powers.section", marshall.Sections[1].File);
        Assert.Contains(marshall.Sidebars, s => s.Id == "p.gfg9" && s.Preset == "endnote" && s.Blocks == 1);
        Assert.Equal(13, main.Sum(c => c.Sections.Count));
        Assert.Equal(8, outline.Chapters.Sum(c => c.Sidebars.Count));
        Assert.All(outline.Chapters, c => Assert.Equal(0, c.Unplaced));
    }

    [Fact]
    public void The_text_panel_shows_a_sections_markup_with_its_sidebars_as_boxes()
    {
        var repo = SourceRepo.Load(TestRepo.SampleRoot);
        var powers = ProjectOutline.Markup(repo, "passage.marshall.powers")!;
        Assert.StartsWith("## Powers ^sec.marshall.powers\n\nUppercut costs", powers);
        Assert.EndsWith("::: endnote ^p.gfg9\nEvery number in this chapter is a placeholder from the sample data. ^p.c562\n:::", powers);
        Assert.Contains(":::: table ^p.pj1b\n::: cell ^p.euik", powers);
        Assert.Equal(powers[powers.IndexOf("::: endnote", StringComparison.Ordinal)..], ProjectOutline.Markup(repo, "p.gfg9"));
        Assert.Null(ProjectOutline.Markup(repo, "passage.nowhere"));
    }

    [Fact]
    public void An_edit_anywhere_moves_the_last_change()
    {
        var root = TestRepo.Copy();
        var before = ProjectOutline.LastChange(root);
        var file = Path.Combine(TestRepo.Rules(root), "data", "domains", "body.yaml");
        File.SetLastWriteTimeUtc(file, DateTime.UtcNow.AddMinutes(1));
        Assert.True(ProjectOutline.LastChange(root) > before);
    }

    [Fact]
    public async Task The_server_serves_the_editor_the_format_editor_and_the_project()
    {
        var root = TestRepo.Copy();
        var server = new FormatServer(root, FormatServer.FreePort());
        var url = server.Start();
        try
        {
            using var http = new HttpClient { BaseAddress = new Uri(url) };
            Assert.Contains("<title>Domain Source</title>", await http.GetStringAsync("/"));
            Assert.Contains("<title>Domain format editor</title>", await http.GetStringAsync("/format"));
            using var project = JsonDocument.Parse(await http.GetStringAsync("/api/project"));
            Assert.Equal(3, project.RootElement.GetProperty("chapters").EnumerateArray().Count(c => c.GetProperty("part").GetString() == "chapters"));
            Assert.StartsWith("# Marshall ^h.marshall", await http.GetStringAsync("/api/markup?id=passage.marshall.marshall"));
            Assert.True(long.Parse(await http.GetStringAsync("/api/changed")) > 0);
            Assert.Equal(System.Net.HttpStatusCode.NotFound, (await http.GetAsync("/api/markup?id=nope")).StatusCode);
        }
        finally
        {
            server.Stop();
        }
    }

    [Fact]
    public void The_text_panel_draws_each_block_on_its_own()
    {
        var repo = SourceRepo.Load(TestRepo.SampleRoot);
        var (defs, html) = HtmlRenderer.RenderFragments(repo, "passage.marshall.powers");
        Assert.Contains("<symbol", defs);
        Assert.StartsWith("<h3 class=\"header\"", html["sec.marshall.powers"]);
        Assert.Contains("id=\"p.lli5\"", html["p.lli5"]);
        // The theme's fonts, sizes and palette are set on :root, which matches nothing in the text
        // panel's shadow root; the panel sets them on itself, so presets draw as in the preview.
        Assert.Contains("(pageCss || '').replace(/:root\\b/g, ':host')", Domain.Source.Server.AppPage.Html);
        Assert.DoesNotContain("p.e6k4", html["p.lli5"]);
        Assert.Contains("p.c562", html.Keys);
        var (_, sidebar) = HtmlRenderer.RenderFragments(repo, "p.gfg9");
        Assert.Equal(["p.c562"], sidebar.Keys);
    }

    [Fact]
    public void The_at_picker_offers_symbols_first_then_records_aliases_and_headings()
    {
        var all = BlockEditor.Addresses(SourceRepo.Load(TestRepo.SampleRoot));
        Assert.Equal("symbol", all.First(a => a.Address == "domain.body").Kind);
        var firstPlain = all.FindIndex(a => a.Kind != "symbol");
        Assert.All(all.Take(firstPlain), a => Assert.Equal("symbol", a.Kind));
        Assert.Contains(all, a => a.Address == "body" && a.Kind == "alias");
        Assert.Contains(all, a => a.Address == "sec.marshall.powers");
        Assert.Contains(all, a => a.Address == "power.uppercut");
    }

    [Fact]
    public async Task The_server_edits_blocks_and_answers_with_their_ids()
    {
        var root = TestRepo.Copy();
        var server = new FormatServer(root, FormatServer.FreePort());
        var url = server.Start();
        string Paragraphs() => File.ReadAllText(Path.Combine(root, "text", "ch03-marshall", "paragraphs.txt"));
        try
        {
            using var http = new HttpClient { BaseAddress = new Uri(url) };
            http.DefaultRequestHeaders.Add("X-Domain-Editor", "1");
            async Task<JsonElement> Post(string path, object body)
            {
                var r = await http.PostAsync(path, new StringContent(JsonSerializer.Serialize(body)));
                return JsonDocument.Parse(await r.Content.ReadAsStringAsync()).RootElement;
            }
            using var blocks = JsonDocument.Parse(await http.GetStringAsync("/api/blocks?owner=passage.marshall.powers"));
            var first = blocks.RootElement.GetProperty("blocks")[1];
            Assert.Equal("p.lli5", first.GetProperty("id").GetString());
            Assert.DoesNotContain("^p.lli5", first.GetProperty("markup").GetString());
            Assert.True(blocks.RootElement.GetProperty("html").TryGetProperty("p.lli5", out _));

            var saved = await Post("/api/block/save", new { id = "p.lli5", markup = "Uppercut is cheap now." });
            Assert.True(saved.GetProperty("ok").GetBoolean());
            Assert.Contains("Uppercut is cheap now. ^p.lli5", Paragraphs());

            var added = await Post("/api/block/add", new { owner = "passage.marshall.powers", after = "p.lli5", markup = "A new line about @[domain.body]." });
            var newId = added.GetProperty("ids")[0].GetString()!;
            Assert.Contains($"A new line about @[domain.body]. ^{newId}", Paragraphs());

            var copy = await Post("/api/block/duplicate", new { id = newId });
            Assert.Equal(2, Paragraphs().Split("A new line about").Length - 1);
            await Post("/api/block/delete", new { id = copy.GetProperty("ids")[0].GetString() });
            Assert.Equal(1, Paragraphs().Split("A new line about").Length - 1);

            var bad = await http.PostAsync("/api/block/save", new StringContent(JsonSerializer.Serialize(new { id = "p.nowhere", markup = "x" })));
            Assert.Equal(System.Net.HttpStatusCode.BadRequest, bad.StatusCode);
            Assert.Contains("\"domain.body\"", await http.GetStringAsync("/api/addresses"));
        }
        finally
        {
            server.Stop();
        }
    }
}
