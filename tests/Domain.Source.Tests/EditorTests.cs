using System.Net.Http;
using System.Text.Json;
using Domain.Source.Prose;
using Domain.Source.Server;

namespace Domain.Source.Tests;

/// <summary>Slice 3: the outline the project tree shows, the text panel's markup, and the server behind the window.</summary>
public class EditorTests
{
    [Fact]
    public void The_outline_lists_chapters_sections_and_sidebars_in_order()
    {
        var outline = ProjectOutline.Of(SourceRepo.Load(TestRepo.RealRoot));
        Assert.Equal("text/publication.yaml", outline.File);
        Assert.Equal(["chapter.branching", "chapter.essence", "chapter.marshall"], outline.Chapters.Select(c => c.Id));
        var marshall = outline.Chapters[2];
        Assert.Equal(["Marshall", "Powers", "Foes"], marshall.Sections.Select(s => s.Name));
        Assert.Equal("text/ch03-marshall/sections/powers.section", marshall.Sections[1].File);
        Assert.Contains(marshall.Sidebars, s => s.Id == "p.gfg9" && s.Preset == "endnote" && s.Blocks == 1);
        Assert.Equal(13, outline.Chapters.Sum(c => c.Sections.Count));
        Assert.Equal(8, outline.Chapters.Sum(c => c.Sidebars.Count));
        Assert.All(outline.Chapters, c => Assert.Equal(0, c.Unplaced));
    }

    [Fact]
    public void The_text_panel_shows_a_sections_markup_with_its_sidebars_as_boxes()
    {
        var repo = SourceRepo.Load(TestRepo.RealRoot);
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
        var file = Path.Combine(root, "data", "domains", "body.yaml");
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
            Assert.Equal(3, project.RootElement.GetProperty("chapters").GetArrayLength());
            Assert.StartsWith("# Marshall ^h.marshall", await http.GetStringAsync("/api/markup?id=passage.marshall.marshall"));
            Assert.True(long.Parse(await http.GetStringAsync("/api/changed")) > 0);
            Assert.Equal(System.Net.HttpStatusCode.NotFound, (await http.GetAsync("/api/markup?id=nope")).StatusCode);
        }
        finally
        {
            server.Stop();
        }
    }
}
