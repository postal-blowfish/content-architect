namespace Domain.Source.Data;

/// <summary>One field in a schema. Objects carry their own fields, so specs nest.</summary>
public sealed class FieldSpec
{
    /// <summary>The field types a schema may use.</summary>
    public static readonly string[] Types =
        ["id", "string", "text", "markup", "color", "int", "roll", "list", "ref", "refs", "choice", "object", "symbol", "preset"];

    public required string Name { get; init; }
    public required string Type { get; init; }
    public bool Required { get; init; }
    /// <summary>ref and refs: the ID prefixes a reference may point at, like "feature.".</summary>
    public List<string> To { get; } = new();
    /// <summary>choice: the allowed values.</summary>
    public List<string> Values { get; } = new();
    /// <summary>object: the fields inside it.</summary>
    public List<FieldSpec> Fields { get; } = new();
    /// <summary>
    /// ref only: every record the field can point at needs one record of this type pointing back
    /// with the same slug (subspecies.stoneborn for species.stoneborn).
    /// </summary>
    public bool DefaultPerTarget { get; init; }
    /// <summary>
    /// refs only: the player picks one of the records listed (an Origin's two attributes), so an
    /// entry reads them joined with "or" (Physique or Talent) rather than commas.
    /// </summary>
    public bool PickOne { get; init; }
    /// <summary>
    /// ref only: a link to a record with this field set opens the record it names instead (Matt,
    /// 2026-12-30: a skill's rank perk opens the skill's own entry, so the ranks need no entries).
    /// The link keeps its own words.
    /// </summary>
    public bool Opens { get; init; }
    /// <summary>
    /// The value a new entry made in the editor starts with when none is given (Matt, 2026-12-30:
    /// an action's movement cost starts at 0 and its type at a free action).
    /// </summary>
    public string? Default { get; init; }
    public string? Note { get; init; }

    internal static List<FieldSpec> ParseAll(Dictionary<string, object?>? fields, string file, string path, DiagnosticBag diags)
    {
        var list = new List<FieldSpec>();
        foreach (var (name, spec) in fields ?? new())
        {
            var s = spec as Dictionary<string, object?> ?? new();
            var type = s.Str("type") ?? "string";
            if (!Types.Contains(type))
                diags.Error(file, 0, $"Field {path}{name} has type {type}, which isn't one of {string.Join(", ", Types)}.");
            var f = new FieldSpec
            {
                Name = name,
                Type = type,
                Required = IsTrue(s.Str("required")),
                DefaultPerTarget = IsTrue(s.Str("default_per_target")),
                PickOne = IsTrue(s.Str("pick_one")),
                Opens = IsTrue(s.Str("opens")),
                Default = s.Str("default"),
                Note = s.Str("note"),
            };
            if (s.Str("to") is { } one) f.To.Add(one);
            else f.To.AddRange(s.StrList("to"));
            f.Values.AddRange(s.StrList("values"));
            f.Fields.AddRange(ParseAll(s.Map("fields"), file, $"{path}{name}.", diags));

            if (type is "ref" or "refs" && f.To.Count == 0)
                diags.Error(file, 0, $"Field {path}{name} is a {type}, so it needs to: with the ID prefix it points at.");
            if (type == "choice" && f.Values.Count == 0)
                diags.Error(file, 0, $"Field {path}{name} is a choice, so it needs values: with the allowed values.");
            if (type == "object" && f.Fields.Count == 0)
                diags.Error(file, 0, $"Field {path}{name} is an object, so it needs fields: of its own.");
            if (f.DefaultPerTarget && type != "ref")
                diags.Error(file, 0, $"Field {path}{name}: default_per_target only works on a ref.");
            if (f.PickOne && type != "refs")
                diags.Error(file, 0, $"Field {path}{name}: pick_one only works on a refs list.");
            if (f.Opens && type != "ref")
                diags.Error(file, 0, $"Field {path}{name}: opens only works on a ref.");
            if (f.Default is { } d && (type == "int" && !int.TryParse(d, out _) || type == "choice" && !f.Values.Contains(d)))
                diags.Error(file, 0, $"Field {path}{name}: its default {d} doesn't fit a {type}.");
            list.Add(f);
        }
        return list;
    }

    static bool IsTrue(string? s) => string.Equals(s, "true", StringComparison.OrdinalIgnoreCase);
}

/// <summary>A record type's schema, from schemas/&lt;type&gt;.yaml.</summary>
public sealed class Schema
{
    public required string Type { get; init; }
    public required string Prefix { get; init; }
    public required string Folder { get; init; }
    public required string File { get; init; }
    /// <summary>The heading over this type's entries in the glossary ("Outcomes"), from the schema's label.</summary>
    public required string Label { get; init; }
    public List<FieldSpec> Fields { get; } = new();
}

/// <summary>One data record: one YAML file under the schema's folder.</summary>
public sealed class Record
{
    public required string Id { get; init; }
    public required Schema Schema { get; init; }
    public required string File { get; init; }
    public required Dictionary<string, object?> Fields { get; init; }

    public string Name => Fields.Str("name") ?? Id;
    /// <summary>The part of the ID after the type prefix: "stoneborn" in species.stoneborn.</summary>
    public string Slug => Id[(Id.IndexOf('.') + 1)..];
    public string? Get(string field) => Fields.TryGetValue(field, out var v) ? v?.ToString() : null;
    public bool Has(string field) => Fields.ContainsKey(field);
}

/// <summary>Every schema and record in the repository, keyed by record ID.</summary>
public sealed class DataStore
{
    public Dictionary<string, Schema> Schemas { get; } = new();
    public Dictionary<string, Record> Records { get; } = new();
    /// <summary>Shorthand names and the addresses they stand for, from data/aliases.yaml.</summary>
    public Dictionary<string, string> Aliases { get; private set; } = new();

    public bool TryGet(string id, out Record record) => Records.TryGetValue(id, out record!);

    /// <summary>
    /// The record a link to <paramref name="rec"/> opens: the one its opens field names (a rank
    /// perk's skill), or the record itself.
    /// </summary>
    public Record Opened(Record rec)
    {
        foreach (var f in rec.Schema.Fields.Where(f => f.Opens))
            if (rec.Get(f.Name) is { Length: > 0 } id && Records.TryGetValue(id, out var target)) return target;
        return rec;
    }

    /// <summary>Every record of one type, in ID order.</summary>
    public IEnumerable<Record> OfType(string type) =>
        Records.Values.Where(r => r.Schema.Type == type).OrderBy(r => r.Id, StringComparer.Ordinal);

    /// <summary>Loads a single-folder project, whose rules live in its own folder.</summary>
    public static DataStore Load(string root, DiagnosticBag diags) => Load(root, root, diags);

    /// <summary>
    /// Loads the schemas and records of a book and its ruleset: the ruleset's schemas/ first, then
    /// the book's own (its product record). File names and schema folders are kept relative to the
    /// book's folder (a ruleset beside it reads ../domain-ruleset/data/...), so a record's file is
    /// always Path.Combine(root, record.File).
    /// </summary>
    public static DataStore Load(string root, string rulesetRoot, DiagnosticBag diags)
    {
        var store = new DataStore();
        var homes = new List<string> { rulesetRoot };
        if (!string.Equals(Path.GetFullPath(rulesetRoot), Path.GetFullPath(root), StringComparison.Ordinal)) homes.Add(root);
        if (!homes.Any(h => Directory.Exists(Path.Combine(h, "schemas"))))
        {
            diags.Error("schemas/", 0, "No schemas folder.");
            return store;
        }

        foreach (var home in homes)
        {
            var schemaDir = Path.Combine(home, "schemas");
            if (!Directory.Exists(schemaDir)) continue;
            foreach (var path in Directory.GetFiles(schemaDir, "*.yaml").Order())
            {
                var rel = Paths.Rel(root, path);
                var map = Yaml.TryLoadFile(path, rel, diags);
                if (map is null) continue;
                var type = map.Str("type");
                var prefix = map.Str("prefix");
                var folder = map.Str("folder");
                if (type is null || prefix is null || folder is null)
                {
                    diags.Error(rel, 0, "A schema needs type, prefix and folder.");
                    continue;
                }
                if (store.Schemas.TryGetValue(type, out var twin))
                {
                    diags.Error(rel, 0, $"Schema {type} is also in {twin.File}; a type lives in one place.");
                    continue;
                }
                var label = map.Str("label") ?? char.ToUpperInvariant(type[0]) + type[1..] + (type.EndsWith('s') ? "es" : "s");
                var schema = new Schema { Type = type, Prefix = prefix, Folder = Paths.Rel(root, Path.Combine(home, folder)), File = rel, Label = label };
                schema.Fields.AddRange(FieldSpec.ParseAll(map.Map("fields"), rel, "", diags));
                store.Schemas[type] = schema;
            }
        }

        foreach (var schema in store.Schemas.Values)
        {
            var dir = Path.Combine(root, schema.Folder);
            if (!Directory.Exists(dir)) continue;
            foreach (var path in Directory.GetFiles(dir, "*.yaml").Order())
            {
                var rel = Paths.Rel(root, path);
                var map = Yaml.TryLoadFile(path, rel, diags);
                if (map is null) continue;
                var id = map.Str("id");
                if (id is null)
                {
                    diags.Error(rel, 0, "Record has no id.");
                    continue;
                }
                if (store.Records.TryGetValue(id, out var existing))
                {
                    diags.Error(rel, 0, $"Duplicate record ID {id} (also in {existing.File}).");
                    continue;
                }
                store.Records[id] = new Record { Id = id, Schema = schema, File = rel, Fields = map };
            }
        }
        store.Aliases = Data.Aliases.Load(rulesetRoot, diags);
        return store;
    }
}
