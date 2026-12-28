using System.Net.Http;
using System.Text.Json;
using Domain.Source.Prose;
using Domain.Source.Server;

namespace Domain.Source.Tests;

/// <summary>Slice 6: the preset panel beside the properties, saving one preset property at a time.</summary>
public class PresetPanelTests
{
    [Fact]
    public void The_preset_tab_follows_a_newly_picked_item_but_not_the_same_item_drawn_again()
    {
        // Matt, 2026-12-27: with a sidebar picked, editing the endnote preset in the Preset tab flipped
        // the tab back to the sidebar's preset, since saving redraws the picked item's properties.
        Assert.Contains("presets.follow(d.preset, d.id)", AppPage.Html);
        Assert.Contains("if (key === followed) return;", AppPage.Html);
    }

    [Fact]
    public void An_item_names_the_preset_it_draws_with()
    {
        var repo = SourceRepo.Load(TestRepo.SampleRoot);
        Assert.Equal("sidebar", Properties.Describe(repo, "p.b06y")!.Preset);
        Assert.Equal("callout", Properties.Describe(repo, "p.rq1w")!.Preset);
        Assert.Equal("table", Properties.Describe(repo, "p.pj1b")!.Preset);
        Assert.Null(Properties.Describe(repo, "p.e5u7")!.Preset);
        Assert.Null(Properties.Describe(repo, "chapter.marshall")!.Preset);
    }

    [Fact]
    public async Task Saving_one_property_keeps_the_format_tabs_other_unsaved_edits()
    {
        var root = TestRepo.Copy();
        var server = new FormatServer(root, FormatServer.FreePort());
        var url = server.Start();
        try
        {
            using var http = new HttpClient { BaseAddress = new Uri(url) };
            http.DefaultRequestHeaders.Add("X-Domain-Editor", "1");
            Task<HttpResponseMessage> Post(string path, object body) => http.PostAsync(path, new StringContent(JsonSerializer.Serialize(body)));
            await Post("/api/draft", new { presets = new Dictionary<string, object> { ["callout"] = new { color = "#123456" }, ["sidebar"] = new { padding = "2rem" } } });
            var saved = await Post("/api/save", new { presets = new Dictionary<string, object> { ["sidebar"] = new { padding = "1.7rem 1rem 0.8rem" } } });
            Assert.True(saved.IsSuccessStatusCode);
            Assert.Contains("    padding: 1.7rem 1rem 0.8rem\n", File.ReadAllText(Path.Combine(root, "theme.yaml")));
            using var theme = JsonDocument.Parse(await http.GetStringAsync("/api/theme"));
            var drafts = theme.RootElement.GetProperty("drafts").GetProperty("presets");
            Assert.Equal("#123456", drafts.GetProperty("callout").GetProperty("color").GetString());
            Assert.False(drafts.TryGetProperty("sidebar", out _));
        }
        finally
        {
            server.Stop();
        }
    }
}
