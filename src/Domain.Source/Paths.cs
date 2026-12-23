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
}
