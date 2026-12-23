using Domain.Source;

namespace Domain.Source.Tests;

/// <summary>Helpers: the real repository root, and throwaway copies of it for tests that write files.</summary>
static class TestRepo
{
    public static string RealRoot { get; } =
        Paths.FindRoot(AppContext.BaseDirectory) ?? throw new InvalidOperationException("Repo root not found.");

    /// <summary>Copies the source files and fonts (not docs or build output) to a temp folder.</summary>
    public static string Copy()
    {
        var dest = Path.Combine(Path.GetTempPath(), "domainsrc-test-" + Guid.NewGuid().ToString("N")[..8]);
        foreach (var dir in new[] { "data", "schemas", "text", "fonts", "symbols" })
            CopyDir(Path.Combine(RealRoot, dir), Path.Combine(dest, dir));
        File.Copy(Path.Combine(RealRoot, "theme.yaml"), Path.Combine(dest, "theme.yaml"));
        return dest;
    }

    /// <summary>
    /// Writes blocks at the end of a chapter's paragraphs.txt and lists the given IDs at the end of
    /// one of its sections, the way the editor will. Returns the paragraphs.txt path.
    /// </summary>
    public static string AddBlocks(string root, string chapter, string section, string text, params string[] ids)
    {
        var dir = Path.Combine(root, "text", chapter);
        var paragraphs = Path.Combine(dir, "paragraphs.txt");
        File.AppendAllText(paragraphs, "\n" + text + "\n");
        var sectionFile = Path.Combine(dir, "sections", section + ".section");
        foreach (var id in ids)
        {
            var last = File.ReadAllText(sectionFile).TrimEnd('\n').Split('\n')[^1].TrimStart(' ', '-');
            Domain.Source.Prose.SectionFiles.InsertBlock(sectionFile, id, last);
        }
        return paragraphs;
    }

    static void CopyDir(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var f in Directory.GetFiles(from)) File.Copy(f, Path.Combine(to, Path.GetFileName(f)));
        foreach (var d in Directory.GetDirectories(from)) CopyDir(d, Path.Combine(to, Path.GetFileName(d)));
    }
}
