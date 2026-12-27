using System.Diagnostics;
using System.Formats.Tar;

namespace Domain.Source.Releases;

/// <summary>
/// Reads the source as it was at a git revision (a tag like v0.7, a branch or a commit) into a temp
/// folder with git archive, so the working tree is never touched. The caller deletes the folder.
/// </summary>
public static class GitSnapshot
{
    /// <summary>
    /// How a folder's files differ from a revision, in a few words ("3 commits past v0.1, and
    /// unsaved changes"), or null when they're the same: a bake from a pinned version says so.
    /// </summary>
    public static string? DriftFrom(string root, string revision)
    {
        var ahead = Run(root, "rev-list", "--count", revision + "..HEAD");
        var dirty = Run(root, "status", "--porcelain", "--untracked-files=normal", "--", ".");
        var parts = new List<string>();
        if (int.TryParse(ahead?.Trim(), out var n) && n > 0) parts.Add($"{n} commit{(n == 1 ? "" : "s")} past {revision}");
        if (!string.IsNullOrWhiteSpace(dirty)) parts.Add("changes not committed yet");
        return parts.Count == 0 ? null : string.Join(", and ", parts);
    }

    /// <summary>Runs git in a folder and returns what it printed, or null if it failed.</summary>
    static string? Run(string root, params string[] args)
    {
        var psi = new ProcessStartInfo("git") { RedirectStandardOutput = true, RedirectStandardError = true };
        psi.ArgumentList.Add("-C"); psi.ArgumentList.Add(root);
        foreach (var a in args) psi.ArgumentList.Add(a);
        try
        {
            using var p = Process.Start(psi);
            if (p is null) return null;
            var output = p.StandardOutput.ReadToEnd();
            p.StandardError.ReadToEnd();
            p.WaitForExit();
            return p.ExitCode == 0 ? output : null;
        }
        catch (System.ComponentModel.Win32Exception) { return null; }
    }

    public static string Export(string root, string revision)
    {
        var dir = Path.Combine(Path.GetTempPath(), "domainsrc-rev-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(dir);
        var tar = Path.Combine(dir, ".snapshot.tar");

        var psi = new ProcessStartInfo("git") { RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var a in new[] { "-C", root, "archive", "--format=tar", "-o", tar, revision }) psi.ArgumentList.Add(a);
        Process p;
        try { p = Process.Start(psi) ?? throw new InvalidOperationException("Couldn't start git."); }
        catch (System.ComponentModel.Win32Exception)
        {
            Directory.Delete(dir, recursive: true);
            throw new InvalidOperationException("git isn't installed or isn't on the PATH.");
        }
        using (p)
        {
            var error = p.StandardError.ReadToEnd();
            p.WaitForExit();
            if (p.ExitCode != 0)
            {
                Directory.Delete(dir, recursive: true);
                throw new InvalidOperationException($"Couldn't read revision {revision}: {error.Trim()}");
            }
        }
        TarFile.ExtractToDirectory(tar, dir, overwriteFiles: true);
        File.Delete(tar);
        return dir;
    }
}
