using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;

namespace Domain.Source.Projects;

/// <summary>One of the project's repositories, as the pull and push window shows it.</summary>
/// <param name="Role">book, ruleset or editor.</param>
/// <param name="Changed">Files changed and not yet committed.</param>
/// <param name="Ahead">Commits here that GitHub doesn't have yet.</param>
/// <param name="Behind">Commits on GitHub this copy doesn't have yet (as of the last look).</param>
public sealed record RepoState(string Role, string Label, string Folder, string Branch, string? Upstream, int Changed, int Ahead, int Behind, string? Problem);

/// <summary>What a pull, commit or push did, in a line, with git's own words for when it went wrong.</summary>
public sealed record GitResult(bool Ok, string Message, string Output);

/// <summary>
/// Pulling and pushing the project's repositories from inside the editor (Matt, 2026-12-27: "a
/// simple way for the editor itself to push and pull"): the book, the ruleset beside it, and the
/// editor's own. It runs the git that's installed, with the sign-in it already has, and never asks
/// in a terminal. A pull rebases this copy's commits onto GitHub's and keeps uncommitted changes;
/// when the same lines changed in both places it stops, puts everything back as it was, and says
/// which files. A push sends this copy's commits; changes not yet committed are committed first
/// only when asked, with a message.
/// </summary>
public static partial class GitSync
{
    /// <summary>How long one git command may take (a fetch over a slow connection) before it's stopped.</summary>
    public static TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(120);

    /// <summary>The repositories a project works with: the book's, the ruleset's when it's its own, and the editor's.</summary>
    public static List<(string Role, string Label, string Folder)> Repos(string root, string? editorFolder)
    {
        var list = new List<(string, string, string)>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void Add(string role, string label, string? folder)
        {
            if (folder is null || !Directory.Exists(folder)) return;
            if (TopLevel(folder) is not { } top || !seen.Add(top)) return;
            list.Add((role, label, top));
        }
        Add("book", "The book", root);
        Add("ruleset", "The rules", Paths.Ruleset(root));
        Add("editor", "The editor", editorFolder);
        return list;
    }

    /// <summary>The editor's own repository: the folder above the running program that holds DomainSource.sln.</summary>
    public static string? EditorFolder(string from)
    {
        for (var dir = new DirectoryInfo(from); dir is not null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "DomainSource.sln"))) return dir.FullName;
        return null;
    }

    static string? TopLevel(string folder)
    {
        var r = Git(folder, "rev-parse", "--show-toplevel");
        return r.Code == 0 && r.Out.Trim().Length > 0 ? Path.GetFullPath(r.Out.Trim()) : null;
    }

    [GeneratedRegex(@"^# branch\.ab \+(\d+) -(\d+)$", RegexOptions.Multiline)]
    private static partial Regex AheadBehind();

    /// <summary>Where a repository stands. With <paramref name="fetch"/>, it asks GitHub first, so what's waiting there is counted.</summary>
    public static RepoState State(string role, string label, string folder, bool fetch)
    {
        string? problem = null;
        if (fetch)
        {
            var f = Git(folder, "fetch", "--quiet");
            if (f.Code != 0) problem = "Couldn't reach GitHub: " + FirstLine(f.Err);
        }
        var s = Git(folder, "status", "--porcelain=v2", "--branch");
        if (s.Code != 0) return new(role, label, folder, "", null, 0, 0, 0, FirstLine(s.Err));
        string Field(string name) => s.Out.Split('\n').FirstOrDefault(l => l.StartsWith($"# branch.{name} "))?[($"# branch.{name} ").Length..].Trim() ?? "";
        var branch = Field("head");
        var upstream = Field("upstream") is { Length: > 0 } u ? u : null;
        int ahead = 0, behind = 0;
        if (AheadBehind().Match(s.Out) is { Success: true } m) { ahead = int.Parse(m.Groups[1].Value); behind = int.Parse(m.Groups[2].Value); }
        else if (upstream is null) ahead = Count(folder);
        var changed = s.Out.Split('\n').Count(l => l.Length > 1 && l[0] is '1' or '2' or 'u' or '?');
        if (Rebasing(folder)) problem = "A pull stopped partway (a rebase is in progress); finish or abort it in git first.";
        return new(role, label, folder, branch, upstream, changed, ahead, behind, problem);
    }

    /// <summary>The commit the repository is on, so a pull can tell whether it brought anything in.</summary>
    public static string? Head(string folder) => Git(folder, "rev-parse", "HEAD") is { Code: 0 } r ? r.Out.Trim() : null;

    /// <summary>Commits on a branch with nowhere to push yet: all of them, as far as the editor can tell.</summary>
    static int Count(string folder) => int.TryParse(Git(folder, "rev-list", "--count", "HEAD").Out.Trim(), out var n) ? n : 0;

    static bool Rebasing(string folder)
    {
        var gitDir = Git(folder, "rev-parse", "--git-dir").Out.Trim();
        if (gitDir.Length == 0) return false;
        var full = Path.IsPathRooted(gitDir) ? gitDir : Path.Combine(folder, gitDir);
        return Directory.Exists(Path.Combine(full, "rebase-merge")) || Directory.Exists(Path.Combine(full, "rebase-apply"));
    }

    /// <summary>
    /// Brings GitHub's commits in, with this copy's own commits put on top of them and its uncommitted
    /// changes kept. When the same lines changed here and there, nothing is changed and it says so.
    /// </summary>
    public static GitResult Pull(string folder)
    {
        if (Rebasing(folder)) return new(false, "A pull stopped partway earlier; finish or abort it in git first.", "");
        var r = Git(folder, "pull", "--rebase", "--autostash");
        if (r.Code == 0)
            return new(true, r.Out.Contains("Already up to date") || r.Out.Contains("is up to date") ? "Already up to date" : "Pulled", r.Out + r.Err);
        var conflicts = Git(folder, "diff", "--name-only", "--diff-filter=U").Out.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        if (Rebasing(folder)) Git(folder, "rebase", "--abort");
        var why = conflicts.Length > 0
            ? $"The same lines changed here and on GitHub in {string.Join(", ", conflicts)}, so nothing was pulled and your files are as they were. That needs sorting out in git."
            : "The pull didn't go through: " + FirstLine(r.Err.Length > 0 ? r.Err : r.Out);
        return new(false, why, r.Out + r.Err);
    }

    /// <summary>Commits every change in the repository with a message.</summary>
    public static GitResult Commit(string folder, string message)
    {
        if (string.IsNullOrWhiteSpace(message)) return new(false, "Give the commit a message: a line on what changed.", "");
        var add = Git(folder, "add", "-A");
        if (add.Code != 0) return new(false, "Couldn't gather the changes: " + FirstLine(add.Err), add.Err);
        var c = Git(folder, "commit", "-m", message.Trim());
        if (c.Code != 0)
            return new(false, c.Out.Contains("nothing to commit") ? "Nothing to commit" : "The commit didn't go through: " + FirstLine(c.Err.Length > 0 ? c.Err : c.Out), c.Out + c.Err);
        return new(true, "Committed", c.Out);
    }

    /// <summary>
    /// Commits each repository with its own message (Matt, 2026-12-28: one button for all of them).
    /// A repository with nothing changed, or with no message typed, is left as it is, and the line
    /// says so. Ok when every repository given a message committed, and at least one did.
    /// </summary>
    public static GitResult CommitAll(IEnumerable<(string Label, string Folder, string? Message)> repos)
    {
        var lines = new List<string>();
        var output = new StringBuilder();
        int committed = 0, failed = 0;
        foreach (var (label, folder, message) in repos)
        {
            var state = State("", label, folder, fetch: false);
            if (state.Changed == 0) { lines.Add($"{label}: nothing to commit"); continue; }
            if (string.IsNullOrWhiteSpace(message)) { lines.Add($"{label}: no message, so not committed"); continue; }
            var r = Commit(folder, message);
            output.Append(r.Output);
            if (r.Ok) committed++; else failed++;
            lines.Add($"{label}: {(r.Ok ? "committed" : r.Message)}");
        }
        if (lines.Count == 0) return new(false, "There's nothing to commit.", "");
        return new(committed > 0 && failed == 0, string.Join(". ", lines) + ".", output.ToString());
    }

    /// <summary>Sends this copy's commits to GitHub (setting where its branch goes, the first time).</summary>
    public static GitResult Push(string folder)
    {
        var state = State("", "", folder, fetch: false);
        // A branch that has never been pushed goes to the repository's remote (origin, when there are several).
        var remotes = Git(folder, "remote").Out.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (state.Upstream is null && remotes.Length == 0) return new(false, "This repository has no GitHub address to push to.", "");
        var remote = remotes.Contains("origin") ? "origin" : remotes.FirstOrDefault() ?? "origin";
        var r = state.Upstream is null
            ? Git(folder, "push", "-u", remote, state.Branch)
            : Git(folder, "push");
        if (r.Code == 0) return new(true, "Pushed", r.Out + r.Err);
        var err = r.Err.Length > 0 ? r.Err : r.Out;
        var why = err.Contains("fetch first") || err.Contains("non-fast-forward") || err.Contains("[rejected]")
            ? "GitHub has commits this copy doesn't have yet. Pull first, then push."
            : "The push didn't go through: " + FirstLine(err);
        return new(false, why, r.Out + r.Err);
    }

    static string FirstLine(string text) =>
        text.Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.Length > 0 && !l.StartsWith("hint:")) ?? "no reason given";

    sealed record Run(int Code, string Out, string Err);

    /// <summary>Runs git in a folder, never stopping to ask anything in a terminal.</summary>
    static Run Git(string folder, params string[] args)
    {
        var psi = new ProcessStartInfo("git")
        {
            WorkingDirectory = folder,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        foreach (var a in args) psi.ArgumentList.Add(a);
        psi.Environment["GIT_TERMINAL_PROMPT"] = "0";
        psi.Environment["GIT_EDITOR"] = "true";
        psi.Environment["LC_ALL"] = "C";
        try
        {
            using var p = Process.Start(psi)!;
            var stdout = p.StandardOutput.ReadToEndAsync();
            var stderr = p.StandardError.ReadToEndAsync();
            if (!p.WaitForExit(Timeout))
            {
                try { p.Kill(entireProcessTree: true); } catch (InvalidOperationException) { }
                return new(-1, "", "git took too long and was stopped.");
            }
            return new(p.ExitCode, stdout.Result, stderr.Result);
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return new(-1, "", "git isn't installed, or isn't on the PATH.");
        }
    }
}
