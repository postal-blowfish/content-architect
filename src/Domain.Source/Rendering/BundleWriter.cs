using Domain.Source.Styling;
using System.Text.Json;
using System.Text.Json.Nodes;
using Domain.Source.Data;
using Domain.Source.Prose;

namespace Domain.Source.Rendering;

/// <summary>
/// The JSON bundle the game and helper app read: every record (typed by its schema, so whole
/// numbers are numbers) and the prose tree keyed by ID, with inline markup as plain nodes.
/// </summary>
public static class BundleWriter
{
    public const int FormatVersion = 1;
    public const string FileName = "domain-source.json";

    static readonly JsonSerializerOptions Pretty = new() { WriteIndented = true };

    public static string Write(SourceRepo repo, string outDir)
    {
        Directory.CreateDirectory(outDir);
        var path = Path.Combine(outDir, FileName);
        File.WriteAllText(path, Build(repo).ToJsonString(Pretty));
        return path;
    }

    public static JsonObject Build(SourceRepo repo)
    {
        var records = new JsonObject();
        foreach (var rec in repo.Data.Records.Values.OrderBy(r => r.Id, StringComparer.Ordinal))
        {
            var obj = new JsonObject { ["type"] = rec.Schema.Type };
            foreach (var (k, v) in Fields(rec.Schema.Fields, rec.Fields)) obj[k] = v;
            if (rec.Schema.Type == "subspecies") obj["derived"] = Derived(Foci.Of(repo.Data, rec));
            records[rec.Id] = obj;
        }

        var chapters = new JsonArray();
        foreach (var ch in repo.Book.All)
        {
            var passages = new JsonArray();
            foreach (var p in ch.Passages)
                passages.Add(new JsonObject { ["id"] = p.Id, ["blocks"] = Blocks(p.Blocks) });
            var chapter = new JsonObject
            {
                ["id"] = ch.Id,
                ["number"] = ch.Number,
                ["title"] = ch.Title,
                ["passages"] = passages,
            };
            // Front and back matter and the covers say where they belong and what they draw.
            if (ch.Part != Parts.Main) chapter["part"] = ch.Part;
            if (ch.Kind != PageKinds.Chapter) chapter["kind"] = ch.Kind;
            // A chapter in a book part names it (Matt, 2027-01-01); the part itself is in the list with kind part.
            if (ch.BookPart is { } bp) chapter["book_part"] = bp.Id;
            chapters.Add(chapter);
        }

        return new JsonObject
        {
            ["format"] = "domain-source",
            ["format_version"] = FormatVersion,
            ["book"] = new JsonObject { ["id"] = repo.Book.Id, ["title"] = repo.Book.Title },
            ["records"] = records,
            ["symbols"] = SymbolFiles(repo),
            ["prose"] = new JsonObject { ["chapters"] = chapters },
            ["display"] = DisplayInfo(repo),
        };
    }

    /// <summary>
    /// Where the publication is read and its reading themes (theme.yaml's contexts:, and its schemes: with the palette's dark values),
    /// so the helper app and the game size their rulebook view and draw the same dark version.
    /// </summary>
    static JsonObject DisplayInfo(SourceRepo repo)
    {
        var contexts = new JsonObject();
        foreach (var c in Display.Contexts(repo.Theme))
            contexts[c.Name] = new JsonObject { ["label"] = c.Label, ["width"] = c.Width, ["height"] = c.Height, ["font_scale"] = c.Scale, ["sidebars"] = c.Sidebars };
        var schemes = new JsonObject();
        foreach (var (name, swaps) in Display.Schemes(repo.Theme))
        {
            var colors = new JsonObject();
            foreach (var (from, to) in swaps) colors[from] = to;
            schemes[name] = colors;
        }
        // The palette: each named color's light and dark value (presets name these, like background: parchment 85%).
        var palette = new JsonObject();
        foreach (var e in Palette.Entries(repo.Theme)) palette[e.Name] = new JsonObject { ["light"] = e.Light, ["dark"] = e.Dark };
        return new JsonObject { ["contexts"] = contexts, ["schemes"] = schemes, ["palette"] = palette };
    }

    /// <summary>
    /// Every SVG file in symbols/, keyed by its path there ("body.svg", "outcomes/messy.svg"), so
    /// the game and helper can draw them, including symbols no record names yet (the outcomes and
    /// currencies). Each one draws in the text color (fill="currentColor"); a record's color field,
    /// or its domain's, says which color that is.
    /// </summary>
    static JsonObject SymbolFiles(SourceRepo repo)
    {
        var obj = new JsonObject();
        foreach (var name in Symbols.AllFiles(repo.RulesetRoot))
            if (Symbols.TryLoad(repo.RulesetRoot, name, out _) is { } sym) obj[name] = sym.Source;
        return obj;
    }

    static IEnumerable<(string, JsonNode?)> Fields(List<FieldSpec> specs, Dictionary<string, object?> values)
    {
        foreach (var (key, value) in values)
        {
            var spec = specs.FirstOrDefault(f => f.Name == key);
            yield return (key, Value(spec, value));
        }
    }

    static JsonNode? Value(FieldSpec? spec, object? value) => value switch
    {
        null => null,
        string s when spec?.Type == "int" && int.TryParse(s, out var n) => JsonValue.Create(n),
        string s => JsonValue.Create(s),
        List<object?> list => new JsonArray(list.Select(x => Value(null, x)).ToArray()),
        Dictionary<string, object?> map => new JsonObject(Fields(spec?.Fields ?? new(), map)
            .Select(p => KeyValuePair.Create(p.Item1, p.Item2))),
        _ => JsonValue.Create(value.ToString()),
    };

    static JsonObject Derived(Foci f) => new()
    {
        ["attribute_options"] = Strings(f.Attributes),
        ["focus_domains"] = Strings(f.Domains),
        ["resilience_focus"] = Strings(f.Resilience),
        ["restoration_focus"] = Strings(f.Restoration),
        ["player_picks"] = f.PlayerPicks,
        ["complete"] = f.Complete,
    };

    static JsonArray Strings(IEnumerable<string> items) => new(items.Select(x => (JsonNode)JsonValue.Create(x)!).ToArray());

    static JsonArray Blocks(IEnumerable<Block> blocks)
    {
        var arr = new JsonArray();
        foreach (var b in blocks)
        {
            JsonObject? o = b switch
            {
                Heading h => new() { ["kind"] = "heading", ["level"] = h.Level, ["inlines"] = Inlines(h.Inlines) },
                Paragraph p => new() { ["kind"] = "paragraph", ["style"] = p.Style, ["inlines"] = Inlines(p.Inlines) },
                ListBlock l => new()
                {
                    ["kind"] = "list", ["ordered"] = l.Ordered, ["start"] = l.Start,
                    ["items"] = new JsonArray(l.Items.Select(i => (JsonNode)Inlines(i)).ToArray()),
                },
                Embed e => new() { ["kind"] = "embed", ["embed"] = e.Kind, ["target"] = e.Target },
                Container c => new() { ["kind"] = "container", ["name"] = c.Name, ["blocks"] = Blocks(c.Children) },
                _ => null,   // comments are for writers only
            };
            if (o is null) continue;
            o.Insert(0, "id", b.Id);
            arr.Add(o);
        }
        return arr;
    }

    /// <summary>Inline markup as nodes: {"text"}, {"strong"}, {"em"}, {"ref","label"}, {"value"}, {"roll"}, {"dropword"}.</summary>
    static JsonArray Inlines(IEnumerable<Inline> inlines) => new(inlines.Select(x => (JsonNode)(x switch
    {
        TextRun t => new JsonObject { ["text"] = t.Text },
        Strong s => new JsonObject { ["strong"] = Inlines(s.Children) },
        Emphasis e => new JsonObject { ["em"] = Inlines(e.Children) },
        RefLink r => new JsonObject { ["ref"] = r.Target, ["label"] = r.Label },
        ValueRef v => new JsonObject { ["value"] = v.Path },
        RollRef r => new JsonObject { ["roll"] = r.Source },
        DropWord w => new JsonObject { ["dropword"] = w.Text },
        _ => new JsonObject(),
    })).ToArray());
}
