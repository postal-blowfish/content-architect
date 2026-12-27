using System.Net.Http;
using System.Text.Json;
using Domain.Source.Checking;
using Domain.Source.Projects;
using Domain.Source.Server;

namespace Domain.Source.Tests;

/// <summary>The menus: a new blank project, arranging chapters and sections, and importing from another project.</summary>
public class ProjectMenuTests
{
    static string Temp() => Path.Combine(Path.GetTempPath(), "domainsrc-new-" + Guid.NewGuid().ToString("N")[..8]);

    [Fact]
    public void A_new_project_is_blank_checks_clean_and_keeps_the_look()
    {
        var folder = Temp();
        var root = ProjectMaker.Create(folder, "The Lost Mines", TestRepo.SampleRoot);
        var repo = SourceRepo.Load(root);
        Assert.Equal("The Lost Mines", repo.Book.Title);
        Assert.Equal("book.the-lost-mines", repo.Book.Id);
        Assert.Equal(["First Chapter"], repo.Book.Chapters.Select(c => c.Title));
        Assert.Equal(["Opener", "Opening"], repo.Book.Chapters[0].Passages.Select(p => p.Name));
        Assert.Empty(repo.Data.Records);
        Assert.Equal(["term"], repo.Data.Schemas.Keys);
        Assert.Equal(File.ReadAllText(Path.Combine(TestRepo.SampleRoot, "theme.yaml")), File.ReadAllText(Path.Combine(root, "theme.yaml")));
        // Every font file the theme names comes along, whichever fonts Matt has picked.
        var files = repo.Theme.Fonts.Values.SelectMany(f => new[] { "regular", "italic", "bold", "bold_italic" }.Select(f.Get)).OfType<string>().ToList();
        Assert.NotEmpty(files);
        Assert.All(files, f => Assert.True(File.Exists(Path.Combine(root, "fonts", f)), f));
        var d = Checker.Check(repo).Diagnostics;
        Assert.False(d.HasErrors, string.Join("\n", d));
        Assert.Equal(0, d.Count(x => x.Severity == Severity.Warning));
        Assert.Contains("already has files", Assert.Throws<ProjectException>(() => ProjectMaker.Create(folder, "Again", TestRepo.SampleRoot)).Message);
    }

    [Fact]
    public void Chapters_and_sections_are_added_moved_joined_and_deleted()
    {
        var root = TestRepo.Copy();
        var ranger = Organizer.NewChapter(root, "The Ranger", "chapter.marshall");
        var repo = SourceRepo.Load(root);
        Assert.Equal("chapter.the-ranger", ranger);
        Assert.Equal("ch04-the-ranger", repo.Book.Chapters[3].Folder);
        Assert.Equal(4, repo.Book.Chapters[3].Number);

        var tracking = Organizer.NewSection(root, ranger, "Tracking", null);
        Organizer.MoveSection(root, tracking, -1);
        repo = SourceRepo.Load(root);
        // A new chapter starts with its opener (Matt, 2026-12-27), then its first section.
        Assert.Equal(["Opener", "Tracking", "Opening"], repo.Book.Chapters[3].Passages.Select(p => p.Name));
        Assert.Contains("## Tracking ^sec.the-ranger.tracking", File.ReadAllText(Path.Combine(root, "text", "ch04-the-ranger", "paragraphs.txt")));

        Organizer.MoveChapter(root, ranger, -1);
        Assert.Equal("chapter.the-ranger", SourceRepo.Load(root).Book.Chapters[2].Id);
        Assert.Throws<ProjectException>(() => Organizer.MoveChapter(root, "chapter.branching", -1));

        // To chapter 3 (now last), text and all, keeping its ID; then into the section before it.
        Organizer.MoveSectionToChapter(root, tracking, "chapter.marshall");
        repo = SourceRepo.Load(root);
        var marshall = repo.Book.Chapters.Single(c => c.Id == "chapter.marshall");
        Assert.Equal(tracking, marshall.Passages[^1].Id);
        Assert.Contains("## Tracking ^sec.the-ranger.tracking", File.ReadAllText(Path.Combine(root, "text", "ch03-marshall", "paragraphs.txt")));
        Assert.DoesNotContain("Tracking", File.ReadAllText(Path.Combine(root, "text", "ch04-the-ranger", "paragraphs.txt")));
        Organizer.MergeIntoPrevious(root, tracking);
        repo = SourceRepo.Load(root);
        Assert.Equal("sec.the-ranger.tracking", repo.Book.Chapters.Single(c => c.Id == "chapter.marshall").Passages[^1].Blocks[^1].Id);
        Assert.Throws<ProjectException>(() => Organizer.MoveSectionToChapter(root, "passage.marshall.marshall", ranger));   // it places a sidebar

        var sidebar = Organizer.NewSidebar(root, "passage.marshall.foes", "", "endnote");
        repo = SourceRepo.Load(root);
        Assert.Contains(repo.Book.Chapters.Single(c => c.Id == "chapter.marshall").Sidebars, s => s.Id == sidebar && s.Preset == "endnote" && s.BlockIds.Count == 1);

        Assert.Throws<ProjectException>(() => Organizer.DeleteEmptyChapter(root, "chapter.marshall"));
        Organizer.DeleteEmptyChapter(root, ranger);
        repo = SourceRepo.Load(root);
        Assert.Equal(3, repo.Book.Chapters.Count);
        Assert.False(Directory.Exists(Path.Combine(root, "text", "ch04-the-ranger")));
        var d = Checker.Check(repo).Diagnostics;
        Assert.False(d.HasErrors, string.Join("\n", d));
        Assert.DoesNotContain(d, TestRepo.IsNew);
    }

    [Fact]
    public void Import_brings_rules_with_their_symbols_and_says_what_else_they_need()
    {
        var root = ProjectMaker.Create(Temp(), "Spare", TestRepo.SampleRoot);
        var items = Importer.Scan(TestRepo.SampleRoot, root);
        Assert.Contains(items, i => i is { Kind: "type", Name: "attribute", Count: 6, Exists: false });
        Assert.Contains(items, i => i is { Kind: "preset", Name: "sidebar", Exists: true });
        Assert.Contains(items, i => i is { Kind: "symbol", Name: "outcomes/messy.svg" });

        var lines = Importer.Import(TestRepo.SampleRoot, root, new ImportChoice(["sidebar"], ["outcomes/messy.svg"], ["domain", "attribute"], true, false));
        Assert.Contains("Kept this project's preset sidebar.", lines);
        Assert.Contains("Some of them refer to Dispositions, Pools, which this project doesn't have yet; import those too.", lines);
        var repo = SourceRepo.Load(root);
        Assert.Equal(3, repo.Data.OfType("domain").Count());
        Assert.True(File.Exists(Path.Combine(TestRepo.Rules(root), "symbols", "body.svg")));
        Assert.True(File.Exists(Path.Combine(TestRepo.Rules(root), "symbols", "attributes", "logic.svg")));
        Assert.True(repo.Data.Records.ContainsKey("outcome.messy"));
        Assert.Equal("domain.body", repo.Data.Aliases["body"]);

        Importer.Import(TestRepo.SampleRoot, root, new ImportChoice(null, null, ["disposition", "pool"], false, false));
        var after = Checker.Check(SourceRepo.Load(root)).Diagnostics;
        Assert.False(after.HasErrors, string.Join("\n", after.Where(x => x.Severity == Severity.Error)));
        Assert.Throws<ProjectException>(() => Importer.Scan(root, root));
    }

    [Fact]
    public async Task The_server_arranges_checks_builds_and_serves_the_guide()
    {
        var root = TestRepo.Copy();
        var server = new FormatServer(root, FormatServer.FreePort());
        var url = server.Start();
        try
        {
            using var http = new HttpClient { BaseAddress = new Uri(url) };
            http.DefaultRequestHeaders.Add("X-Domain-Editor", "1");
            async Task<JsonElement> Post(string path, object body)
            {
                var r = await http.PostAsync(path, new StringContent(JsonSerializer.Serialize(body)));
                return JsonDocument.Parse(await r.Content.ReadAsStringAsync()).RootElement;
            }
            var made = await Post("/api/arrange", new { action = "new-section", chapter = "chapter.marshall", name = "Special Abilities", after = "passage.marshall.powers" });
            Assert.Equal("passage.marshall.special-abilities", made.GetProperty("ids")[0].GetString());
            Assert.Equal(["Marshall", "Powers", "Special Abilities", "Foes"], SourceRepo.Load(root).Book.Chapters[2].Passages.Select(p => p.Name));
            var bad = await http.PostAsync("/api/arrange", new StringContent(JsonSerializer.Serialize(new { action = "move-section", id = "passage.marshall.marshall", delta = "-1" })));
            Assert.Equal(System.Net.HttpStatusCode.BadRequest, bad.StatusCode);

            var check = await Post("/api/check", new { fix = "" });
            Assert.Equal(0, check.GetProperty("errors").GetInt32());
            var build = await Post("/api/build", new { });
            Assert.True(build.GetProperty("ok").GetBoolean());
            Assert.True(File.Exists(Path.Combine(root, "out", "domain-source.json")));
            Assert.Contains("<h1>Using Domain Source</h1>", await http.GetStringAsync("/guide"));
            using var app = JsonDocument.Parse(await http.GetStringAsync("/api/app"));
            Assert.Equal(Path.GetFullPath(root), app.RootElement.GetProperty("root").GetString());
        }
        finally
        {
            server.Stop();
        }
    }
}
