using System.Text;
using System.Text.RegularExpressions;
using Domain.Source.Data;

namespace Domain.Source.Rendering;

/// <summary>
/// Record layouts (Matt, 2026-12-28): one layout per record type, saying how every record of that
/// type is drawn as an entry in the book: its headline, its prose, its numbers, and the entries
/// of the records under it. A layout is ordinary markup with the record's values as data tokens,
/// <c>{species.name}</c>, the same way a chapter opener holds <c>{chapter.title}</c>, plus
/// <c>@@entries[...]</c> lines that draw the records under it with their own layouts.
/// <para>
/// A type's layout is <c>layouts/&lt;type&gt;.layout</c> in the book (a built-in one until it's
/// saved). A record follows its type's layout until its own markup is adjusted; then it keeps its
/// own copy, <c>layouts/&lt;type&gt;/&lt;slug&gt;.layout</c>, still with tokens, so its values keep
/// flowing in. Reverting a record deletes its copy, and it follows the layout again.
/// </para>
/// </summary>
public static partial class Layouts
{
    public const string Folder = "layouts";
    public const string Extension = ".layout";

    [GeneratedRegex(@"(?<!\\)\{(?<type>[a-z][a-z0-9-]*)\.(?<field>[a-z][a-z0-9_]*)\}")]
    private static partial Regex Token();
    [GeneratedRegex(@"^@@(?<kind>entries|entry)\[(?<target>[^\]]+)\]\s*$")]
    private static partial Regex EntriesLine();
    [GeneratedRegex(@"^(?<colons>:{3,})\s*[a-z][a-z0-9-]*\s*(?:\^\S+)?\s*$")]
    private static partial Regex BoxOpen();
    [GeneratedRegex(@"^(?<colons>:{3,})\s*$")]
    private static partial Regex BoxClose();

    /// <summary>A ::: box being drawn: where it starts in the output, and whether it held values and kept any.</summary>
    sealed class Box(string colons, int start)
    {
        public string Colons { get; } = colons;
        public int Start { get; } = start;
        public bool HadValues { get; set; }
        public bool KeptValues { get; set; }
    }

    /// <summary>Unsaved values, by record ID and field (what the Records tab has typed but not saved).</summary>
    public sealed class Drafts
    {
        public Dictionary<string, Dictionary<string, string?>>? Values { get; init; }
        /// <summary>Layouts being typed, by type.</summary>
        public Dictionary<string, string?>? Layouts { get; init; }
        /// <summary>A record's own markup being typed, by record ID.</summary>
        public Dictionary<string, string?>? Markups { get; init; }
    }

    public static string LayoutFile(string type) => $"{Folder}/{type}{Extension}";
    public static string OwnFile(Record rec) => $"{Folder}/{rec.Schema.Type}/{rec.Slug}{Extension}";

    /// <summary>The type's layout: its file in the book, or the built-in one while there's no file.</summary>
    public static (string Text, bool Saved) Layout(SourceRepo repo, string type)
    {
        var path = Path.Combine(repo.Root, LayoutFile(type));
        if (File.Exists(path)) return (Clean(File.ReadAllText(path)), true);
        return (repo.Data.Schemas.TryGetValue(type, out var schema) ? BuiltIn(schema) : "", false);
    }

    /// <summary>The record's own markup, if it's been adjusted; null while it follows its type's layout.</summary>
    public static string? Own(SourceRepo repo, Record rec)
    {
        var path = Path.Combine(repo.Root, OwnFile(rec));
        return File.Exists(path) ? Clean(File.ReadAllText(path)) : null;
    }

    /// <summary>The markup a record is drawn from: its own, or its type's layout.</summary>
    public static string Markup(SourceRepo repo, Record rec) => Own(repo, rec) ?? Layout(repo, rec.Schema.Type).Text;

    /// <summary>The types that have a layout: species, subspecies, feature, Origin and History have built-in ones; any type with a saved layout too.</summary>
    public static IEnumerable<Schema> Types(SourceRepo repo)
    {
        var saved = Directory.Exists(Path.Combine(repo.Root, Folder))
            ? Directory.GetFiles(Path.Combine(repo.Root, Folder), "*" + Extension).Select(f => Path.GetFileNameWithoutExtension(f)).ToHashSet()
            : [];
        string[] order = ["species", "subspecies", "feature", "origin", "history"];
        return repo.Data.Schemas.Values.Where(s => order.Contains(s.Type) || saved.Contains(s.Type))
            .OrderBy(s => Array.IndexOf(order, s.Type) is var i && i >= 0 ? i : 99).ThenBy(s => s.Label, StringComparer.Ordinal);
    }

    /// <summary>
    /// The records a layout is shown with, first one first: for species, the order of the Records tab's
    /// list; a subspecies or a feature of the first species before any other.
    /// </summary>
    public static IEnumerable<Record> Examples(DataStore data, string type)
    {
        var species = data.OfType("species").ToList();
        IEnumerable<Record> ordered = type switch
        {
            "subspecies" => species.SelectMany(sp => Children(data, sp, "subspecies")),
            "feature" => species.SelectMany(sp => new[] { sp }.Concat(Children(data, sp, "subspecies")))
                .SelectMany(r => r.Fields.StrList("features")).Where(data.Records.ContainsKey).Select(id => data.Records[id]),
            _ => data.OfType(type),
        };
        var list = ordered.Where(r => r.Schema.Type == type).Distinct().ToList();
        return list.Concat(data.OfType(type).Where(r => !list.Contains(r)));
    }

    // ---- saving -------------------------------------------------------------------------

    /// <summary>Saves a type's layout to the book. Returns the file's path under the book.</summary>
    public static string SaveLayout(string root, string type, string text)
    {
        var rel = LayoutFile(Check(type));
        Write(Path.Combine(root, rel), text);
        return rel;
    }

    /// <summary>Takes a type's saved layout away, so it's drawn with the built-in one again.</summary>
    public static void ResetLayout(string root, string type)
    {
        var path = Path.Combine(root, LayoutFile(Check(type)));
        if (File.Exists(path)) File.Delete(path);
    }

    /// <summary>
    /// Saves a record's own markup. Markup the same as its type's layout isn't kept: the record
    /// follows the layout again. Returns the file's path under the book, or null when it follows the layout.
    /// </summary>
    public static string? SaveOwn(string root, string id, string text)
    {
        var repo = SourceRepo.Load(root);
        if (!repo.Data.TryGet(id, out var rec)) throw new RecordEditException($"There's no record at {id}.");
        if (Clean(text) == Layout(repo, rec.Schema.Type).Text) { Revert(root, id); return null; }
        var rel = OwnFile(rec);
        Write(Path.Combine(root, rel), text);
        return rel;
    }

    /// <summary>Deletes a record's own markup, so it's drawn from its type's layout again.</summary>
    public static void Revert(string root, string id)
    {
        var repo = SourceRepo.Load(root);
        if (!repo.Data.TryGet(id, out var rec)) throw new RecordEditException($"There's no record at {id}.");
        var path = Path.Combine(root, OwnFile(rec));
        if (File.Exists(path)) File.Delete(path);
        var dir = Path.GetDirectoryName(path)!;
        if (Directory.Exists(dir) && !Directory.EnumerateFileSystemEntries(dir).Any()) Directory.Delete(dir);
    }

    /// <summary>The records of a type that have their own markup, and so don't follow changes to the layout.</summary>
    public static IEnumerable<Record> Adjusted(SourceRepo repo, string type) =>
        repo.Data.OfType(type).Where(r => File.Exists(Path.Combine(repo.Root, OwnFile(r))));

    static string Check(string type) =>
        Regex.IsMatch(type, "^[a-z][a-z0-9-]*$") ? type : throw new RecordEditException($"{type} isn't a record type.");

    static void Write(string path, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, Clean(text) + "\n");
    }

    static string Clean(string text) => text.Replace("\r\n", "\n").Trim('\n').TrimEnd();

    // ---- drawing --------------------------------------------------------------------------

    /// <summary>
    /// A record's entry as markup: its markup with every token filled in from its values, and its
    /// @@entries lines replaced by the entries of the records under it. With placeholders on (the
    /// Records tab), a prose field still to write shows as a note; in the book its line is left out.
    /// </summary>
    public static string Expand(SourceRepo repo, Record rec, Drafts? drafts = null, bool placeholders = false) =>
        Expand(repo, rec, drafts, placeholders, [], 0);

    static string Expand(SourceRepo repo, Record rec, Drafts? drafts, bool placeholders, List<Record> context, int depth)
    {
        if (depth > 4 || context.Contains(rec)) return "";
        var markup = drafts?.Markups?.GetValueOrDefault(rec.Id)
                     ?? Own(repo, rec)
                     ?? drafts?.Layouts?.GetValueOrDefault(rec.Schema.Type)
                     ?? Layout(repo, rec.Schema.Type).Text;
        var inner = context.Append(rec).ToList();
        var output = new List<string>();
        // The ::: boxes open around the line being drawn. A box whose values all drop out (every
        // field in it empty, no entries under it) is left out whole, its heading and other fixed
        // lines with it (Matt, 2026-12-28), so an Origin with no language points shows no
        // "Available Languages" box. A box with no values in it at all is kept as written.
        var boxes = new Stack<Box>();
        void Saw(bool kept)
        {
            if (boxes.Count == 0) return;
            boxes.Peek().HadValues = true;
            if (kept) boxes.Peek().KeptValues = true;
        }
        foreach (var line in markup.Replace("\r\n", "\n").Split('\n'))
        {
            if (BoxOpen().Match(line.Trim()) is { Success: true } open)
            {
                boxes.Push(new Box(open.Groups["colons"].Value, output.Count));
                output.Add(line);
                continue;
            }
            if (BoxClose().Match(line.Trim()) is { Success: true } close && boxes.Count > 0 && boxes.Peek().Colons == close.Groups["colons"].Value)
            {
                var box = boxes.Pop();
                if (box.HadValues && !box.KeptValues) { output.RemoveRange(box.Start, output.Count - box.Start); Saw(false); continue; }
                output.Add(line);
                if (box.HadValues) Saw(true);
                continue;
            }
            if (EntriesLine().Match(line.Trim()) is { Success: true } m)
            {
                var children = m.Groups["kind"].Value == "entry"
                    ? (repo.Data.TryGet(m.Groups["target"].Value.Trim(), out var one) ? [one] : [])
                    : Under(repo.Data, rec, inner, m.Groups["target"].Value.Trim());
                var drew = false;
                foreach (var child in children)
                {
                    var text = Expand(repo, child, drafts, placeholders, inner, depth + 1);
                    if (text.Length == 0) continue;
                    output.Add("");
                    output.Add(text);
                    output.Add("");
                    drew = true;
                }
                Saw(drew);
                continue;
            }
            // A line that's only a prose field: the field's paragraphs, or nothing (or a note) when it's empty.
            if (Token().Match(line.Trim()) is { Success: true } only && only.Length == line.Trim().Length
                && Find(inner, only.Groups["type"].Value) is { } owner && owner.Schema.Fields.FirstOrDefault(f => f.Name == only.Groups["field"].Value) is { } spec)
            {
                var v = Value(owner, spec, drafts);
                if (string.IsNullOrWhiteSpace(v))
                {
                    // The Records tab's note on prose still to write keeps its box, so the note shows where the prose goes.
                    if (placeholders) output.Add($"[placeholder] {Label(spec.Name)} of {Escape(Get(owner, "name", drafts) ?? owner.Id)}: still to write, in the side panel.");
                    Saw(placeholders);
                    continue;
                }
                output.Add(v);
                Saw(true);
                continue;
            }
            // A line whose every value is empty (a list item for a grant this record doesn't have) is
            // left out, in the book and in the Records tab alike, so the entry reads as it prints.
            var tokens = Token().Matches(line).Where(t => Find(inner, t.Groups["type"].Value) is { } o && o.Schema.Fields.Any(f => f.Name == t.Groups["field"].Value)).ToList();
            if (tokens.Count > 0 && tokens.All(t =>
                    string.IsNullOrWhiteSpace(Value(Find(inner, t.Groups["type"].Value)!, Find(inner, t.Groups["type"].Value)!.Schema.Fields.First(f => f.Name == t.Groups["field"].Value), drafts))))
            {
                Saw(false);
                continue;
            }
            if (tokens.Count > 0) Saw(true);
            output.Add(Token().Replace(line, t =>
            {
                if (Find(inner, t.Groups["type"].Value) is not { } owner) return t.Value;
                if (owner.Schema.Fields.FirstOrDefault(f => f.Name == t.Groups["field"].Value) is not { } spec) return t.Value;
                var v = Value(owner, spec, drafts);
                return string.IsNullOrWhiteSpace(v) ? (placeholders ? "\\" + t.Value : "") : v;
            }));
        }
        // Runs of blank lines (from left-out lines and inserted entries) close up to one.
        var sb = new StringBuilder();
        bool blank = true;
        foreach (var l in output.SelectMany(o => o.Split('\n')))
        {
            if (string.IsNullOrWhiteSpace(l)) { if (!blank) sb.Append('\n'); blank = true; continue; }
            sb.Append(l).Append('\n');
            blank = false;
        }
        return sb.ToString().Trim('\n');
    }

    /// <summary>The innermost record being drawn of that type (a subspecies' layout can use {species.name} too).</summary>
    static Record? Find(List<Record> context, string type) => context.LastOrDefault(r => r.Schema.Type == type);

    /// <summary>
    /// The records an @@entries line draws: a refs field of the record (species.features), in its
    /// order; or a record type (subspecies), its records that point at this one, the one sharing this
    /// record's slug (the default subspecies) first, then by name.
    /// </summary>
    public static IEnumerable<Record> Under(DataStore data, Record rec, List<Record> context, string target)
    {
        var dot = target.IndexOf('.');
        if (dot > 0 && Find(context, target[..dot]) is { } owner && owner.Schema.Fields.Any(f => f.Name == target[(dot + 1)..] && f.Type == "refs"))
            return owner.Fields.StrList(target[(dot + 1)..]).Where(data.Records.ContainsKey).Select(id => data.Records[id]).ToList();
        if (dot < 0) return Children(data, rec, target);
        return [];
    }

    static IEnumerable<Record> Children(DataStore data, Record rec, string type) =>
        data.OfType(type).Where(r => r.Schema.Fields.Any(f => f.Type == "ref" && r.Get(f.Name) == rec.Id))
            .OrderBy(r => r.Slug == rec.Slug ? 0 : 1).ThenBy(r => r.Name, StringComparer.Ordinal);

    static string? Get(Record rec, string field, Drafts? drafts) =>
        drafts?.Values?.GetValueOrDefault(rec.Id) is { } over && over.TryGetValue(field, out var v) ? v : rec.Get(field);

    /// <summary>A field's value as markup: prose as written, a link for a record it names, a plain value escaped.</summary>
    static string? Value(Record rec, FieldSpec spec, Drafts? drafts)
    {
        if (spec.Type == "refs")
        {
            var ids = drafts?.Values?.GetValueOrDefault(rec.Id)?.GetValueOrDefault(spec.Name) is { } typed
                ? typed.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList()
                : rec.Fields.StrList(spec.Name);
            if (ids.Count == 0) return null;
            var links = ids.Select(id => $"@[{id}]").ToList();
            // A pick-one list (Matt, 2026-12-28) reads as a choice: "Physique or Talent", "A, B or C".
            return spec.PickOne && links.Count > 1
                ? string.Join(", ", links.Take(links.Count - 1)) + " or " + links[^1]
                : string.Join(", ", links);
        }
        var v = Get(rec, spec.Name, drafts)?.Trim();
        if (string.IsNullOrEmpty(v)) return null;
        return spec.Type switch
        {
            "markup" or "text" => RecordEditor.FixLinks(v.Replace("\r\n", "\n")),
            "ref" => $"@[{v}]",
            "choice" => Escape(v.Replace('_', ' ')),
            _ => Escape(v),
        };
    }

    static string Escape(string v) => v.Replace("@", "\\@").Replace("{", "\\{");

    static string Label(string key) => char.ToUpperInvariant(key[0]) + key[1..].Replace('_', ' ');

    // ---- the built-in layouts -------------------------------------------------------------

    /// <summary>
    /// The layout a type starts with, before one is saved: species, subspecies and features have
    /// their own; any other type gets one from its schema (its name as a header, its prose, a line
    /// for each value, and the entries of the records it lists).
    /// </summary>
    public static string BuiltIn(Schema schema) => schema.Type switch
    {
        "species" => """
            # {species.name}

            {species.description}

            - **Size:** {species.size}
            - **Speed:** {species.speed}
            - **Skill points:** {species.skill_points}

            @@entries[species.features]

            @@entries[subspecies]
            """,
        "subspecies" => """
            ## {subspecies.name}

            {subspecies.description}

            - **Attribute:** +1 {subspecies.attribute}
            - **Pools:** {subspecies.stamina} @[pool.stamina], {subspecies.mana} @[pool.mana], {subspecies.faith} @[pool.faith]
            - **Vision:** {subspecies.vision_range} cells, {subspecies.vision_type}
            - **Movement:** {subspecies.movement}
            - **Skills:** {subspecies.skills}

            @@entries[subspecies.features]
            """,
        "feature" => """
            **{feature.name}.** {feature.text}
            """,
        // An Origin or a History (Matt, 2026-12-28): its headline, its prose, what it gives, its
        // features, and the questions for the DM that close every entry.
        "origin" => """
            ## {origin.name}

            {origin.description}

            - **Attribute:** +1 to {origin.attributes}
            - **Languages at rank 1:** {origin.starting_languages}
            - **Also at rank 1:** {origin.languages}
            - **Language points:** {origin.language_points}, for {origin.language_list}
            - **Beyond the list:** {origin.language_list_limit}
            - **Contact:** {origin.contact}

            @@entries[origin.features]

            ### Questions for your DM

            {origin.questions}
            """,
        "history" => """
            ## {history.name}

            {history.description}

            - **Skill points:** {history.skill_points}, for {history.skill_list} and the languages you know
            - **Starting money:** {history.money}
            - **Equipment:** {history.gear}

            @@entries[history.features]

            ### Questions for your DM

            {history.questions}
            """,
        _ => FromSchema(schema),
    };

    static string FromSchema(Schema schema)
    {
        var t = schema.Type;
        var lines = new List<string> { $"## {{{t}.name}}", "" };
        foreach (var f in schema.Fields.Where(f => f.Type is "markup" or "text"))
            lines.AddRange([$"{{{t}.{f.Name}}}", ""]);
        var values = schema.Fields.Where(f => f.Type is "string" or "int" or "choice" or "ref" or "roll" && f.Name is not ("name" or "id" or "belongs_to")).ToList();
        foreach (var f in values) lines.Add($"- **{Label(f.Name)}:** {{{t}.{f.Name}}}");
        if (values.Count > 0) lines.Add("");
        foreach (var f in schema.Fields.Where(f => f.Type == "refs"))
            lines.AddRange([$"@@entries[{t}.{f.Name}]", ""]);
        return string.Join("\n", lines).TrimEnd();
    }
}
