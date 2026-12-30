using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Domain.Source.Data;

/// <summary>A refusal the Records tab shows as it is, like "Speed should be a whole number."</summary>
public sealed class RecordEditException(string message) : InvalidOperationException(message);

/// <summary>One field of a record as a form shows it: its schema and its value.</summary>
public sealed record FormField(string Key, string Type, bool Required, string? Note, string? Value,
                               IReadOnlyList<string> Values, IReadOnlyList<FormOption> Options);

/// <summary>A choice a ref or refs field can take: a record's ID, the name to show for it, and its group (a skill's category).</summary>
public sealed record FormOption(string Id, string Name, string? Group = null);

/// <summary>A record as a form: generated from its type's schema.</summary>
public sealed record RecordForm(string Id, string Type, string Label, string Name, string File, IReadOnlyList<FormField> Fields);

/// <summary>
/// Writes data records for the editor's Records tab (Milestone 4). A form is generated from the
/// record type's schema; a save changes only the lines involved, keeping every other line and comment
/// in the file. Features are made, moved between a species and its subspecies, and deleted here, with
/// the features lists on both sides kept in step.
/// </summary>
public static partial class RecordEditor
{
    [GeneratedRegex(@"^[A-Za-z0-9][A-Za-z0-9 ._/+()-]*$")]
    private static partial Regex PlainScalar();
    [GeneratedRegex(@"[^a-z0-9]+")]
    private static partial Regex NotSlug();
    [GeneratedRegex(@"(?<!\\)@\{([^{}\n]*)\}")]
    private static partial Regex CurlyLink();

    /// <summary>
    /// Writes a link typed with curly braces, @{damage.blunt}, as the link it means, @[damage.blunt]:
    /// on its own, {...} inserts a value, so "@{...}" has no other use (Matt typed links this way).
    /// </summary>
    public static string FixLinks(string markup) => CurlyLink().Replace(WordsLink().Replace(markup, "@[$1|$2]"), "@[$1]");

    /// <summary>
    /// A section link with its own words, as Matt types it: @{advice.near-stone}near stone{} (or
    /// {/} to close). Saved as @[advice.near-stone|near stone], the form the repository reads.
    /// </summary>
    [GeneratedRegex(@"(?<!\\)@\{([^{}\n]*)\}([^{}\n]*?)\{/?\}")]
    private static partial Regex WordsLink();

    static readonly JsonSerializerOptions Quote = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    static readonly string[] YamlWords = ["true", "false", "yes", "no", "on", "off", "null", "y", "n", "~"];
    /// <summary>Fields a form doesn't show: the ID is fixed, lists of features are edited as features.</summary>
    static readonly string[] Hidden = ["id", "features", "belongs_to"];

    public static RecordForm? Form(DataStore data, string id) => data.TryGet(id, out var rec) ? FormOf(data, rec) : null;

    /// <summary>The form for a record, or for a blank one (a new entry's required fields).</summary>
    public static RecordForm FormOf(DataStore data, Record rec)
    {
        // A refs field (an Origin's language list, a History's skill list) is a list of the records it
        // can name, ticked or not; its value is their IDs joined with commas, in the record's order.
        var fields = rec.Schema.Fields
            .Where(f => !Hidden.Contains(f.Name) && f.Type != "object" && f.Type != "list")
            .Where(f => !(rec.Schema.Type == "subspecies" && f.Name == "species"))
            .Select(f => new FormField(f.Name, f.Type, f.Required, f.Note,
                f.Type == "refs" ? (rec.Fields.StrList(f.Name) is { Count: > 0 } items ? string.Join(", ", items) : null) : rec.Get(f.Name), f.Values,
                f.Type is "ref" or "refs"
                    ? data.Records.Values.Where(r => f.To.Any(p => r.Id.StartsWith(p)))
                        .OrderBy(r => r.Schema.Type == "attribute" ? 0 : 1).ThenBy(r => r.Get("category") == "language" ? 1 : 0).ThenBy(r => r.Name, StringComparer.OrdinalIgnoreCase)
                        .Select(r => new FormOption(r.Id, r.Name + (r.Schema.Type == "disposition" ? " (player picks)" : ""), r.Get("category"))).ToList()
                    : []))
            .ToList();
        return new RecordForm(rec.Id, rec.Schema.Type, rec.Schema.Label, rec.Name, rec.File, fields);
    }

    /// <summary>Sets one field (or takes an optional one out with an empty value). Returns the file's path under the root.</summary>
    public static string Set(string root, string id, string key, string? value)
    {
        var repo = SourceRepo.Load(root);
        if (!repo.Data.TryGet(id, out var rec)) throw new RecordEditException($"There's no record at {id}.");
        var spec = rec.Schema.Fields.FirstOrDefault(f => f.Name == key)
            ?? throw new RecordEditException($"A {rec.Schema.Type} has no field {key}.");
        if (Hidden.Contains(key) || spec.Type is "object" or "list")
            throw new RecordEditException($"{key} isn't edited here.");
        if (spec.Type == "refs")
        {
            var items = (Clean(value) ?? "").Split([',', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct().ToList();
            if (items.Count == 0 && spec.Required) throw new RecordEditException($"{Label(key)} needs at least one.");
            foreach (var item in items)
                if (!repo.Data.Records.ContainsKey(item) || !spec.To.Any(p => item.StartsWith(p)))
                    throw new RecordEditException($"{item} isn't a record {Label(key).ToLowerInvariant()} can list.");
            if (items.SequenceEqual(rec.Fields.StrList(key))) return rec.File;
            var listPath = Path.Combine(root, rec.File);
            var listLines = Read(listPath);
            SetLine(listLines, key, null, "refs", items);
            Write(listPath, listLines);
            return rec.File;
        }
        var v = Clean(value);
        if (v is null && spec.Required) throw new RecordEditException($"{Label(key)} can't be left empty.");
        if (v is not null && spec.Type == "markup") v = FixLinks(v);
        if (v is not null) Validate(repo.Data, spec, v);
        if (v == rec.Get(key)) return rec.File;   // unchanged: keep the line exactly as written
        var path = Path.Combine(root, rec.File);
        var lines = Read(path);
        SetLine(lines, key, v, spec.Type);
        Write(path, lines);
        return rec.File;
    }

    /// <summary>Makes a feature owned by a species, subspecies or class and lists it there. Returns its ID.</summary>
    public static string NewFeature(string root, string ownerId, string name, string? points, string? text)
    {
        var repo = SourceRepo.Load(root);
        if (!repo.Data.TryGet(ownerId, out var owner) || !owner.Schema.Fields.Any(f => f.Name == "features"))
            throw new RecordEditException($"{ownerId} can't hold features.");
        if (!repo.Data.Schemas.TryGetValue("feature", out var schema))
            throw new RecordEditException("This project has no feature schema (schemas/feature.yaml).");
        name = Clean(name) ?? throw new RecordEditException("A feature needs a name.");
        var pts = Clean(points) ?? "0";
        if (!int.TryParse(pts, out _)) throw new RecordEditException($"The value should be a whole number, not {pts}.");
        var desc = FixLinks(Clean(text) ?? "To write.");

        var slug = NotSlug().Replace(name.ToLowerInvariant(), "-").Trim('-');
        if (slug.Length == 0 || !char.IsAsciiLetterLower(slug[0])) slug = "feature-" + slug;
        var id = schema.Prefix + slug;
        for (int n = 2; repo.Data.Records.ContainsKey(id) || File.Exists(Path.Combine(root, schema.Folder, id[schema.Prefix.Length..] + ".yaml")); n++)
            id = $"{schema.Prefix}{slug}-{n}";

        var lines = new List<string> { "# Made in the editor's Records tab.", $"id: {id}" };
        SetLine(lines, "name", name, "string");
        SetLine(lines, "points", pts, "int");
        SetLine(lines, "belongs_to", ownerId, "ref");
        SetLine(lines, "text", desc, "markup");
        var full = Path.Combine(root, schema.Folder, id[schema.Prefix.Length..] + ".yaml");
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        Write(full, lines);

        var ownerPath = Path.Combine(root, owner.File);
        var ownerLines = Read(ownerPath);
        SetLine(ownerLines, "features", null, "refs", owner.Fields.StrList("features").Append(id).ToList());
        Write(ownerPath, ownerLines);
        return id;
    }

    /// <summary>Moves a feature to another record (a species' feature to its subspecies, say), updating both lists.</summary>
    public static void MoveFeature(string root, string featureId, string newOwnerId)
    {
        var repo = SourceRepo.Load(root);
        var feature = Feature(repo.Data, featureId);
        if (!repo.Data.TryGet(newOwnerId, out var to) || !to.Schema.Fields.Any(f => f.Name == "features"))
            throw new RecordEditException($"{newOwnerId} can't hold features.");
        var from = feature.Get("belongs_to");
        if (from == newOwnerId) return;
        if (from is not null && repo.Data.TryGet(from, out var old)) SetList(root, old, old.Fields.StrList("features").Where(x => x != featureId).ToList());
        SetList(root, to, to.Fields.StrList("features").Where(x => x != featureId).Append(featureId).ToList());
        var path = Path.Combine(root, feature.File);
        var lines = Read(path);
        SetLine(lines, "belongs_to", newOwnerId, "ref");
        Write(path, lines);
    }

    /// <summary>Moves a feature one place up or down in its owner's list (the order the book prints them in).</summary>
    public static void ReorderFeature(string root, string featureId, int by)
    {
        var repo = SourceRepo.Load(root);
        var feature = Feature(repo.Data, featureId);
        if (feature.Get("belongs_to") is not { } ownerId || !repo.Data.TryGet(ownerId, out var owner)) return;
        var list = owner.Fields.StrList("features");
        int at = list.IndexOf(featureId), to = at + Math.Sign(by);
        if (at < 0 || to < 0 || to >= list.Count) return;
        (list[at], list[to]) = (list[to], list[at]);
        SetList(root, owner, list);
    }

    /// <summary>Deletes a feature's file and takes it out of its owner's list.</summary>
    public static void DeleteFeature(string root, string featureId)
    {
        var repo = SourceRepo.Load(root);
        var feature = Feature(repo.Data, featureId);
        foreach (var owner in repo.Data.Records.Values.Where(r => r.Fields.StrList("features").Contains(featureId)))
            SetList(root, owner, owner.Fields.StrList("features").Where(x => x != featureId).ToList());
        File.Delete(Path.Combine(root, feature.File));
    }

    /// <summary>
    /// Makes a subspecies of a species, starting from its default subspecies' values (without its
    /// features). Returns its ID, subspecies.&lt;species&gt;-&lt;name&gt;.
    /// </summary>
    public static string NewSubspecies(string root, string speciesId, string name)
    {
        var repo = SourceRepo.Load(root);
        if (!repo.Data.TryGet(speciesId, out var species) || species.Schema.Type != "species")
            throw new RecordEditException($"There's no species at {speciesId}.");
        if (!repo.Data.TryGet("subspecies." + species.Slug, out var def))
            throw new RecordEditException($"{species.Name} has no default subspecies to start from.");
        name = Clean(name) ?? throw new RecordEditException("A subspecies needs a name.");
        var slug = species.Slug + "-" + NotSlug().Replace(name.ToLowerInvariant(), "-").Trim('-');
        var id = def.Schema.Prefix + slug;
        for (int n = 2; repo.Data.Records.ContainsKey(id); n++) id = $"{def.Schema.Prefix}{slug}-{n}";

        var lines = new List<string> { $"# Made in the editor's Records tab, starting from {def.Id}'s values.", $"id: {id}" };
        foreach (var f in def.Schema.Fields.Where(f => f.Name is not ("id" or "features")))
        {
            var v = f.Name switch { "name" => name, "summary" => "To write.", "description" => null, _ => def.Get(f.Name) };
            if (v is not null && f.Type is not ("object" or "list" or "refs")) SetLine(lines, f.Name, v, f.Type);
        }
        var full = Path.Combine(root, def.Schema.Folder, id[def.Schema.Prefix.Length..] + ".yaml");
        Write(full, lines);
        return id;
    }

    /// <summary>
    /// Makes a record of the same type as another (a new Origin or History), starting from that one's
    /// values, as a new subspecies starts from its default: its name is the one given, and its prose,
    /// questions and features start empty. Returns its ID.
    /// </summary>
    public static string NewLike(string root, string fromId, string name)
    {
        var repo = SourceRepo.Load(root);
        if (!repo.Data.TryGet(fromId, out var from)) throw new RecordEditException($"There's no record at {fromId}.");
        var schema = from.Schema;
        name = Clean(name) ?? throw new RecordEditException($"A new {schema.Label.TrimEnd('s').ToLowerInvariant()} needs a name.");
        var slug = NotSlug().Replace(name.ToLowerInvariant(), "-").Trim('-');
        if (slug.Length == 0) throw new RecordEditException("The name needs a letter or digit in it.");
        var id = schema.Prefix + slug;
        if (repo.Data.Records.ContainsKey(id) || File.Exists(Path.Combine(root, schema.Folder, slug + ".yaml")))
            throw new RecordEditException($"There's already a record at {id}.");

        var lines = new List<string> { $"# Made in the editor's Records tab, starting from {from.Id}'s values.", $"id: {id}" };
        foreach (var f in schema.Fields.Where(f => f.Name is not ("id" or "features" or "belongs_to") && f.Type is not ("object" or "list")))
        {
            if (f.Name == "name") { SetLine(lines, "name", name, f.Type); continue; }
            if (f.Name is "summary" or "description" or "questions" or "text")
            {
                if (f.Required) SetLine(lines, f.Name, "To write.", f.Type);
                continue;
            }
            if (f.Type == "refs") { var items = from.Fields.StrList(f.Name); if (items.Count > 0) SetLine(lines, f.Name, null, "refs", items); continue; }
            if (from.Get(f.Name) is { } v) SetLine(lines, f.Name, v, f.Type);
        }
        var full = Path.Combine(root, schema.Folder, slug + ".yaml");
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        Write(full, lines);
        return id;
    }

    /// <summary>Deletes a record that holds features (an Origin or a History), its features with it, and its own markup.</summary>
    public static void DeleteWithFeatures(string root, string id)
    {
        var repo = SourceRepo.Load(root);
        if (!repo.Data.TryGet(id, out var rec) || rec.Schema.Type is not ("origin" or "history"))
            throw new RecordEditException($"There's no Origin or History at {id}.");
        foreach (var fid in rec.Fields.StrList("features"))
            if (repo.Data.TryGet(fid, out var f) && f.Get("belongs_to") == id) File.Delete(Path.Combine(root, f.File));
        File.Delete(Path.Combine(root, rec.File));
    }

    /// <summary>
    /// The glossary's branches: record types whose records can carry a symbol (domains, skills,
    /// damage types...). Each is a namespace like damage., holding entries like damage.blunt.
    /// </summary>
    public static IEnumerable<Schema> Branches(DataStore data) =>
        data.Schemas.Values.Where(s => s.Fields.Any(f => f.Type == "symbol")).OrderBy(s => s.Label, StringComparer.Ordinal);

    [GeneratedRegex(@"^[a-z][a-z0-9-]*$")]
    private static partial Regex BranchName();

    /// <summary>
    /// Makes a new glossary branch: a schema (schemas/&lt;name&gt;.yaml) for entries with a name, an
    /// optional domain (whose color they then draw in), a symbol, colors, a style and glossary text,
    /// and its folder under data/. Returns the schema's path.
    /// </summary>
    public static string NewBranch(string root, string name, string? label)
    {
        var repo = SourceRepo.Load(root);
        name = (Clean(name) ?? throw new RecordEditException("A branch needs a name, like bonus.")).ToLowerInvariant().TrimEnd('.');
        if (!BranchName().IsMatch(name))
            throw new RecordEditException("A branch's name is lowercase letters, digits and hyphens, like bonus or damage-type.");
        if (repo.Data.Schemas.ContainsKey(name) || repo.Data.Schemas.Values.Any(s => s.Prefix == name + "."))
            throw new RecordEditException($"There's already a {name}. branch.");
        var shown = Clean(label) ?? char.ToUpperInvariant(name[0]) + name[1..].Replace('-', ' ') + (name.EndsWith('s') ? "es" : "s");
        var folder = "data/" + name + (name.EndsWith('s') ? "" : "s");
        var text = $"""
            {BranchMark}: entries linked from rules text as
            # @[{name}.something], so each rules word keeps one name.
            type: {name}
            prefix: {name}.
            folder: {folder}
            label: {Lines("label", shown, "string")[0]["label: ".Length..]}
            fields:
              id:
                type: id
                required: true
              name:
                type: string
                required: true
                note: As it reads in running text; a link that starts a sentence is capitalized for you.
              domain:
                type: ref
                to: domain.
                note: Optional. An entry that belongs to a domain draws in its color.
              symbol:
                type: symbol
                note: The SVG under symbols/ drawn before the name wherever it's linked.
              color:
                type: color
                note: Its own color; leave it out to use its domain's, or the text color.
              icon_color:
                type: color
              text_color:
                type: color
              style:
                type: preset
                note: The inline preset that formats the symbol (default domain).
              summary:
                type: text
                note: The glossary entry's text.

            """;
        var path = Path.Combine(repo.RulesetRoot, "schemas", name + ".yaml");   // a new type is part of the rules
        File.WriteAllText(path, text.Replace("\r\n", "\n"), new UTF8Encoding(false));
        Directory.CreateDirectory(Path.Combine(repo.RulesetRoot, folder));
        return Paths.Rel(root, path);
    }

    const string BranchMark = "# A glossary branch made in the editor's Records tab";

    /// <summary>True for a branch made in the Records tab (its schema opens with the tab's comment), which the tab may delete.</summary>
    public static bool MadeInEditor(string root, Schema schema) =>
        File.Exists(Path.Combine(root, schema.File)) && File.ReadAllText(Path.Combine(root, schema.File)).StartsWith(BranchMark);

    /// <summary>Changes a branch's heading in the glossary (its schema's label). Returns the schema's path.</summary>
    public static string SetBranchLabel(string root, string type, string label)
    {
        var repo = SourceRepo.Load(root);
        if (!repo.Data.Schemas.TryGetValue(type, out var schema)) throw new RecordEditException($"There's no {type} branch.");
        label = Clean(label) ?? throw new RecordEditException("A branch needs a heading.");
        var path = Path.Combine(root, schema.File);
        var lines = Read(path);
        SetLine(lines, "label", label, "string");
        Write(path, lines);
        return schema.File;
    }

    /// <summary>
    /// Deletes a branch made in the Records tab, once it has no entries: its schema, and its folder
    /// under data/ when that's empty. Branches that came with the project are kept.
    /// </summary>
    public static void DeleteBranch(string root, string type)
    {
        var repo = SourceRepo.Load(root);
        if (!repo.Data.Schemas.TryGetValue(type, out var schema)) throw new RecordEditException($"There's no {type} branch.");
        if (!MadeInEditor(root, schema))
            throw new RecordEditException($"{schema.Label} came with the project, so it isn't deleted here.");
        var count = repo.Data.OfType(type).Count();
        if (count > 0)
            throw new RecordEditException($"{schema.Label} still has {count} entr{(count == 1 ? "y" : "ies")}; delete {(count == 1 ? "it" : "them")} first.");
        File.Delete(Path.Combine(root, schema.File));
        var folder = Path.Combine(root, schema.Folder);
        if (Directory.Exists(folder) && !Directory.EnumerateFileSystemEntries(folder).Any()) Directory.Delete(folder);
    }

    /// <summary>
    /// Makes a glossary entry in a branch: its ID is the branch and the name (damage.blunt), and the
    /// values given fill its fields (every required one must be there). Returns its ID.
    /// </summary>
    public static string NewEntry(string root, string type, string name, IReadOnlyDictionary<string, string?>? values)
    {
        var repo = SourceRepo.Load(root);
        if (!repo.Data.Schemas.TryGetValue(type, out var schema)) throw new RecordEditException($"There's no {type} branch.");
        name = Clean(name) ?? throw new RecordEditException("An entry needs a name.");
        var slug = NotSlug().Replace(name.ToLowerInvariant(), "-").Trim('-');
        if (slug.Length == 0) throw new RecordEditException("The name needs a letter or digit in it.");
        var id = schema.Prefix + slug;
        if (repo.Data.Records.ContainsKey(id)) throw new RecordEditException($"There's already an entry at {id}.");
        var file = Path.Combine(root, schema.Folder, slug + ".yaml");
        if (File.Exists(file)) throw new RecordEditException($"{schema.Folder}/{slug}.yaml already exists.");

        var lines = new List<string> { "# Made in the editor's Records tab.", $"id: {id}" };
        foreach (var f in schema.Fields.Where(f => f.Name != "id" && f.Type is not ("object" or "list" or "refs")))
        {
            var v = f.Name == "name" ? name : Clean(values?.GetValueOrDefault(f.Name)) ?? f.Default;
            if (v is null)
            {
                if (f.Required) throw new RecordEditException($"A {schema.Type} needs its {f.Name.Replace('_', ' ')}.");
                continue;
            }
            if (f.Type == "markup") v = FixLinks(v);
            Validate(repo.Data, f, v);
            SetLine(lines, f.Name, v, f.Type);
        }
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        Write(file, lines);
        return id;
    }

    /// <summary>
    /// Deletes a glossary entry, but only when nothing links to it (no text, record or list names
    /// it), so no link is left pointing at nothing.
    /// </summary>
    public static void DeleteEntry(string root, string id)
    {
        var repo = SourceRepo.Load(root);
        if (!repo.Data.TryGet(id, out var rec) || !rec.Schema.Fields.Any(f => f.Type == "symbol"))
            throw new RecordEditException($"There's no glossary entry at {id}.");
        var pattern = new Regex(@"(?<![A-Za-z0-9.-])" + Regex.Escape(id) + @"(?![A-Za-z0-9-])");
        foreach (var full in new[] { Path.Combine(repo.RulesetRoot, "data"), Path.Combine(root, "data"), Path.Combine(root, "text") }.Distinct())
        {
            if (!Directory.Exists(full)) continue;
            foreach (var f in Directory.EnumerateFiles(full, "*", SearchOption.AllDirectories))
            {
                if (Path.GetFullPath(f) == Path.GetFullPath(Path.Combine(root, rec.File))) continue;
                if (pattern.IsMatch(File.ReadAllText(f)))
                    throw new RecordEditException($"{Paths.Rel(root, f)} still links to {id}; change that first.");
            }
        }
        foreach (var (alias, target) in repo.Data.Aliases)
            if (target == id) throw new RecordEditException($"The alias {alias} points at {id}; take it out first.");
        File.Delete(Path.Combine(root, rec.File));
    }

    static Record Feature(DataStore data, string id) =>
        data.TryGet(id, out var f) && f.Schema.Type == "feature" ? f : throw new RecordEditException($"There's no feature at {id}.");

    static void SetList(string root, Record owner, List<string> items)
    {
        var path = Path.Combine(root, owner.File);
        var lines = Read(path);
        SetLine(lines, "features", null, "refs", items);
        Write(path, lines);
    }

    static void Validate(DataStore data, FieldSpec spec, string v)
    {
        switch (spec.Type)
        {
            case "int" when !int.TryParse(v, out _):
                throw new RecordEditException($"{Label(spec.Name)} should be a whole number, not {v}.");
            case "choice" when !spec.Values.Contains(v):
                throw new RecordEditException($"{Label(spec.Name)} should be one of {string.Join(", ", spec.Values)}.");
            case "color" when !Regex.IsMatch(v, "^#(?:[0-9a-fA-F]{3}|[0-9a-fA-F]{6})$"):
                throw new RecordEditException($"{Label(spec.Name)} should be a color like #b0442c, not {v}.");
            case "ref" when !data.Records.ContainsKey(v) || !spec.To.Any(p => v.StartsWith(p)):
                throw new RecordEditException($"{v} isn't a record {Label(spec.Name).ToLowerInvariant()} can point at.");
        }
    }

    static string Label(string key) => key switch
    {
        "points" => "The value",
        "text" => "The description",
        _ => char.ToUpperInvariant(key[0]) + key[1..].Replace('_', ' '),
    };
    static string? Clean(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Replace("\r\n", "\n").Trim();

    static List<string> Read(string path) => File.ReadAllText(path).Replace("\r\n", "\n").TrimEnd('\n').Split('\n').ToList();
    static void Write(string path, List<string> lines) => File.WriteAllText(path, string.Join("\n", lines) + "\n", new UTF8Encoding(false));

    /// <summary>A value as YAML lines: plain when that reads the same, a literal block for several lines, else double-quoted.</summary>
    internal static List<string> Lines(string key, string? value, string type, List<string>? items = null)
    {
        if (type == "refs") return [$"{key}: [{string.Join(", ", items ?? [])}]"];
        var v = value!;
        // Descriptions and other long text read best as a block, written exactly as typed.
        bool block = v.Contains('\n') || (type is "text" or "markup" && v.Length > 60);
        if (block && !v.StartsWith(' '))
            return [$"{key}: |-", .. v.Split('\n').Select(l => l.TrimEnd().Length == 0 ? "" : "  " + l.TrimEnd())];
        bool plain = type is "int" || (PlainScalar().IsMatch(v) && !v.Contains(": ") && !v.Contains(" #") &&
                                        !YamlWords.Contains(v.ToLowerInvariant()) && !(type is "string" or "text" or "markup" && int.TryParse(v, out _)));
        return [$"{key}: {(plain ? v : JsonSerializer.Serialize(v, Quote))}"];
    }

    /// <summary>
    /// Replaces a top-level key's line (with a block value's indented lines), or adds it after the last
    /// top-level field, or takes it out when the value is null (and, for a list, empty).
    /// </summary>
    internal static void SetLine(List<string> lines, string key, string? value, string type, List<string>? items = null)
    {
        bool remove = type == "refs" ? items is null || items.Count == 0 : value is null;
        int at = lines.FindIndex(l => l.StartsWith(key + ":") && (l.Length == key.Length + 1 || l[key.Length + 1] == ' '));
        if (at >= 0)
        {
            int end = at + 1;
            while (end < lines.Count && (lines[end].StartsWith(' ') || lines[end].Length == 0 && end + 1 < lines.Count && lines[end + 1].StartsWith(' '))) end++;
            lines.RemoveRange(at, end - at);
            if (!remove) lines.InsertRange(at, Lines(key, value, type, items));
            return;
        }
        if (remove) return;
        int last = lines.Count - 1;
        while (last >= 0 && (lines[last].Length == 0 || lines[last].StartsWith('#'))) last--;
        lines.InsertRange(last + 1, Lines(key, value, type, items));
    }
}
