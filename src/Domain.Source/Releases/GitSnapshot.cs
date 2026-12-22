using System.Diagnostics;
using System.Formats.Tar;

namespace Domain.Source.Releases;

/// <summary>
/// Reads the source as it was at a git revision (a tag like v0.7, a branch or a commit) into a temp
/// folder with git archive, so the working tree is never touched. The caller deletes the folder.
/// </summary>
public static class GitSnapshot
{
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
