using System.Diagnostics;
using System.Net.Http.Json;
using System.Text.Json;
using Domain.Source.Projects;
using Domain.Source.Server;

namespace Domain.Source.Tests;

/// <summary>
/// Pull and push from inside the editor (Matt, 2026-12-27), against a stand-in for GitHub: a bare
/// repository on disk, with two copies of it.
/// </summary>
public class GitSyncTests
{
    static void Git(string dir, params string[] args)
    {
        var psi = new ProcessStartInfo("git") { WorkingDirectory = dir, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var a in args) psi.ArgumentList.Add(a);
        using var p = Process.Start(psi)!;
        p.WaitForExit();
        Assert.True(p.ExitCode == 0, $"git {string.Join(' ', args)}: {p.StandardError.ReadToEnd()}");
    }

    /// <summary>A "GitHub" (bare) and two copies cloned from it, each able to commit.</summary>
    static (string Hub, string Mine, string Theirs) Setup()
    {
        var top = Path.Combine(Path.GetTempPath(), "domainsrc-git-" + Guid.NewGuid().ToString("N")[..8]);
        var hub = Path.Combine(top, "hub.git");
        Directory.CreateDirectory(hub);
        Git(hub, "init", "--bare", "-b", "main");
        var seed = Path.Combine(top, "seed");
        Directory.CreateDirectory(seed);
        Git(seed, "init", "-b", "main");
        Configure(seed);
        File.WriteAllText(Path.Combine(seed, "notes.txt"), "one\ntwo\nthree\n");
        Git(seed, "add", "-A");
        Git(seed, "commit", "-m", "start");
        Git(seed, "remote", "add", "origin", hub);
        Git(seed, "push", "-u", "origin", "main");
        string Clone(string name)
        {
            var dir = Path.Combine(top, name);
            Git(top, "clone", hub, name);
            Configure(dir);
            return dir;
        }
        return (hub, Clone("mine"), Clone("theirs"));
    }

    static void Configure(string dir)
    {
        Git(dir, "config", "user.name", "Test");
        Git(dir, "config", "user.email", "test@example.invalid");
    }

    [Fact]
    public void A_copy_sees_what_to_pull_and_push_and_does_both()
    {
        var (_, mine, theirs) = Setup();
        File.AppendAllText(Path.Combine(theirs, "notes.txt"), "four\n");
        Git(theirs, "commit", "-am", "four");
        Git(theirs, "push");

        File.WriteAllText(Path.Combine(mine, "other.txt"), "mine\n");
        Assert.True(GitSync.Commit(mine, "add other").Ok);
        File.WriteAllText(Path.Combine(mine, "loose.txt"), "not committed\n");

        var state = GitSync.State("book", "The book", mine, fetch: true);
        Assert.Equal(("main", "origin/main", 1, 1, 1, (string?)null), (state.Branch, state.Upstream, state.Ahead, state.Behind, state.Changed, state.Problem));

        // A push with GitHub ahead is turned down with what to do.
        var early = GitSync.Push(mine);
        Assert.False(early.Ok);
        Assert.Contains("Pull first", early.Message);

        var pull = GitSync.Pull(mine);
        Assert.True(pull.Ok, pull.Output);
        Assert.EndsWith("four\n", File.ReadAllText(Path.Combine(mine, "notes.txt")));
        Assert.True(File.Exists(Path.Combine(mine, "loose.txt")));   // uncommitted work kept
        Assert.True(GitSync.Push(mine).Ok);
        Assert.Equal((0, 0), (GitSync.State("", "", mine, true).Ahead, GitSync.State("", "", mine, true).Behind));
        Assert.False(GitSync.Commit(mine, "  ").Ok);
    }

    [Fact]
    public void Commit_everything_commits_each_repository_with_its_own_message_and_says_what_it_skipped()
    {
        var (_, mine, theirs) = Setup();
        var (_, third, _) = Setup();
        File.WriteAllText(Path.Combine(mine, "a.txt"), "a\n");
        File.WriteAllText(Path.Combine(theirs, "b.txt"), "b\n");   // changed, but no message typed
        var r = GitSync.CommitAll([("The book", mine, "book work"), ("The rules", theirs, "  "), ("The editor", third, "nothing here")]);
        Assert.True(r.Ok, r.Message);
        Assert.Equal("The book: committed. The rules: no message, so not committed. The editor: nothing to commit.", r.Message);
        Assert.Equal(0, GitSync.State("", "", mine, false).Changed);
        Assert.Equal(1, GitSync.State("", "", mine, false).Ahead);
        Assert.Equal(1, GitSync.State("", "", theirs, false).Changed);   // left as it was
        // With nothing that could commit, it isn't Ok.
        Assert.False(GitSync.CommitAll([("The rules", theirs, null)]).Ok);
    }

    [Fact]
    public void The_pull_and_push_window_keeps_each_typed_message_and_has_commit_everything()
    {
        var html = Domain.Source.Server.AppPage.Html;
        Assert.Contains("value: typed[r.role] || ''", html);
        Assert.Contains("msg.addEventListener('input', function () { typed[r.role] = msg.value; });", html);
        Assert.Contains("if (action === 'commit') delete typed[role];", html);
        Assert.Contains("textContent: 'Commit everything'", html);
        Assert.Contains("post('/api/git/commit-all', messages)", html);
    }

    [Fact]
    public async Task A_pull_says_whether_it_brought_anything_in_and_the_window_can_be_asked_to_rebuild()
    {
        // The sample book as a copy of a "GitHub" repository, and another copy that pushes to it.
        var book = TestRepo.Copy();
        var top = Path.GetDirectoryName(book)!;
        var hub = Path.Combine(top, "hub.git");
        Directory.CreateDirectory(hub);
        Git(hub, "init", "--bare", "-b", "main");
        Git(book, "init", "-b", "main");
        Configure(book);
        Git(book, "add", "-A");
        Git(book, "commit", "-m", "start");
        Git(book, "remote", "add", "origin", hub);
        Git(book, "push", "-u", "origin", "main");
        Git(top, "clone", hub, "theirs");
        var theirs = Path.Combine(top, "theirs");
        Configure(theirs);
        File.WriteAllText(Path.Combine(theirs, "new.txt"), "new\n");
        Git(theirs, "add", "-A");
        Git(theirs, "commit", "-m", "new");
        Git(theirs, "push");

        var server = new FormatServer(book, FormatServer.FreePort());
        var url = server.Start();
        try
        {
            using var http = new HttpClient { BaseAddress = new Uri(url) };
            http.DefaultRequestHeaders.Add("X-Domain-Editor", "1");
            async Task<JsonElement> Pull() => JsonDocument.Parse(await (await http.PostAsJsonAsync("/api/git", new { role = "book", action = "pull" })).Content.ReadAsStringAsync()).RootElement;
            var first = await Pull();
            Assert.True(first.GetProperty("ok").GetBoolean());
            Assert.True(first.GetProperty("updated").GetBoolean());
            Assert.False((await Pull()).GetProperty("updated").GetBoolean());

            // In a browser there's no window to rebuild; the editor window sets Restart.
            using (var app = JsonDocument.Parse(await http.GetStringAsync("/api/app")))
                Assert.False(app.RootElement.GetProperty("canRestart").GetBoolean());
            Assert.Equal(System.Net.HttpStatusCode.BadRequest, (await http.PostAsJsonAsync("/api/editor/restart", new { })).StatusCode);
            var asked = 0;
            server.Restart = () => { asked++; return null; };
            using (var app = JsonDocument.Parse(await http.GetStringAsync("/api/app")))
                Assert.True(app.RootElement.GetProperty("canRestart").GetBoolean());
            Assert.True((await http.PostAsJsonAsync("/api/editor/restart", new { })).IsSuccessStatusCode);
            Assert.Equal(1, asked);
            server.Restart = () => "no repository";
            var refused = await http.PostAsJsonAsync("/api/editor/restart", new { });
            Assert.Equal(System.Net.HttpStatusCode.BadRequest, refused.StatusCode);
            Assert.Contains("no repository", await refused.Content.ReadAsStringAsync());
        }
        finally
        {
            server.Stop();
        }
    }

    [Fact]
    public void The_pull_and_push_window_offers_rebuild_and_restart_after_an_editor_pull_and_redraws_after_a_book_pull()
    {
        var html = AppPage.Html;
        Assert.Contains("if (r.updated && role === 'editor') editorPulled = true;", html);
        Assert.Contains("else if (r.updated) reloadData();", html);
        Assert.Contains("ok: 'Rebuild and restart', cancel: 'Later'", html);
        Assert.Contains("return editor.flush().then(function () { return post('/api/editor/restart', {}); })", html);
        var script = File.ReadAllText(Path.Combine(TestRepo.EditorRoot, "tools", "install-editor-shortcut.ps1"));
        Assert.Contains("[switch]$Restart, [int]$WaitFor = 0, [string]$Open", script);
    }

    [Fact]
    public void A_pull_that_clashes_changes_nothing_and_names_the_file()
    {
        var (_, mine, theirs) = Setup();
        File.WriteAllText(Path.Combine(theirs, "notes.txt"), "one\nTWO\nthree\n");
        Git(theirs, "commit", "-am", "theirs");
        Git(theirs, "push");
        File.WriteAllText(Path.Combine(mine, "notes.txt"), "one\n2\nthree\n");
        Git(mine, "commit", "-am", "mine");

        var pull = GitSync.Pull(mine);
        Assert.False(pull.Ok);
        Assert.Contains("notes.txt", pull.Message);
        Assert.Equal("one\n2\nthree\n", File.ReadAllText(Path.Combine(mine, "notes.txt")));
        Assert.Null(GitSync.State("", "", mine, false).Problem);   // no rebase left half done
    }

    [Fact]
    public void The_projects_repositories_are_the_book_its_rules_and_the_editor()
    {
        var (_, mine, _) = Setup();
        var repos = GitSync.Repos(mine, TestRepo.EditorRoot);
        Assert.Equal(["book", "editor"], repos.Select(r => r.Role));   // no ruleset folder beside this one
        Assert.Equal(TestRepo.EditorRoot, GitSync.EditorFolder(AppContext.BaseDirectory));
    }
}
