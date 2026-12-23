using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;
using Domain.Source.Styling;

namespace Domain.Source.Data;

/// <summary>A refusal the format editor shows as it is, like "There's already a symbol at term.critical."</summary>
public sealed class SymbolEditException(string message) : InvalidOperationException(message);

/// <summary>One symbol as the Glossary tab edits it. A null or empty field is left out of the record.</summary>
public sealed class SymbolEdit
{
    public string Id { get; set; } = "";
    public string? Name { get; set; }
    public string? Symbol { get; set; }
    public string? Color { get; set; }
    public string? IconColor { get; set; }
    public string? TextColor { get; set; }
    public string? Style { get; set; }
    public string? Summary { get; set; }
    /// <summary>True to create the record; false to change one that exists.</summary>
    public bool IsNew { get; set; }
}

/// <summary>
/// Writes symbol records for the format editor's Glossary tab: a new symbol is a new record (and so
/// a new glossary entry), and an edit changes only the symbol's own lines, keeping every other line
/// and comment in the file. Also takes a new SVG into symbols/.
/// </summary>
public static partial class SymbolEditor
{
    /// <summary>The fields the tab edits, in the order a new record writes them.</summary>
    public static readonly (string Key, Func<SymbolEdit, string?> Get)[] Fields =
    [
        ("name", e => e.Name),
        ("symbol", e => e.Symbol),
        ("color", e => e.Color),
        ("icon_color", e => e.IconColor),
        ("text_color", e => e.TextColor),
        ("style", e => e.Style),
        ("summary", e => e.Summary),
    ];

    static readonly HashSet<string> Editable = Fields.Select(f => f.Key).ToHashSet();

    [GeneratedRegex(@"^[a-z][a-z0-9-]*\.[a-z0-9][a-z0-9-]*$")]
    private static partial Regex IdShape();
    [GeneratedRegex(@"^#(?:[0-9a-fA-F]{3}|[0-9a-fA-F]{6})$")]
    private static partial Regex HexColor();
    [GeneratedRegex(@"^[A-Za-z][A-Za-z0-9 ._/-]*$")]
    private static partial Regex PlainScalar();
    [GeneratedRegex(@"^[a-z0-9][a-z0-9-]*\.svg$")]
    private static partial Regex SvgName();

    static readonly JsonSerializerOptions Quote = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    static readonly string[] YamlWords = ["true", "false", "yes", "no", "on", "off", "null", "y", "n"];

    /// <summary>
    /// The record types a new symbol can be: schemas with a symbol field whose required fields the
    /// tab can fill (term., outcome., currency., domain.). Attributes need a domain and a short name,
    /// so they're edited, not created, here.
    /// </summary>
    public static IEnumerable<Schema> CreatableTypes(DataStore data) =>
        data.Schemas.Values
            .Where(s => s.Fields.Any(f => f.Type == "symbol") &&
                        s.Fields.Where(f => f.Required).All(f => f.Name == "id" || Editable.Contains(f.Name)))
            .OrderBy(s => s.Label, StringComparer.Ordinal);

    /// <summary>Creates or changes a symbol record. Returns the record file's path under the root.</summary>
    public static string Save(string root, SymbolEdit edit)
    {
        var repo = SourceRepo.Load(root);
        var id = edit.Id.Trim();
        if (!IdShape().IsMatch(id))
            throw new SymbolEditException($"The address {id} should be type.name in lowercase, like term.critical.");

        foreach (var (key, get) in Fields.Where(f => f.Key.EndsWith("color")))
            if (Clean(get(edit)) is { } c && !HexColor().IsMatch(c))
                throw new SymbolEditException($"{key} should be a color like #b0442c, not {c}.");
        if (Clean(edit.Style) is { } style &&
            (!repo.Theme.Presets.TryGetValue(style, out var preset) || preset.Kind != PresetKinds.Inline))
            throw new SymbolEditException($"{style} isn't an inline preset in theme.yaml.");
        if (Clean(edit.Symbol) is { } sym && Symbols.TryLoad(root, sym, out var problem) is null)
            throw new SymbolEditException($"The icon {sym} can't be used: {problem}.");

        if (edit.IsNew)
        {
            if (repo.Data.Records.ContainsKey(id) || new SourceIndex(repo).Resolve(id) is not null)
                throw new SymbolEditException($"There's already something at {id}.");
            var schema = CreatableTypes(repo.Data).FirstOrDefault(s => id.StartsWith(s.Prefix))
                ?? throw new SymbolEditException($"A new symbol's address starts with {string.Join(", ", CreatableTypes(repo.Data).Select(s => s.Prefix))}.");
            if (Clean(edit.Name) is null) throw new SymbolEditException("A symbol needs its text (the name after the icon).");
            foreach (var f in schema.Fields.Where(f => f.Required && f.Name != "id"))
                if (Clean(Fields.First(x => x.Key == f.Name).Get(edit)) is null)
                    throw new SymbolEditException($"A {schema.Type} needs its {f.Name}.");

            var sb = new StringBuilder($"# Made in the format editor's Glossary tab.\nid: {id}\n");
            foreach (var (key, get) in Fields)
                if (schema.Fields.Any(f => f.Name == key) && Clean(get(edit)) is { } v)
                    sb.Append(Line(key, v)).Append('\n');
            var rel = $"{schema.Folder}/{id[schema.Prefix.Length..]}.yaml";
            var full = Path.Combine(root, rel);
            if (File.Exists(full)) throw new SymbolEditException($"{rel} already exists.");
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            File.WriteAllText(full, sb.ToString(), new UTF8Encoding(false));
            return rel;
        }

        if (!repo.Data.TryGet(id, out var rec))
            throw new SymbolEditException($"There's no symbol at {id}.");
        var path = Path.Combine(root, rec.File);
        var lines = File.ReadAllText(path).Replace("\r\n", "\n").TrimEnd('\n').Split('\n').ToList();
        foreach (var (key, get) in Fields)
        {
            var spec = rec.Schema.Fields.FirstOrDefault(f => f.Name == key);
            if (spec is null) continue;
            var value = Clean(get(edit));
            if (value is null && spec.Required)
                throw new SymbolEditException($"{id} needs its {key}.");
            if (value == rec.Get(key)) continue;   // unchanged: keep the line exactly as written
            SetLine(lines, key, value);
        }
        File.WriteAllText(path, string.Join("\n", lines) + "\n", new UTF8Encoding(false));
        return rec.File;
    }

    /// <summary>
    /// Adds a new SVG to symbols/ (or one of its folders), after checking it can be drawn.
    /// Returns its name as a record names it ("terms/critical.svg").
    /// </summary>
    public static string AddSymbolFile(string root, string? folder, string fileName, string svg)
    {
        fileName = fileName.Trim().ToLowerInvariant();
        if (!SvgName().IsMatch(fileName))
            throw new SymbolEditException("The file name should be lowercase letters, digits and hyphens, ending in .svg.");
        folder = string.IsNullOrWhiteSpace(folder) ? null : folder.Trim().ToLowerInvariant();
        if (folder is not null && !Regex.IsMatch(folder, "^[a-z0-9][a-z0-9-]*$"))
            throw new SymbolEditException("The folder should be one name in lowercase letters, digits and hyphens.");
        var name = folder is null ? fileName : $"{folder}/{fileName}";
        var path = Symbols.PathOf(root, name) ?? throw new SymbolEditException("That file would land outside symbols/.");
        if (File.Exists(path)) throw new SymbolEditException($"symbols/{name} already exists.");

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, svg, new UTF8Encoding(false));
        if (Symbols.TryLoad(root, name, out var problem) is null)
        {
            File.Delete(path);
            throw new SymbolEditException($"That SVG can't be used: {problem}.");
        }
        return name;
    }

    static string? Clean(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim();

    static string Line(string key, string value) => $"{key}: {Scalar(key, value)}";

    /// <summary>A value as YAML: plain when that reads the same, else double-quoted (JSON's quoting is valid YAML).</summary>
    static string Scalar(string key, string value) =>
        !key.EndsWith("color") && PlainScalar().IsMatch(value) && !value.Contains(": ") && !value.Contains(" #") &&
        !YamlWords.Contains(value.ToLowerInvariant())
            ? value
            : JsonSerializer.Serialize(value, Quote);

    /// <summary>Replaces a top-level key's line (and a folded value's indented lines), appends it, or removes it.</summary>
    static void SetLine(List<string> lines, string key, string? value)
    {
        var at = lines.FindIndex(l => l.StartsWith(key + ":"));
        if (at >= 0)
        {
            int end = at + 1;
            while (end < lines.Count && lines[end].Length > 0 && char.IsWhiteSpace(lines[end][0])) end++;
            lines.RemoveRange(at, end - at);
            if (value is not null) lines.Insert(at, Line(key, value));
            return;
        }
        if (value is null) return;
        // A new line goes after the field the tab lists before it (icon_color after color), so the
        // symbol's lines stay together; failing that, after the last top-level field.
        var order = Fields.Select(f => f.Key).ToList();
        for (int i = order.IndexOf(key) - 1; i >= 0; i--)
        {
            var prev = lines.FindIndex(l => l.StartsWith(order[i] + ":"));
            if (prev < 0) continue;
            int end = prev + 1;
            while (end < lines.Count && lines[end].Length > 0 && char.IsWhiteSpace(lines[end][0])) end++;
            lines.Insert(end, Line(key, value));
            return;
        }
        var last = lines.FindLastIndex(l => l.Length > 0 && !char.IsWhiteSpace(l[0]) && !l.StartsWith('#'));
        lines.Insert(last + 1, Line(key, value));
    }
}
