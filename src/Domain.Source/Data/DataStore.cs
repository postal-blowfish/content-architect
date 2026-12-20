namespace Domain.Source.Data;

public sealed class FieldSpec
{
    public required string Name { get; init; }
    public required string Type { get; init; }   // id, string, text, color, int, list
    public bool Required { get; init; }
}

/// <summary>A record type's schema, from schemas/&lt;type&gt;.yaml.</summary>
public sealed class Schema
{
    public required string Type { get; init; }
    public required string Prefix { get; init; }
    public required string Folder { get; init; }
    public required string File { get; init; }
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
    public string? Get(string field) => Fields.TryGetValue(field, out var v) ? v?.ToString() : null;
    public bool Has(string field) => Fields.ContainsKey(field);
}

/// <summary>Every schema and record in the repository, keyed by record ID.</summary>
public sealed class DataStore
{
    public Dictionary<string, Schema> Schemas { get; } = new();
    public Dictionary<string, Record> Records { get; } = new();

    public bool TryGet(string id, out Record record) => Records.TryGetValue(id, out record!);

    public static DataStore Load(string root, DiagnosticBag diags)
    {
        var store = new DataStore();
        var schemaDir = Path.Combine(root, "schemas");
        if (!Directory.Exists(schemaDir))
        {
            diags.Error("schemas/", 0, "No schemas folder.");
            return store;
        }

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
            var schema = new Schema { Type = type, Prefix = prefix, Folder = folder, File = rel };
            foreach (var (name, spec) in map.Map("fields") ?? new())
            {
                var s = spec as Dictionary<string, object?> ?? new();
                schema.Fields.Add(new FieldSpec
                {
                    Name = name,
                    Type = s.Str("type") ?? "string",
                    Required = string.Equals(s.Str("required"), "true", StringComparison.OrdinalIgnoreCase),
                });
            }
            store.Schemas[type] = schema;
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
        return store;
    }
}
