using System.Text.RegularExpressions;
using Domain.Source.Data;
using Domain.Source.Prose;
using Domain.Source.Styling;

namespace Domain.Source.Checking;

public sealed class CheckResult
{
    public DiagnosticBag Diagnostics { get; } = new();
    /// <summary>Blocks the writer left without an ID; IdWriter can add them.</summary>
    public List<(Passage Passage, Block Block)> MissingIds { get; } = new();
}

/// <summary>
/// The check that runs before every build: records fit their schemas, IDs are unique,
/// every reference resolves, and every style named in the text exists in theme.yaml.
/// </summary>
public static partial class Checker
{
    [GeneratedRegex(@"^[a-z][a-z0-9-]*\.[a-z0-9][a-z0-9-]*$")]
    private static partial Regex IdShape();
    [GeneratedRegex(@"^#(?:[0-9a-fA-F]{3}|[0-9a-fA-F]{6})$")]
    private static partial Regex HexColor();
    // Provisional roll syntax until the checker calls Domain.Dice (Milestone 2):
    // dice and flat terms joined by + or -, optionally "| DEF" for the opposing value.
    [GeneratedRegex(@"^\s*(?:\d*d\d+|\d+|[A-Z]{2,4})(?:\s*[+-]\s*(?:\d*d\d+|\d+|[A-Z]{2,4}))*\s*(?:\|\s*[A-Z]{2,4}\s*)?$")]
    private static partial Regex RollShape();

    static readonly string[] EmbedKinds = ["card", "statblock", "table"];

    public static CheckResult Check(SourceRepo repo)
    {
        var result = new CheckResult();
        var d = result.Diagnostics;
        d.AddRange(repo.LoadDiagnostics);

        CheckRecords(repo, d);
        CheckTheme(repo, d);

        var index = new SourceIndex(repo);
        foreach (var (id, file, line, other) in index.Duplicates)
            d.Error(file, line, $"ID {id} is already used at {other}.");

        foreach (var passage in repo.Passages)
        {
            var expectedPrefix = passage.Chapter is null ? null : $"passage.{passage.Chapter.Id.Split('.').Last()}.";
            if (expectedPrefix is not null && passage.Id.Length > 0 && !passage.Id.StartsWith(expectedPrefix))
                d.Warn(passage.File, 2, $"Passage ID {passage.Id} doesn't start with {expectedPrefix}.");
            CheckBlocks(repo, index, passage, passage.Blocks, parent: null, result);
        }
        return result;
    }

    static void CheckRecords(SourceRepo repo, DiagnosticBag d)
    {
        foreach (var rec in repo.Data.Records.Values)
        {
            var s = rec.Schema;
            if (!IdShape().IsMatch(rec.Id))
                d.Error(rec.File, 0, $"ID {rec.Id} isn't of the form type.slug in lowercase.");
            if (!rec.Id.StartsWith(s.Prefix))
                d.Error(rec.File, 0, $"ID {rec.Id} should start with {s.Prefix} (schema {s.File}).");

            foreach (var f in s.Fields)
            {
                if (!rec.Fields.TryGetValue(f.Name, out var value) || value is null || value.ToString() == "")
                {
                    if (f.Required) d.Error(rec.File, 0, $"{rec.Id} is missing required field {f.Name}.");
                    continue;
                }
                var text = value.ToString()!;
                switch (f.Type)
                {
                    case "color" when !HexColor().IsMatch(text):
                        d.Error(rec.File, 0, $"{rec.Id}.{f.Name} should be a color like \"#b0442c\", not {text}.");
                        break;
                    case "int" when !int.TryParse(text, out _):
                        d.Error(rec.File, 0, $"{rec.Id}.{f.Name} should be a whole number, not {text}.");
                        break;
                    case "list" when value is not List<object?>:
                        d.Error(rec.File, 0, $"{rec.Id}.{f.Name} should be a list.");
                        break;
                    case "string" or "text" or "color" or "id" when value is not string:
                        d.Error(rec.File, 0, $"{rec.Id}.{f.Name} should be text.");
                        break;
                }
            }
            foreach (var key in rec.Fields.Keys)
                if (s.Fields.All(f => f.Name != key))
                    d.Warn(rec.File, 0, $"{rec.Id} has field {key}, which schema {s.File} doesn't list.");
        }
    }

    static void CheckTheme(SourceRepo repo, DiagnosticBag d)
    {
        var theme = repo.Theme;
        const string T = "theme.yaml";
        if (theme.Fonts.Count == 0)
            d.Error(T, 0, "No fonts: section, so no role has a font to use.");

        foreach (var f in theme.Fonts.Values)
        {
            if (f.Get("regular") is null) d.Error(T, 0, $"Font {f.Name} needs a regular file.");
            foreach (var key in new[] { "regular", "italic", "bold", "bold_italic" })
            {
                if (f.Get(key) is not { Length: > 0 } file) continue;
                var full = Path.GetFullPath(Path.Combine(repo.Root, "fonts", file));
                if (!full.StartsWith(Path.GetFullPath(Path.Combine(repo.Root, "fonts"))) || !File.Exists(full))
                    d.Error(T, 0, $"Font {f.Name} {key}: fonts/{file} doesn't exist.");
                else if (!StyleCatalog.FontExtensions.Contains(Path.GetExtension(full).ToLowerInvariant()))
                    d.Error(T, 0, $"Font {f.Name} {key}: fonts/{file} isn't a .ttf, .otf, .woff or .woff2 file.");
            }
            if (!StyleCatalog.Fallbacks.Contains(f.Fallback))
                d.Error(T, 0, $"Font {f.Name} fallback should be one of {string.Join(", ", StyleCatalog.Fallbacks)}.");
            WarnUnknown(f.Props.Keys, StyleCatalog.Font, $"Font {f.Name}", d);
        }

        foreach (var role in Theme.RoleNames)
            if (!theme.Roles.ContainsKey(role)) d.Error(T, 0, $"Role {role} is missing.");
        foreach (var r in theme.Roles.Values)
        {
            if (!Theme.RoleNames.Contains(r.Name))
                d.Warn(T, 0, $"Role {r.Name} isn't one of the five roles ({string.Join(", ", Theme.RoleNames)}); only presets can use it.");
            if (r.Get("font") is not { } font) d.Error(T, 0, $"Role {r.Name} has no font.");
            else if (theme.Fonts.Count > 0 && !theme.Fonts.ContainsKey(font))
                d.Error(T, 0, $"Role {r.Name} uses font {font}, which isn't in fonts.");
            WarnUnknown(r.Props.Keys, StyleCatalog.Role, $"Role {r.Name}", d);
            foreach (var (k, v) in r.Props)
                if (!Theme.IsSafeValue(v))
                    d.Error(T, 0, $"Role {r.Name}.{k} holds a character CSS can't take (; {{ }} < > or a quote).");
        }

        foreach (var p in theme.Presets.Values)
        {
            if (!Theme.PresetName().IsMatch(p.Name))
                d.Error(T, 0, $"Preset name {p.Name} should be lowercase letters, digits and hyphens.");
            if (p.Kind == PresetKinds.Inline && !Theme.BuiltInPresets.ContainsKey(p.Name))
                d.Warn(T, 0, $"Preset {p.Name} is inline, but only the built-in inline presets (dropword, domain) are drawn.");
            if (p.Get("font") is { } pf && !theme.Fonts.ContainsKey(pf))
                d.Error(T, 0, $"Preset {p.Name} uses font {pf}, which isn't in fonts.");
            WarnUnknown(p.Props.Keys.Where(k => k != "kind"), StyleCatalog.Preset, $"Preset {p.Name}", d);
            if (!PresetKinds.All.Contains(p.Kind))
                d.Error("theme.yaml", 0, $"Preset {p.Name} needs kind: one of {string.Join(", ", PresetKinds.All)}.");
            if (p.Get("role") is { } role && !theme.Roles.ContainsKey(role))
                d.Error("theme.yaml", 0, $"Preset {p.Name} names role {role}, which isn't in roles.");
            if (p.Get("placement") is { } pl && !PresetKinds.Placements.Contains(pl))
                d.Error("theme.yaml", 0, $"Preset {p.Name} placement should be one of {string.Join(", ", PresetKinds.Placements)}.");
            foreach (var (k, v) in p.Props)
                if (!Theme.IsSafeValue(v))
                    d.Error("theme.yaml", 0, $"Preset {p.Name}.{k} holds a character CSS can't take (; {{ }} < > or a quote).");
        }
        foreach (var needed in new[] { "dropword", "domain" })
            if (!theme.Presets.ContainsKey(needed))
                d.Warn("theme.yaml", 0, $"No {needed} preset; the renderer falls back to plain text for it.");
    }

    static void WarnUnknown(IEnumerable<string> keys, PropertySpec[] catalog, string what, DiagnosticBag d)
    {
        foreach (var key in keys)
            if (catalog.All(s => s.Key != key))
                d.Warn("theme.yaml", 0, $"{what} has property {key}, which the renderer doesn't use.");
    }

    static void CheckBlocks(SourceRepo repo, SourceIndex index, Passage passage, List<Block> blocks, Container? parent, CheckResult result)
    {
        var d = result.Diagnostics;
        var theme = repo.Theme;
        var parentKind = parent is null ? null : theme.Presets.GetValueOrDefault(parent.Name)?.Kind;

        foreach (var block in blocks)
        {
            if (block.HasId && block.Id is null) result.MissingIds.Add((passage, block));

            if (parentKind == PresetKinds.Table && block is not (Container or Comment))
                d.Error(passage.File, block.Line, $"A '{parent!.Name}' table holds only cells (::: cell); found other text.");

            switch (block)
            {
                case Heading h:
                    CheckInlines(index, passage, h.Line, h.Inlines, d);
                    break;
                case Paragraph p:
                    if (p.Style is not null)
                    {
                        if (!theme.Presets.TryGetValue(p.Style, out var preset))
                            d.Error(passage.File, p.Line, $"Style [{p.Style}] isn't a preset in theme.yaml.");
                        else if (preset.Kind != PresetKinds.Paragraph)
                            d.Error(passage.File, p.Line, $"[{p.Style}] is a {preset.Kind} preset, not a paragraph style.");
                    }
                    CheckInlines(index, passage, p.Line, p.Inlines, d);
                    break;
                case ListBlock l:
                    foreach (var item in l.Items) CheckInlines(index, passage, l.Line, item, d);
                    break;
                case Embed e:
                    if (!EmbedKinds.Contains(e.Kind))
                        d.Error(passage.File, e.Line, $"@@{e.Kind} isn't a block embed (card, statblock, table).");
                    if (index.Resolve(e.Target)?.Record is null)
                        d.Error(passage.File, e.Line, $"@@{e.Kind}[{e.Target}] doesn't name a record.");
                    else
                        d.Warn(passage.File, e.Line, $"@@{e.Kind} embeds are drawn from Milestone 2 on; shown as a placeholder for now.");
                    break;
                case Container c:
                    if (!theme.Presets.TryGetValue(c.Name, out var cp))
                        d.Error(passage.File, c.Line, $"Container '{c.Name}' isn't a preset in theme.yaml.");
                    else if (cp.Kind is not (PresetKinds.Container or PresetKinds.Table))
                        d.Error(passage.File, c.Line, $"'{c.Name}' is a {cp.Kind} preset, not a container.");
                    else if (cp.Kind == PresetKinds.Container && c.Name == "cell" && parentKind != PresetKinds.Table)
                        d.Error(passage.File, c.Line, "A cell belongs inside a table container.");
                    if (c.Children.Count == 0)
                        d.Warn(passage.File, c.Line, $"Container '{c.Name}' is empty.");
                    CheckBlocks(repo, index, passage, c.Children, c, result);
                    break;
            }
        }
    }

    static void CheckInlines(SourceIndex index, Passage passage, int line, IEnumerable<Inline> inlines, DiagnosticBag d)
    {
        foreach (var x in InlineParser.Descendants(inlines))
        {
            switch (x)
            {
                case RefLink r when index.Resolve(r.Target) is null:
                    d.Error(passage.File, line, $"@[{r.Target}] doesn't resolve to a record, chapter, passage or heading.");
                    break;
                case ValueRef v:
                    var (rec, field) = index.ResolveValue(v.Path);
                    if (rec is null)
                        d.Error(passage.File, line, $"{{{v.Path}}} doesn't start with a record ID.");
                    else if (!rec.Has(field!))
                        d.Error(passage.File, line, $"{{{v.Path}}}: {rec.Id} has no field {field}.");
                    break;
                case RollRef roll:
                    if (index.Resolve(roll.Source)?.Record is { } rr)
                    {
                        if (rr.Get("roll") is not { } expr)
                            d.Error(passage.File, line, $"{{roll:{roll.Source}}}: {rr.Id} has no roll field.");
                        else if (!RollShape().IsMatch(expr))
                            d.Error(passage.File, line, $"{rr.Id}.roll '{expr}' isn't a roll expression.");
                    }
                    else if (!RollShape().IsMatch(roll.Source))
                    {
                        d.Error(passage.File, line, $"{{roll:{roll.Source}}} is neither a record with a roll nor a roll expression.");
                    }
                    break;
            }
        }
    }
}
