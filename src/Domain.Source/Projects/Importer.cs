using Domain.Source.Data;
using Domain.Source.Styling;

namespace Domain.Source.Projects;

/// <summary>One thing another project offers to bring in: a preset, a symbol, a record type, or its aliases.</summary>
/// <param name="Kind">preset, symbol, type or aliases.</param>
/// <param name="Exists">Whether this project already has one by that name.</param>
public sealed record ImportItem(string Kind, string Name, string Label, bool Exists, int Count = 0);

/// <summary>What to bring in. <paramref name="Replace"/> lets an import overwrite what this project already has by that name.</summary>
public sealed record ImportChoice(List<string>? Presets, List<string>? Symbols, List<string>? Types, bool Aliases, bool Replace);

/// <summary>
/// Brings presets, symbols, record types (rules: schemas and their records) and aliases in from
/// another Domain Source project. Nothing is taken out of either project; what this project
/// already has stays unless the import is told to replace it.
/// </summary>
public static class Importer
{
    static SourceRepo Source(string from)
    {
        var root = Paths.FindRoot(from.Trim().Trim('"'))
            ?? throw new ProjectException($"{from} isn't a Domain Source project (it has no theme.yaml and text/publication.yaml).");
        return SourceRepo.Load(root);
    }

    /// <summary>Everything the other project offers, with what this one already has marked.</summary>
    public static List<ImportItem> Scan(string from, string to)
    {
        var src = Source(from);
        var dst = SourceRepo.Load(to);
        if (Path.GetFullPath(src.Root) == Path.GetFullPath(dst.Root)) throw new ProjectException("That's this project.");
        var items = new List<ImportItem>();
        foreach (var p in src.Theme.Presets.Values.OrderBy(p => p.Name, StringComparer.Ordinal))
            items.Add(new("preset", p.Name, $"{p.Name} ({p.Kind})", dst.Theme.Presets.ContainsKey(p.Name)));
        foreach (var s in Symbols.AllFiles(src.RulesetRoot))
            items.Add(new("symbol", s, s, File.Exists(Path.Combine(Symbols.Dir(dst.RulesetRoot), s))));
        foreach (var schema in src.Data.Schemas.Values.OrderBy(s => s.Label, StringComparer.Ordinal))
            items.Add(new("type", schema.Type, schema.Label, dst.Data.Schemas.ContainsKey(schema.Type), src.Data.OfType(schema.Type).Count()));
        if (src.Data.Aliases.Count > 0)
            items.Add(new("aliases", "aliases", "Aliases", dst.Data.Aliases.Count > 0, src.Data.Aliases.Count));
        return items;
    }

    static IEnumerable<string> Strings(object? value) => value switch
    {
        string s => [s],
        IEnumerable<object?> list => list.SelectMany(Strings),
        Dictionary<string, object?> map => map.Values.SelectMany(Strings),
        _ => [],
    };

    /// <summary>Brings the chosen things in and returns a line for each thing done or skipped.</summary>
    public static List<string> Import(string from, string to, ImportChoice choice)
    {
        var src = Source(from);
        var dst = SourceRepo.Load(to);
        var done = new List<string>();
        // A file's place in the other project, mapped to the same place here: what's in its ruleset
        // folder lands in this project's ruleset folder, and the rest (fonts, a book's own records)
        // in this project's own folder.
        string Target(string from)
        {
            from = Path.GetFullPath(from);
            var rules = Path.GetFullPath(src.RulesetRoot) + Path.DirectorySeparatorChar;
            if (src.HasOwnRuleset && from.StartsWith(rules, StringComparison.Ordinal))
                return Path.Combine(dst.RulesetRoot, from[rules.Length..]);
            var rel = Path.GetRelativePath(src.Root, from);
            var top = rel.Split(Path.DirectorySeparatorChar, '/')[0];
            return !src.HasOwnRuleset && top is "data" or "schemas" or "symbols"
                ? Path.Combine(dst.RulesetRoot, rel)
                : Path.Combine(dst.Root, rel);
        }
        bool Copy(string rel)
        {
            var from = Path.Combine(src.Root, rel);
            var target = Target(from);
            if (File.Exists(target) && !choice.Replace) return false;
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(from, target, overwrite: true);
            return true;
        }

        // Presets, with any font family they name that this project lacks.
        if (choice.Presets is { Count: > 0 })
        {
            var text = File.ReadAllText(dst.ThemePath);
            foreach (var name in choice.Presets)
            {
                if (!src.Theme.Presets.TryGetValue(name, out var preset)) { done.Add($"There's no preset {name} there."); continue; }
                if (dst.Theme.Presets.TryGetValue(name, out var mine))
                {
                    if (!choice.Replace) { done.Add($"Kept this project's preset {name}."); continue; }
                    var props = preset.Props.ToDictionary(kv => kv.Key, kv => (string?)kv.Value);
                    foreach (var k in mine.Props.Keys.Where(k => !preset.Props.ContainsKey(k))) props[k] = null;
                    props.Remove("kind");
                    text = ThemeFile.SetProps(text, "presets", name, props);
                    done.Add($"Replaced preset {name}.");
                }
                else
                {
                    text = ThemeFile.AddItem(text, "presets", name, preset.Props);
                    done.Add($"Added preset {name}.");
                }
                if (preset.Get("font") is { } family && !dst.Theme.Fonts.ContainsKey(family) && src.Theme.Fonts.TryGetValue(family, out var font))
                {
                    text = ThemeFile.AddItem(text, "fonts", family, font.Props);
                    foreach (var key in new[] { "regular", "italic", "bold", "bold_italic" })
                        if (font.Get(key) is { Length: > 0 } file && File.Exists(Path.Combine(src.Root, "fonts", file)))
                            Copy(Path.Combine("fonts", file));
                    done.Add($"Added font {family}, which {name} uses.");
                }
            }
            File.WriteAllText(dst.ThemePath, text, new System.Text.UTF8Encoding(false));
        }

        // Record types: the schema and every record of it.
        var imported = new List<Record>();
        int symbolsCopied = 0;
        void Type(string type, string why)
        {
            if (!src.Data.Schemas.TryGetValue(type, out var schema)) { done.Add($"There's no record type {type} there."); return; }
            if (!dst.Data.Schemas.ContainsKey(type) || choice.Replace) Copy(schema.File);
            int added = 0, kept = 0;
            foreach (var rec in src.Data.OfType(type))
            {
                if (dst.Data.Records.ContainsKey(rec.Id) && !choice.Replace) { kept++; continue; }
                Copy(rec.File);
                imported.Add(rec);
                added++;
                // A record's own symbol comes along with it.
                if (rec.Get("symbol") is { Length: > 0 } svg)
                {
                    var rel = Path.GetRelativePath(src.Root, Path.Combine(Symbols.Dir(src.RulesetRoot), svg.Replace('/', Path.DirectorySeparatorChar)));
                    if (File.Exists(Path.Combine(src.Root, rel)) && !File.Exists(Target(Path.Combine(src.Root, rel)))) { Copy(rel); symbolsCopied++; }
                }
            }
            done.Add($"{schema.Label}{why}: {added} record(s) brought in" + (kept > 0 ? $", {kept} kept as this project has them" : "") + ".");
        }
        foreach (var type in choice.Types ?? []) Type(type, "");
        if (symbolsCopied > 0) done.Add($"Brought in {symbolsCopied} symbol(s) those records use.");
        // Records that point at records of a type this project still lacks: say which to bring too.
        var after = SourceRepo.Load(dst.Root).Data.Schemas.Keys.ToHashSet();
        var lacking = imported
            .SelectMany(r => r.Fields.Values.SelectMany(Strings))
            .Where(v => src.Data.Records.TryGetValue(v, out var target) && !after.Contains(target.Schema.Type))
            .Select(v => src.Data.Records[v].Schema.Label).Distinct().Order().ToList();
        if (lacking.Count > 0) done.Add($"Some of them refer to {string.Join(", ", lacking)}, which this project doesn't have yet; import those too.");

        // Symbols, with the glossary entries that use them.
        foreach (var file in choice.Symbols ?? [])
        {
            var rel = Path.GetRelativePath(src.Root, Path.Combine(Symbols.Dir(src.RulesetRoot), file.Replace('/', Path.DirectorySeparatorChar)));
            if (!File.Exists(Path.Combine(src.Root, rel))) { done.Add($"There's no symbol {file} there."); continue; }
            done.Add(Copy(rel) ? $"Added symbol {file}." : $"Kept this project's symbol {file}.");
            foreach (var rec in src.Data.Records.Values.Where(r => r.Get("symbol") == file && !(choice.Types ?? []).Contains(r.Schema.Type)))
            {
                if (!dst.Data.Schemas.ContainsKey(rec.Schema.Type) && !File.Exists(Target(Path.Combine(src.Root, rec.Schema.File)))) Copy(rec.Schema.File);
                if (Copy(rec.File)) done.Add($"Added {rec.Id}, the glossary entry for {file}.");
            }
        }

        if (choice.Aliases)
        {
            int n = 0;
            foreach (var (name, target) in src.Data.Aliases)
                if (!dst.Data.Aliases.ContainsKey(name) || choice.Replace) { Aliases.Set(dst.Root, name, target); n++; }
            done.Add($"Aliases: {n} brought in.");
        }
        return done;
    }
}
