using Domain.Source;

namespace Domain.Source.Tests;

/// <summary>
/// Helpers: the tests' own sample project, and throwaway copies of it for tests that write files.
/// The sample is a frozen copy of the Core Codex and its ruleset (tests/sample/, laid out as the two
/// repositories sit side by side), so the tests never read the books being written.
/// </summary>
static class TestRepo
{
    /// <summary>The editor's repository: the folder holding DomainSource.sln.</summary>
    public static string EditorRoot { get; } = FindEditorRoot();

    /// <summary>The sample book (tests/sample/domain-core-codex); its rules are in the domain-ruleset folder beside it.</summary>
    public static string SampleRoot { get; } = Path.Combine(EditorRoot, "tests", "sample", "domain-core-codex");

    /// <summary>A project's ruleset folder (data/, schemas/, symbols/), beside the book.</summary>
    public static string Rules(string root) => Paths.Ruleset(root);

    /// <summary>A file of the project by its usual name: data/, schemas/ and symbols/ are the ruleset's, the rest the book's.</summary>
    public static string PathOf(string root, string rel) =>
        rel.Split('/')[0] is "data" or "schemas" or "symbols" && !rel.StartsWith("data/products/") && rel != "schemas/product.yaml"
            ? Path.Combine(Rules(root), rel)
            : Path.Combine(root, rel);

    static string FindEditorRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "DomainSource.sln"))) return dir.FullName;
        throw new InvalidOperationException("The editor's repository (DomainSource.sln) wasn't found.");
    }

    /// <summary>
    /// The warnings the sample has, by file and message (a link to a section not written yet), so a
    /// test that checks an operation left a copy clean asks only for no problems beyond these.
    /// </summary>
    static readonly Lazy<HashSet<(string, string)>> realWarnings = new(() =>
        Domain.Source.Checking.Checker.Check(SourceRepo.Load(SampleRoot)).Diagnostics
            .Where(d => d.Severity != Severity.Info).Select(d => (d.File, d.Message)).ToHashSet());

    /// <summary>A warning or error the real source doesn't already have: what a "checks clean" test looks for.</summary>
    public static bool IsNew(Diagnostic d) => d.Severity != Severity.Info && !realWarnings.Value.Contains((d.File, d.Message));

    /// <summary>
    /// A species of the tests' own, with its default subspecies and no features yet, so tests that
    /// add features don't depend on how far Matt's own species are filled in. Its numbers are the
    /// first Drakeborn's (it scores 16 before features, with a 12-point budget). Returns its slug.
    /// </summary>
    public static string AddBlankSpecies(string root, string slug = "testkin")
    {
        File.WriteAllText(Path.Combine(Rules(root), "data", "species", slug + ".yaml"),
            $"id: species.{slug}\nname: Testkin\nsummary: A species for the tests.\nsize: medium\nspeed: 6\nskill_points: 9\nfeature_points: 12\n");
        File.WriteAllText(Path.Combine(Rules(root), "data", "subspecies", slug + ".yaml"),
            $"id: subspecies.{slug}\nname: Plain\nspecies: species.{slug}\nsummary: The standard Testkin.\nattribute: attr.logic\n" +
            "stamina: 21\nmana: 24\nfaith: 12\nvision_range: 12\nvision_type: normal\nmovement: walk\nskills: 6\n");
        return slug;
    }

    /// <summary>
    /// Copies the sample book and its ruleset to a temp folder, side by side as in tests/sample/, and
    /// returns the book's folder. Text files are copied with LF line endings, as the repository stores
    /// them: a Windows checkout can have CRLF, and the tests edit and compare the copies' text exactly.
    /// </summary>
    public static string Copy()
    {
        var dest = Path.Combine(Path.GetTempPath(), "domainsrc-test-" + Guid.NewGuid().ToString("N")[..8]);
        var sample = Path.GetDirectoryName(SampleRoot)!;
        foreach (var dir in Directory.GetDirectories(sample))
            CopyDir(dir, Path.Combine(dest, Path.GetFileName(dir)));
        return Path.Combine(dest, Path.GetFileName(SampleRoot));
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
        foreach (var f in Directory.GetFiles(from)) CopyFile(f, Path.Combine(to, Path.GetFileName(f)));
        foreach (var d in Directory.GetDirectories(from)) CopyDir(d, Path.Combine(to, Path.GetFileName(d)));
    }

    static readonly HashSet<string> binary = new(StringComparer.OrdinalIgnoreCase)
        { ".ttf", ".otf", ".woff", ".woff2", ".png", ".jpg", ".jpeg", ".gif", ".pdf" };

    static void CopyFile(string from, string to)
    {
        if (binary.Contains(Path.GetExtension(from))) File.Copy(from, to);
        else File.WriteAllText(to, File.ReadAllText(from).Replace("\r\n", "\n"), new System.Text.UTF8Encoding(false));
    }
}
