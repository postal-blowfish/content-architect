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
    /// <summary>Blocks in a chapter's paragraphs.txt that no section or sidebar lists; check without --no-fix places them.</summary>
    public List<(Chapter Chapter, Block Block)> Unplaced { get; } = new();
    /// <summary>Files that write an alias (@[body]); check without --no-fix writes the full address.</summary>
    public List<(string File, int Uses)> AliasUses { get; } = new();
    /// <summary>Chapter openers whose opening word isn't written in yet; the editor writes {dropword:Word} when the section opens, or with Check and tidy.</summary>
    public List<(Passage Passage, Paragraph Paragraph, string Word)> MissingDropWords { get; } = new();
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
    // Provisional roll syntax (Domain.Dice isn't linked; Matt isn't sure Domain Source needs dice, 2026-12-22):
    // dice and flat terms joined by + or -, optionally "| DEF" for the opposing value.
    [GeneratedRegex(@"^\s*(?:\d*d\d+|\d+|[A-Z]{2,4})(?:\s*[+-]\s*(?:\d*d\d+|\d+|[A-Z]{2,4}))*\s*(?:\|\s*[A-Z]{2,4}\s*)?$")]
    private static partial Regex RollShape();

    static readonly string[] EmbedKinds = ["card", "statblock", "table", "entry"];
    /// <summary>Where a printed page breaks (Matt, 2026-12-27: "explicit page breaks"): a new page, a new column, or the next left or right page.</summary>
    public static readonly string[] Breaks = ["page", "column", "left", "right"];

    public static CheckResult Check(SourceRepo repo)
    {
        var result = new CheckResult();
        var d = result.Diagnostics;
        d.AddRange(repo.LoadDiagnostics);

        var index = new SourceIndex(repo);
        CheckRecords(repo, index, d);
        CheckSymbolFiles(repo, d);
        CheckAliases(repo, index, result);
        CheckFeatures(repo, d);
        CheckScores(repo, d);
        CheckDerived(repo, d);
        CheckTheme(repo, d);
        CheckFormats(repo, d);
        if (repo.Theme.Presets.ContainsKey("dropword"))
            foreach (var (passage, para) in Rendering.HtmlRenderer.Openers(repo.Book))
                if (Rendering.HtmlRenderer.OpeningWord(para.Inlines) is { } word)
                {
                    result.MissingDropWords.Add((passage, para, word));
                    d.Info(passage.File, para.Line, $"The chapter opens with {word}, drawn as its opening; the editor writes it in as {{dropword:{word}}} when its section opens.");
                }

        CheckOpeningArt(repo, d);

        foreach (var (id, file, line, other) in index.Duplicates)
            d.Error(file, line, $"ID {id} is already used at {other}.");

        foreach (var passage in repo.Passages)
        {
            var expectedPrefix = passage.Chapter is null || passage.IsSection ? null : $"passage.{passage.Chapter.Id.Split('.').Last()}.";
            if (expectedPrefix is not null && passage.Id.Length > 0 && !passage.Id.StartsWith(expectedPrefix))
                d.Warn(passage.File, 2, $"Passage ID {passage.Id} doesn't start with {expectedPrefix}.");
            CheckBlocks(repo, index, passage, passage.Blocks, parent: null, result);
        }

        // Blocks in a chapter's paragraphs.txt that no section lists: not built until one does.
        foreach (var chapter in repo.Book.All.Where(c => c.Loose is { Blocks.Count: > 0 }))
        {
            var loose = chapter.Loose!;
            CheckBlocks(repo, index, loose, loose.Blocks, parent: null, result);
            foreach (var b in loose.Blocks)
            {
                result.Unplaced.Add((chapter, b));
                d.Warn(loose.File, b.Line, (b.Id is null ? "A new block" : b.Id) +
                       " isn't in any section, so it isn't built; check places it in the section of the block before it.");
            }
        }
        return result;
    }

    static void CheckRecords(SourceRepo repo, SourceIndex index, DiagnosticBag d)
    {
        foreach (var rec in repo.Data.Records.Values)
        {
            var s = rec.Schema;
            if (!IdShape().IsMatch(rec.Id))
                d.Error(rec.File, 0, $"ID {rec.Id} isn't of the form type.slug in lowercase.");
            if (!rec.Id.StartsWith(s.Prefix))
                d.Error(rec.File, 0, $"ID {rec.Id} should start with {s.Prefix} (schema {s.File}).");
            CheckFields(repo, index, rec, s.Fields, rec.Fields, $"{rec.Id}.", s.File, d);
        }

        // default_per_target: every record a field can point at has one record here with its slug,
        // pointing back (every species has its default subspecies).
        foreach (var schema in repo.Data.Schemas.Values)
            foreach (var f in schema.Fields.Where(f => f.DefaultPerTarget))
                foreach (var target in repo.Data.Records.Values.Where(r => f.To.Any(p => r.Id.StartsWith(p))))
                {
                    var expected = schema.Prefix + target.Slug;
                    if (!repo.Data.TryGet(expected, out var def))
                        d.Error(target.File, 0, $"{target.Id} has no default {schema.Type}: add {expected} to {schema.Folder}/.");
                    else if (def.Get(f.Name) != target.Id)
                        d.Error(def.File, 0, $"{expected} is {target.Id}'s default {schema.Type}, so its {f.Name} should be {target.Id}.");
                }
    }

    /// <summary>
    /// Features and powers agree with the records that list them, and a species with features keeps at least
    /// one in the species itself. The budget's sum is checked with the scores (CheckScores).
    /// </summary>
    static void CheckFeatures(SourceRepo repo, DiagnosticBag d)
    {
        var data = repo.Data;
        var listed = new Dictionary<string, Record>();
        foreach (var owner in data.Records.Values.Where(r => r.Has("features")))
            foreach (var id in owner.Fields.StrList("features"))
            {
                if (!data.TryGet(id, out var feature) || feature.Schema.Type != "feature") continue;
                if (listed.TryGetValue(id, out var other))
                    d.Error(owner.File, 0, $"{owner.Id} lists {id}, which {other.Id} lists too; a feature belongs to one record.");
                listed[id] = owner;
                if (feature.Get("belongs_to") != owner.Id)
                    d.Error(owner.File, 0, $"{owner.Id} lists {id}, but {id}.belongs_to is {feature.Get("belongs_to") ?? "empty"}.");
            }
        foreach (var feature in data.OfType("feature"))
            if (!listed.ContainsKey(feature.Id))
                d.Warn(feature.File, 0, $"{feature.Id} belongs to {feature.Get("belongs_to")}, which doesn't list it in features.");

        foreach (var power in data.OfType("power"))
            if (power.Get("class") is { } cls && data.TryGet(cls, out var c) && !c.Fields.StrList("powers").Contains(power.Id))
                d.Error(power.File, 0, $"{power.Id} names {cls} as its class, but {cls}.powers doesn't list it.");
        foreach (var c in data.OfType("class"))
            foreach (var id in c.Fields.StrList("powers"))
                if (data.TryGet(id, out var power) && power.Get("class") != c.Id)
                    d.Error(c.File, 0, $"{c.Id} lists {id}, but {id}.class is {power.Get("class") ?? "empty"}.");

        foreach (var species in data.OfType("species"))
        {
            var subs = data.OfType("subspecies").Where(s => s.Get("species") == species.Id);
            bool any = species.Fields.StrList("features").Count > 0 || subs.Any(s => s.Fields.StrList("features").Count > 0);
            if (any && species.Fields.StrList("features").Count == 0)
                d.Error(species.File, 0, $"{species.Id} has features only in its subspecies; at least one belongs in the species itself.");
        }
    }

    /// <summary>
    /// Every subspecies scored on its species and its own stub (Milestone 4): a pool under the minimum
    /// is an error; a total off the target by more than the tolerance, or one feature worth more than
    /// the warning line, is a warning. Scores are a guide, so the rest is information.
    /// </summary>
    static void CheckScores(SourceRepo repo, DiagnosticBag d)
    {
        var data = repo.Data;
        if (!data.OfType("subspecies").Any() && !BackgroundScorer.Types.Any(t => data.OfType(t).Any())) return;
        var rates = Valuation.Load(data, out var problem);
        if (rates is null)
        {
            d.Warn(Valuation.RecordOf(data)?.File ?? "data/valuations/", 0, problem!);
            return;
        }
        foreach (var card in Scorer.All(data, rates))
        {
            var file = data.Records[card.Subspecies].File;
            foreach (var p in card.Problems.Where(p => p.InCheck))
            {
                var message = $"{card.Name} ({card.Subspecies}): {p.Message}";
                if (p.Severity == "error") d.Error(file, 0, message);
                else if (p.Severity == "warning") d.Warn(file, 0, message);
                else d.Info(file, 0, message);
            }
        }
        // Origins and Histories, each against its own budget (Matt, 2026-12-27).
        if (rates.BackgroundProblem is { } bp) d.Warn(Valuation.RecordOf(data)?.File ?? "data/valuations/", 0, bp);
        foreach (var t in BackgroundScorer.Types.Where(t => data.OfType(t).Any()))
            if ((t == "origin" ? (object?)rates.Origin : rates.History) is null)
                d.Warn(Valuation.RecordOf(data)?.File ?? "data/valuations/", 0, $"The valuation has no {t} rates, so the {data.Schemas[t].Label} aren't scored.");
        foreach (var card in BackgroundScorer.All(data, rates))
        {
            var file = data.Records[card.Id].File;
            foreach (var p in card.Problems.Where(p => p.Severity != "info"))
            {
                var message = $"{card.Name} ({card.Id}): {p.Message}";
                if (p.Severity == "error") d.Error(file, 0, message);
                else d.Warn(file, 0, message);
            }
        }
    }

    /// <summary>What the derived values (resilience and restoration focus) still wait on, and symbols still without glossary text.</summary>
    static void CheckDerived(SourceRepo repo, DiagnosticBag d)
    {
        foreach (var rec in repo.Data.Records.Values.Where(r => r.Has("symbol") && r.Get("summary") is null && r.Schema.Fields.Any(f => f.Name == "summary")))
            d.Info(rec.File, 0, $"{rec.Id} has no summary yet, so its glossary entry has no text.");
        foreach (var dom in repo.Data.OfType("domain"))
            foreach (var (field, focus) in new[] { ("life_pool", "resilience"), ("energy_pool", "restoration") })
                if (dom.Get(field) is null)
                    d.Info(dom.File, 0, $"{dom.Id} has no {field} yet, so {focus} focus can't be worked out for its attributes.");
    }

    /// <summary>Checks one level of a record (the record itself, or an object field inside it).</summary>
    static void CheckFields(SourceRepo repo, SourceIndex index, Record rec, List<FieldSpec> specs,
                            Dictionary<string, object?> values, string path, string schemaFile, DiagnosticBag d)
    {
        foreach (var f in specs)
        {
            var at = path + f.Name;
            if (!values.TryGetValue(f.Name, out var value) || value is null || value.ToString() == "")
            {
                if (f.Required) d.Error(rec.File, 0, $"{rec.Id} is missing required field {at[(rec.Id.Length + 1)..]}.");
                continue;
            }
            var text = value as string;
            switch (f.Type)
            {
                case "list" or "refs" when value is not List<object?>:
                    d.Error(rec.File, 0, $"{at} should be a list.");
                    break;
                case "object" when value is not Dictionary<string, object?>:
                    d.Error(rec.File, 0, $"{at} should hold fields of its own ({string.Join(", ", f.Fields.Select(x => x.Name))}).");
                    break;
                case "object":
                    CheckFields(repo, index, rec, f.Fields, (Dictionary<string, object?>)value, at + ".", schemaFile, d);
                    break;
                case "int" when !int.TryParse(value.ToString(), out _):
                    d.Error(rec.File, 0, $"{at} should be a whole number, not {value}.");
                    break;
                case "string" or "text" or "markup" or "color" or "id" or "roll" or "ref" or "choice" or "symbol" or "preset" when text is null:
                    d.Error(rec.File, 0, $"{at} should be text.");
                    break;
                case "color" when !HexColor().IsMatch(text!):
                    d.Error(rec.File, 0, $"{at} should be a color like \"#b0442c\", not {text}.");
                    break;
                case "roll" when !RollShape().IsMatch(text!):
                    d.Error(rec.File, 0, $"{at} '{text}' isn't a roll expression.");
                    break;
                case "choice" when !f.Values.Contains(text!):
                    d.Error(rec.File, 0, $"{at} is {text}, which isn't one of {string.Join(", ", f.Values)}.");
                    break;
                case "ref":
                    CheckRef(repo, rec, at, f, text!, d);
                    break;
                case "refs":
                    foreach (var item in (List<object?>)value)
                        if (item is string one) CheckRef(repo, rec, at, f, one, d);
                        else d.Error(rec.File, 0, $"{at} should list record IDs.");
                    break;
                case "markup":
                    CheckInlines(index, rec.File, 0, InlineParser.Parse(text!), d, $"{at}: ");
                    break;
                case "symbol" when Symbols.TryLoad(repo.RulesetRoot, text!, out var problem) is null:
                    d.Error(rec.File, 0, $"{at} is {text}, but {problem}.");
                    break;
                case "preset" when !repo.Theme.Presets.TryGetValue(text!, out var preset):
                    d.Error(rec.File, 0, $"{at} is {text}, which isn't a preset in theme.yaml.");
                    break;
                case "preset" when repo.Theme.Presets[text!].Kind != PresetKinds.Inline:
                    d.Error(rec.File, 0, $"{at} is {text}, a {repo.Theme.Presets[text!].Kind} preset; a symbol needs an inline preset, like domain.");
                    break;
            }
        }
        foreach (var key in values.Keys)
            if (specs.All(f => f.Name != key))
                d.Warn(rec.File, 0, $"{rec.Id} has field {(path + key)[(rec.Id.Length + 1)..]}, which schema {schemaFile} doesn't list.");
    }

    /// <summary>
    /// Every alias has a lowercase name with no dot (so it can't look like an address) and points
    /// at something that exists. Text that writes an alias is listed so check can expand it.
    /// </summary>
    static void CheckAliases(SourceRepo repo, SourceIndex index, CheckResult result)
    {
        var d = result.Diagnostics;
        foreach (var (name, target) in repo.Data.Aliases)
        {
            if (!Aliases.NameShape().IsMatch(name))
                d.Error(Aliases.File, 0, $"Alias {name} should be lowercase letters, digits and hyphens, with no dot.");
            else if (index.Targets.ContainsKey(name))
                d.Error(Aliases.File, 0, $"Alias {name} is already the address of something else.");
            if (!index.Targets.ContainsKey(target))
                d.Error(Aliases.File, 0, $"Alias {name} points at {target}, which doesn't exist.");
        }
        result.AliasUses.AddRange(Aliases.FindUses(repo));
        foreach (var (file, uses) in result.AliasUses)
            d.Info(file, 0, $"{uses} reference(s) written with an alias; check writes the full address.");
    }

    /// <summary>
    /// Symbol files no record names yet (the outcomes and currencies) still have to be drawable, so a
    /// broken file shows up now rather than when a record first points at it. Files a record names
    /// are checked with that record.
    /// </summary>
    static void CheckSymbolFiles(SourceRepo repo, DiagnosticBag d)
    {
        var named = new HashSet<string>(StringComparer.Ordinal);
        foreach (var rec in repo.Data.Records.Values)
            foreach (var f in rec.Schema.Fields.Where(f => f.Type == "symbol"))
                if (rec.Get(f.Name) is { } name) named.Add(name.Replace('\\', '/'));
        foreach (var name in Symbols.AllFiles(repo.RulesetRoot).Where(n => !named.Contains(n)))
            if (Symbols.TryLoad(repo.RulesetRoot, name, out var problem) is null)
                d.Error(Paths.Rel(repo.Root, Path.Combine(Symbols.Dir(repo.RulesetRoot), name)), 0, $"{problem}.");
    }

    static void CheckRef(SourceRepo repo, Record rec, string at, FieldSpec f, string id, DiagnosticBag d)
    {
        var prefixes = string.Join(" or ", f.To);
        if (!f.To.Any(id.StartsWith))
            d.Error(rec.File, 0, $"{at} is {id}, but it should name a {prefixes} record.");
        else if (!repo.Data.Records.ContainsKey(id))
            d.Error(rec.File, 0, $"{at} is {id}, which doesn't exist.");
    }

    /// <summary>The format: maps of the publication, chapters, sections and sidebars (P6).</summary>
    static void CheckFormats(SourceRepo repo, DiagnosticBag d)
    {
        void One(string file, IReadOnlyDictionary<string, string> format)
        {
            foreach (var (key, value) in format)
            {
                if (Formats.Find(key) is null) { d.Warn(file, 0, $"format: {key} isn't a format property, so it does nothing."); continue; }
                if (Formats.Problem(repo.Theme, key, value) is { } problem) d.Error(file, 0, $"format: {problem}");
            }
            // An art box whose picture isn't in the book yet draws a placeholder (Matt, 2026-12-31: a placeholder until there's art).
            if (Rendering.Art.Of(format) is { } art && !File.Exists(Path.Combine(repo.Root, art)))
                d.Warn(file, 0, $"format: the art box's picture {art} isn't in the book yet, so it draws a placeholder. Add it under Art in the editor's properties panel.");
        }
        foreach (var (message, error) in Rendering.Display.Problems(repo.Theme))
            if (error) d.Error("theme.yaml", 0, message); else d.Warn("theme.yaml", 0, message);
        One(repo.Book.File, repo.Book.Format);
        foreach (var c in repo.Book.All)
        {
            One(c.File, c.Format);
            foreach (var p in c.Passages.Where(p => p.IsSection)) One(p.SectionFile!, p.Format);
            foreach (var sb in c.Sidebars) One(sb.File, sb.Format);
        }
    }

    /// <summary>
    /// A chapter that opens with letter art or word art whose picture isn't there yet: it draws the
    /// missing-art picture, so say which file to add.
    /// </summary>
    static void CheckOpeningArt(SourceRepo repo, DiagnosticBag d)
    {
        foreach (var (passage, para) in Rendering.HtmlRenderer.Openers(repo.Book))
        {
            var chapter = passage.Chapter!;
            if (Rendering.HtmlRenderer.OpenerWord(para) is not { } word) continue;
            var (wide, small) = Openings.Of(chapter.Format, repo.Book.Format);
            foreach (var how in new[] { wide, small }.Distinct().Where(Openings.IsArt))
                if (Openings.Art(repo.Root, how, chapter.Folder, word) is (null, var expected))
                    d.Warn(chapter.File, 0, $"{chapter.DisplayTitle} opens with {(how == Openings.LetterArt ? "letter" : "word")} art, but there's no {expected} picture yet " +
                        $"({string.Join(", ", Openings.ArtExtensions)}), so it draws the missing-art picture. Add one in the editor's Opening art panel.");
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
                d.Warn(T, 0, $"Preset {p.Name} is inline, but only the built-in inline presets (dropword, dropcap, domain) are drawn.");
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
                else if (k is "text_shadow" or "text_outline" && Formats.Problem(theme, k, v) is { } effect)
                    d.Error("theme.yaml", 0, $"Preset {p.Name}: {effect}");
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
                case Embed { Kind: "break" } br:
                    // A break on the printed page: @@break[page], [column], [left] or [right].
                    if (!Breaks.Contains(br.Target))
                        d.Error(passage.File, br.Line, $"@@break[{br.Target}] isn't a break; it's @@break[page], @@break[column], @@break[left] or @@break[right].");
                    else if (parent is not null)
                        d.Error(passage.File, br.Line, "A break goes between blocks, not inside a box.");
                    break;
                case Embed e:
                    if (!EmbedKinds.Contains(e.Kind))
                        d.Error(passage.File, e.Line, $"@@{e.Kind} isn't a block embed (card, statblock, table, entry, break).");
                    if (index.Resolve(e.Target)?.Record is null)
                        d.Error(passage.File, e.Line, $"@@{e.Kind}[{e.Target}] doesn't name a record.");
                    else if (e.Kind == "table")
                        d.Warn(passage.File, e.Line, "@@table embeds aren't drawn yet (there are no table records); shown as a placeholder.");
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

    /// <summary>Why a section link doesn't resolve yet, in a few words.</summary>
    static string Pending(SourceIndex index, string target)
    {
        var dot = target.IndexOf('.');
        if (dot <= 0) return $"{target}, which doesn't exist yet";
        var sections = index.SectionsNamed(target[..dot]);
        return sections.Count switch
        {
            0 => $"a section {target[..dot]} that doesn't exist yet",
            1 => $"an entry {target[(dot + 1)..]} that section {sections[0].Id} doesn't have yet",
            _ => $"{target[..dot]}, which names {sections.Count} sections ({string.Join(", ", sections.Select(p => p.Id))})",
        };
    }

    static void CheckInlines(SourceIndex index, Passage passage, int line, IEnumerable<Inline> inlines, DiagnosticBag d) =>
        CheckInlines(index, passage.File, line, inlines, d, "");

    /// <summary>References, values and rolls in inline markup, in a passage or in a record's markup field.</summary>
    static void CheckInlines(SourceIndex index, string file, int line, IEnumerable<Inline> inlines, DiagnosticBag d, string where)
    {
        foreach (var x in InlineParser.Descendants(inlines))
        {
            switch (x)
            {
                case RefLink r when r.Label is not null && index.Resolve(r.Target) is null:
                    // A link with its own words points into the book (@[advice.near-stone|near stone]);
                    // it's often written before its target, so it's a warning, drawn as a pending link.
                    d.Warn(file, line, where + $"@[{r.Target}|{r.Label}] points at {Pending(index, r.Target)}, so it's drawn as a link still to come.");
                    break;
                case RefLink r when index.Resolve(r.Target) is null:
                    d.Error(file, line, where + $"@[{r.Target}] doesn't resolve to a record, chapter, passage or heading.");
                    break;
                case ValueRef v when SourceIndex.ChapterValues.Contains(v.Path):
                    break;
                case ValueRef v:
                    var (rec, field) = index.ResolveValue(v.Path);
                    if (rec is null)
                        d.Error(file, line, where + $"{{{v.Path}}} doesn't start with a record ID.");
                    else if (!rec.Has(field!))
                        d.Error(file, line, where + $"{{{v.Path}}}: {rec.Id} has no field {field}.");
                    break;
                case RollRef roll:
                    if (index.Resolve(roll.Source)?.Record is { } rr)
                    {
                        if (rr.Get("roll") is not { } expr)
                            d.Error(file, line, where + $"{{roll:{roll.Source}}}: {rr.Id} has no roll field.");
                        else if (!RollShape().IsMatch(expr))
                            d.Error(file, line, where + $"{rr.Id}.roll '{expr}' isn't a roll expression.");
                    }
                    else if (!RollShape().IsMatch(roll.Source))
                    {
                        d.Error(file, line, where + $"{{roll:{roll.Source}}} is neither a record with a roll nor a roll expression.");
                    }
                    break;
            }
        }
    }
}
