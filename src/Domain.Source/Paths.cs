namespace Domain.Source;

public static class Paths
{
    /// <summary>A repo-relative path with forward slashes, for messages.</summary>
    public static string Rel(string root, string path) =>
        Path.GetRelativePath(root, path).Replace('\\', '/');

    /// <summary>Walks up from <paramref name="start"/> to the folder holding theme.yaml and text/publication.yaml (or text/book.yaml).</summary>
    public static string? FindRoot(string start)
    {
        for (var dir = new DirectoryInfo(Path.GetFullPath(start)); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "theme.yaml")) &&
                (File.Exists(Path.Combine(dir.FullName, "text", "publication.yaml")) || File.Exists(Path.Combine(dir.FullName, "text", "book.yaml"))))
                return dir.FullName;
        }
        return null;
    }

    static readonly Dictionary<string, (DateTime Stamp, string? Folder, string? Version)> rulesetLines = new();

    /// <summary>
    /// publication.yaml's ruleset: and ruleset_version: lines, as written. A book names the folder
    /// its rules live in (ruleset: ../domain-ruleset, relative to the book's folder) and the version
    /// it bakes from (ruleset_version: v0.1, a git tag in that folder). A project with no ruleset:
    /// line keeps its rules in its own folder.
    /// </summary>
    public static (string? Folder, string? Version) RulesetLines(string root)
    {
        var pub = Path.Combine(root, "text", "publication.yaml");
        if (!File.Exists(pub)) return (null, null);
        var stamp = File.GetLastWriteTimeUtc(pub);
        lock (rulesetLines)
            if (rulesetLines.TryGetValue(pub, out var hit) && hit.Stamp == stamp) return (hit.Folder, hit.Version);
        string? folder = null, version = null;
        try
        {
            var map = Yaml.TryLoadFile(pub, "text/publication.yaml", new DiagnosticBag());
            folder = map?.Str("ruleset") is { Length: > 0 } f ? f : null;
            version = map?.Str("ruleset_version") is { Length: > 0 } v ? v : null;
        }
        catch (IOException) { }
        lock (rulesetLines) rulesetLines[pub] = (stamp, folder, version);
        return (folder, version);
    }

    /// <summary>
    /// The folder a project's rules live in: data/, schemas/, symbols/ and data/aliases.yaml. That's
    /// the folder publication.yaml's ruleset: line names, or the project's own folder when it has
    /// none. Given a ruleset folder itself (which has no publication.yaml), it returns it unchanged.
    /// </summary>
    public static string Ruleset(string root)
    {
        var (folder, _) = RulesetLines(root);
        return folder is null ? root : Path.GetFullPath(Path.Combine(root, folder));
    }
}
