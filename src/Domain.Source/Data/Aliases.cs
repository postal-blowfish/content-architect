using System.Text;
using System.Text.RegularExpressions;

namespace Domain.Source.Data;

/// <summary>
/// Shorthand for addresses, from data/aliases.yaml: @[body] stands for @[domain.body]. The full
/// address is the main form (Matt, 2026-12-22), so check rewrites aliases in the text to it; an
/// alias only saves typing.
/// </summary>
public static partial class Aliases
{
    public const string File = "data/aliases.yaml";

    [GeneratedRegex(@"^[a-z][a-z0-9-]*$")]
    public static partial Regex NameShape();

    /// <summary>A reference written with a bare name: @[name] or @[name|label], unless escaped as \@.</summary>
    [GeneratedRegex(@"(?<!\\)@\[(\s*)([a-z][a-z0-9-]*)(\s*)(\||\])")]
    private static partial Regex BareRef();

    [GeneratedRegex(@"^([a-z][a-z0-9-]*)\s*:")]
    private static partial Regex EntryLine();

    /// <summary>The aliases file, in the project's ruleset folder (its own folder when it names none).</summary>
    public static string PathIn(string root) => Path.Combine(Paths.Ruleset(root), File);

    /// <summary>Reads the aliases, in file order. A missing file means no aliases.</summary>
    public static Dictionary<string, string> Load(string root, DiagnosticBag diags)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        var path = PathIn(root);
        if (!System.IO.File.Exists(path)) return result;
        var map = Yaml.TryLoadFile(path, File, diags);
        if (map is null) return result;
        foreach (var (name, target) in map)
        {
            if (target is string t) result[name] = t.Trim();
            else diags.Error(File, 0, $"Alias {name} should name one address, like {name}: domain.{name}.");
        }
        return result;
    }

    /// <summary>
    /// Rewrites every alias written in <paramref name="text"/> to its full address and returns the
    /// new text, with how many it changed. Names that aren't aliases are left alone.
    /// </summary>
    public static (string Text, int Changed) Expand(string text, IReadOnlyDictionary<string, string> aliases)
    {
        int changed = 0;
        var result = BareRef().Replace(text, m =>
        {
            if (!aliases.TryGetValue(m.Groups[2].Value, out var target)) return m.Value;
            changed++;
            return "@[" + m.Groups[1].Value + target + m.Groups[3].Value + m.Groups[4].Value;
        });
        return (result, changed);
    }

    /// <summary>The files under text/ and data/ that use an alias, with how many uses each.</summary>
    public static List<(string File, int Uses)> FindUses(SourceRepo repo)
    {
        var uses = new List<(string, int)>();
        foreach (var path in TextFiles(repo))
        {
            var (_, n) = Expand(System.IO.File.ReadAllText(path), repo.Data.Aliases);
            if (n > 0) uses.Add((Paths.Rel(repo.Root, path), n));
        }
        return uses;
    }

    /// <summary>Writes every alias in the text and the records as its full address. Returns how many changed.</summary>
    public static int ExpandInFiles(SourceRepo repo)
    {
        int total = 0;
        foreach (var path in TextFiles(repo))
        {
            var original = System.IO.File.ReadAllText(path);
            var (text, n) = Expand(original, repo.Data.Aliases);
            if (n == 0) continue;
            System.IO.File.WriteAllText(path, text, new UTF8Encoding(false));
            total += n;
        }
        return total;
    }

    /// <summary>Passage files and record files: everywhere a reference can be written by hand.</summary>
    static IEnumerable<string> TextFiles(SourceRepo repo)
    {
        if (repo.Data.Aliases.Count == 0) yield break;
        var files = repo.Passages.Select(p => p.FullPath)
            .Concat(repo.Book.All.Where(c => c.Loose is not null).Select(c => c.Loose!.FullPath))
            .Concat(repo.Data.Records.Values.Select(r => Path.Combine(repo.Root, r.File)));
        foreach (var f in files.Distinct()) yield return f;
    }

    /// <summary>Adds or changes one alias in data/aliases.yaml, keeping the file's comments.</summary>
    public static void Set(string root, string name, string target)
    {
        var lines = ReadLines(root);
        var line = $"{name}: {target}";
        var at = lines.FindIndex(l => EntryLine().Match(l) is { Success: true } m && m.Groups[1].Value == name);
        if (at >= 0) lines[at] = line; else lines.Add(line);
        WriteLines(root, lines);
    }

    /// <summary>Removes one alias from data/aliases.yaml. Returns false if there was none.</summary>
    public static bool Remove(string root, string name)
    {
        var lines = ReadLines(root);
        var removed = lines.RemoveAll(l => EntryLine().Match(l) is { Success: true } m && m.Groups[1].Value == name);
        if (removed > 0) WriteLines(root, lines);
        return removed > 0;
    }

    static List<string> ReadLines(string root)
    {
        var path = PathIn(root);
        if (!System.IO.File.Exists(path)) return ["# Shorthand for symbol addresses: @[name] means the address after the colon."];
        var lines = System.IO.File.ReadAllText(path).Replace("\r\n", "\n").Split('\n').ToList();
        while (lines.Count > 0 && lines[^1].Length == 0) lines.RemoveAt(lines.Count - 1);
        return lines;
    }

    static void WriteLines(string root, List<string> lines) =>
        System.IO.File.WriteAllText(PathIn(root), string.Join("\n", lines) + "\n", new UTF8Encoding(false));
}
