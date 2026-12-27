using System.Diagnostics;
using Domain.Source.Projects;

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
