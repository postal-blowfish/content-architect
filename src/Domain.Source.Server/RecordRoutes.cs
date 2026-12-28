using System.Net;
using Domain.Source.Data;
using Domain.Source.Rendering;

namespace Domain.Source.Server;

/// <summary>
/// The Records tab's requests (Milestone 4): the species list with each subspecies' score, one
/// subspecies' forms (its species stub, its own stub and their features), a live score for values
/// not yet saved, and the writes, which go through RecordEditor and then recheck and rebuild like
/// every other change.
/// </summary>
public sealed partial class FormatServer
{
    sealed class EntryRequest
    {
        public string? Type { get; set; }
        public string? Name { get; set; }
        public Dictionary<string, string?>? Values { get; set; }
    }

    sealed class ScoreRequest
    {
        public string? Sub { get; set; }
        public Dictionary<string, Dictionary<string, string?>>? Overlay { get; set; }
    }

    sealed class EntryDraftRequest
    {
        public string? Id { get; set; }
        public Dictionary<string, Dictionary<string, string?>>? Values { get; set; }
        public Dictionary<string, string?>? Layouts { get; set; }
        public Dictionary<string, string?>? Markups { get; set; }
    }

    /// <summary>One record as the markup panel shows it: its markup, and whether it's its own or its type's layout.</summary>
    static object MarkupOf(SourceRepo repo, Record rec)
    {
        var own = Layouts.Own(repo, rec);
        var (layout, saved) = Layouts.Layout(repo, rec.Schema.Type);
        return new
        {
            id = rec.Id,
            name = rec.Name,
            type = rec.Schema.Type,
            label = rec.Schema.Label,
            text = own ?? layout,
            own = own is not null,
            file = own is not null ? Layouts.OwnFile(rec) : Layouts.LayoutFile(rec.Schema.Type),
            layoutSaved = saved,
        };
    }

    void HandleRecords(HttpListenerRequest req, HttpListenerResponse res, string path)
    {
        switch (req.HttpMethod, path)
        {
            case ("GET", "/api/records/layouts"):
            {
                var repo = Repo();
                SendJson(res, Layouts.Types(repo).Select(s => new
                {
                    type = s.Type,
                    label = s.Label,
                    saved = Layouts.Layout(repo, s.Type).Saved,
                    adjusted = Layouts.Adjusted(repo, s.Type).Count(),
                }));
                break;
            }
            case ("GET", "/api/records/layout"):
            {
                var repo = Repo();
                var type = req.QueryString["type"] ?? "";
                if (!repo.Data.Schemas.TryGetValue(type, out var schema)) { Fail(res, 404, $"There's no record type {type}."); break; }
                var (text, saved) = Layouts.Layout(repo, type);
                SendJson(res, new
                {
                    type,
                    label = schema.Label,
                    text,
                    saved,
                    file = Layouts.LayoutFile(type),
                    builtIn = Layouts.BuiltIn(schema),
                    examples = Layouts.Examples(repo.Data, type).Select(r => new { id = r.Id, name = r.Name }),
                    adjusted = Layouts.Adjusted(repo, type).Select(r => new { id = r.Id, name = r.Name }),
                    // What a layout of this type can say: its values, and the entries under it.
                    tokens = schema.Fields.Where(f => f.Type is not ("object" or "list" or "refs" or "id")).Select(f => new { token = $"{{{type}.{f.Name}}}", type = f.Type, note = f.Note }),
                    entries = schema.Fields.Where(f => f.Type == "refs").Select(f => $"@@entries[{type}.{f.Name}]")
                        .Concat(repo.Data.Schemas.Values
                            // Records that point at this one (a species' subspecies), unless this type lists them itself (its features).
                            .Where(o => o.Fields.Any(f => f.Type == "ref" && f.To.Contains(schema.Prefix)))
                            .Where(o => !schema.Fields.Any(f => f.Type == "refs" && f.To.Contains(o.Prefix)))
                            .Select(o => $"@@entries[{o.Type}]")),
                });
                break;
            }
            case ("POST", "/api/records/layout"):
                Write(res, () =>
                {
                    var b = Read<Dictionary<string, string?>>(req);
                    return "Saved the layout in " + Layouts.SaveLayout(root, b.GetValueOrDefault("type") ?? "", b.GetValueOrDefault("text") ?? "");
                });
                break;
            case ("POST", "/api/records/layout/reset"):
                Write(res, () =>
                {
                    var type = Read<Dictionary<string, string?>>(req).GetValueOrDefault("type") ?? "";
                    Layouts.ResetLayout(root, type);
                    return $"The {type} layout is the built-in one again";
                });
                break;
            case ("GET", "/api/records/markup"):
            {
                var repo = Repo();
                var id = req.QueryString["id"] ?? "";
                if (!repo.Data.TryGet(id, out var rec)) { Fail(res, 404, $"There's no record at {id}."); break; }
                // The record and every record its entry draws, so the panel can show any of their markup.
                var parts = new List<Record> { rec };
                void Walk(Record r, List<Record> context)
                {
                    foreach (var line in Layouts.Markup(repo, r).Split('\n'))
                    {
                        var m = System.Text.RegularExpressions.Regex.Match(line.Trim(), @"^@@entries\[([^\]]+)\]");
                        if (!m.Success) continue;
                        foreach (var child in Layouts.Under(repo.Data, r, context, m.Groups[1].Value.Trim()))
                            if (!parts.Contains(child) && parts.Count < 60) { parts.Add(child); Walk(child, context.Append(child).ToList()); }
                    }
                }
                Walk(rec, [rec]);
                SendJson(res, parts.Select(p => MarkupOf(repo, p)));
                break;
            }
            case ("POST", "/api/records/markup"):
                Write(res, () =>
                {
                    var b = Read<Dictionary<string, string?>>(req);
                    var id = b.GetValueOrDefault("id") ?? "";
                    return Layouts.SaveOwn(root, id, b.GetValueOrDefault("text") ?? "") is { } file
                        ? $"Saved {id}'s own markup in {file}"
                        : $"{id} follows its layout";
                });
                break;
            case ("POST", "/api/records/markup/revert"):
                Write(res, () =>
                {
                    var id = Read<Dictionary<string, string?>>(req).GetValueOrDefault("id") ?? "";
                    Layouts.Revert(root, id);
                    return $"{id} follows its layout again";
                });
                break;
            case ("POST", "/api/records/entry"):
            {
                var b = Read<EntryDraftRequest>(req);
                var repo = Repo();
                if (!repo.Data.TryGet(b.Id ?? "", out var rec)) { Fail(res, 404, $"There's no record at {b.Id}."); break; }
                var o = Options();
                Send(res, Rendering.HtmlRenderer.RenderEntry(repo, rec, new Layouts.Drafts { Values = b.Values, Layouts = b.Layouts, Markups = b.Markups },
                    new Rendering.HtmlOptions { FontBase = o.FontBase, Theme = o.Theme, Scheme = "light" }), "text/html");
                break;
            }
            case ("GET", "/records"):
                Send(res, UiSettings.Into(UiTheme.WithDark(ColorPick.Into(RecordsPage.Html))), "text/html");
                break;
            case ("GET", "/api/records/species"):
            {
                var data = Repo().Data;
                var rates = Valuation.Load(data, out var problem);
                var cards = rates is null ? new() : Scorer.All(data, rates).ToDictionary(c => c.Subspecies);
                SendJson(res, new
                {
                    problem,
                    target = rates?.Target,
                    tolerance = rates?.Tolerance,
                    species = data.OfType("species").Select(sp => new
                    {
                        id = sp.Id,
                        name = sp.Name,
                        subspecies = data.OfType("subspecies").Where(s => s.Get("species") == sp.Id)
                            .OrderBy(s => s.Slug == sp.Slug ? 0 : 1).ThenBy(s => s.Name, StringComparer.Ordinal)
                            .Select(s => new
                            {
                                id = s.Id,
                                name = s.Name,
                                isDefault = s.Slug == sp.Slug,
                                total = cards.GetValueOrDefault(s.Id)?.Total,
                                drift = cards.GetValueOrDefault(s.Id)?.Drift,
                                errors = cards.GetValueOrDefault(s.Id)?.Problems.Count(p => p.Severity == "error") ?? 0,
                            }),
                    }),
                });
                break;
            }
            case ("GET", "/api/records/types"):
            {
                // The kinds of record the Records tab's selector offers (Matt, 2026-12-28): species
                // (with their subspecies), then Origins and Histories, then any later type built the same way.
                var schemas = Repo().Data.Schemas;
                SendJson(res, new[] { "species" }.Concat(BackgroundScorer.Types).Where(schemas.ContainsKey)
                    .Select(t => new { type = t, label = schemas[t].Label }));
                break;
            }
            case ("GET", "/api/records/list"):
            {
                var data = Repo().Data;
                var type = req.QueryString["type"] ?? "";
                if (!BackgroundScorer.Types.Contains(type) || !data.Schemas.TryGetValue(type, out var schema)) { Fail(res, 404, $"There's no {type} list."); break; }
                var rates = Valuation.Load(data, out var problem);
                var cards = rates is null ? new() : BackgroundScorer.All(data, rates).ToDictionary(c => c.Id);
                SendJson(res, new
                {
                    problem = problem ?? rates?.BackgroundProblem,
                    label = schema.Label,
                    target = type == "origin" ? rates?.Origin?.Target : rates?.History?.Target,
                    tolerance = type == "origin" ? rates?.Origin?.Tolerance : rates?.History?.Tolerance,
                    records = data.OfType(type).OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase).Select(r => new
                    {
                        id = r.Id,
                        name = r.Name,
                        total = cards.GetValueOrDefault(r.Id)?.Total,
                        drift = cards.GetValueOrDefault(r.Id)?.Drift,
                        errors = cards.GetValueOrDefault(r.Id)?.Problems.Count(p => p.Severity == "error") ?? 0,
                    }),
                });
                break;
            }
            case ("GET", "/api/records/record"):
            {
                // An Origin or a History: its form, its features and its score.
                var data = Repo().Data;
                var id = req.QueryString["id"] ?? "";
                if (!data.TryGet(id, out var rec) || !BackgroundScorer.Types.Contains(rec.Schema.Type)) { Fail(res, 404, $"There's no Origin or History at {id}."); break; }
                var rates = Valuation.Load(data, out var problem);
                SendJson(res, new
                {
                    problem = problem ?? rates?.BackgroundProblem,
                    form = RecordEditor.Form(data, id),
                    features = rec.Fields.StrList("features").Where(data.Records.ContainsKey).Select(fid => data.Records[fid]).Select(f => new
                    {
                        id = f.Id,
                        name = f.Name,
                        points = f.Get("points"),
                        text = f.Get("text"),
                        file = f.File,
                        owner = rec.Id,
                    }),
                    score = rates is null ? null : BackgroundScorer.Score(data, rates, id),
                });
                break;
            }
            case ("POST", "/api/records/new-like"):
            {
                string made = "";
                Write(res, () =>
                {
                    var b = Read<Dictionary<string, string?>>(req);
                    made = RecordEditor.NewLike(root, b.GetValueOrDefault("from") ?? "", b.GetValueOrDefault("name") ?? "");
                    return $"Made {made}";
                }, () => [made]);
                break;
            }
            case ("POST", "/api/records/delete-record"):
                Write(res, () =>
                {
                    var id = Read<Dictionary<string, string?>>(req).GetValueOrDefault("id") ?? "";
                    Layouts.Revert(root, id);
                    RecordEditor.DeleteWithFeatures(root, id);
                    return $"Deleted {id} and its features";
                });
                break;
            case ("GET", "/api/records/view"):
            {
                var data = Repo().Data;
                var subId = req.QueryString["sub"] ?? "";
                if (!data.TryGet(subId, out var sub) || sub.Schema.Type != "subspecies") { Fail(res, 404, $"There's no subspecies at {subId}."); break; }
                var speciesId = sub.Get("species") ?? "";
                var rates = Valuation.Load(data, out var problem);
                object Features(string? owner, bool inSpecies) => owner is null || !data.TryGet(owner, out var o)
                    ? Array.Empty<object>()
                    : o.Fields.StrList("features").Where(data.Records.ContainsKey).Select(id => data.Records[id]).Select(f => (object)new
                    {
                        id = f.Id,
                        name = f.Name,
                        points = f.Get("points"),
                        text = f.Get("text"),
                        file = f.File,
                        owner = o.Id,
                        inSpecies,
                    }).ToList();
                SendJson(res, new
                {
                    problem,
                    rates = rates is null ? null : new { target = rates.Target, tolerance = rates.Tolerance, featureWarning = rates.FeatureWarning },
                    species = RecordEditor.Form(data, speciesId),
                    subspecies = RecordEditor.Form(data, subId),
                    isDefault = data.TryGet(speciesId, out var sp) && sp.Slug == sub.Slug,
                    speciesFeatures = Features(speciesId, true),
                    subspeciesFeatures = Features(subId, false),
                    score = rates is null ? null : Scorer.Score(data, rates, subId),
                });
                break;
            }
            case ("GET", "/api/records/glossary"):
            {
                var repo = Repo();
                SendJson(res, new
                {
                    branches = RecordEditor.Branches(repo.Data).Select(b => new
                    {
                        type = b.Type,
                        prefix = b.Prefix,
                        label = b.Label,
                        count = repo.Data.OfType(b.Type).Count(),
                        // Its entries' names, for the list shown on hovering the branch (Matt, 2026-12-28).
                        names = repo.Data.OfType(b.Type).Select(r => r.Name).Order(StringComparer.OrdinalIgnoreCase),
                        file = b.File,
                        madeHere = RecordEditor.MadeInEditor(root, b),
                    }),
                    symbols = Symbols.AllFiles(root),
                    domainColors = repo.Data.OfType("domain").ToDictionary(d => d.Id, d => d.Get("color")),
                    styles = repo.Theme.Presets.Values.Where(p => p.Kind == Styling.PresetKinds.Inline && p.Name is not ("dropword" or "dropcap")).Select(p => p.Name),
                });
                break;
            }
            case ("GET", "/api/records/branch"):
            {
                var data = Repo().Data;
                var type = req.QueryString["type"] ?? "";
                if (!data.Schemas.TryGetValue(type, out var schema)) { Fail(res, 404, $"There's no {type} branch."); break; }
                var blank = new Record { Id = schema.Prefix + "new", Schema = schema, File = "", Fields = new() };
                SendJson(res, new
                {
                    type,
                    prefix = schema.Prefix,
                    label = schema.Label,
                    file = schema.File,
                    folder = schema.Folder,
                    madeHere = RecordEditor.MadeInEditor(root, schema),
                    entries = data.OfType(type).OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase).Select(r => RecordEditor.Form(data, r.Id)),
                    // What a new entry needs besides its name: the required fields, with their choices.
                    needs = RecordEditor.FormOf(data, blank).Fields.Where(f => f.Required && f.Key != "name"),
                });
                break;
            }
            case ("POST", "/api/records/branch/new"):
                Write(res, () =>
                {
                    var b = Read<Dictionary<string, string?>>(req);
                    return "Made " + RecordEditor.NewBranch(root, b.GetValueOrDefault("name") ?? "", b.GetValueOrDefault("label"));
                });
                break;
            case ("POST", "/api/records/branch/label"):
                Write(res, () =>
                {
                    var b = Read<Dictionary<string, string?>>(req);
                    return "Saved the heading in " + RecordEditor.SetBranchLabel(root, b.GetValueOrDefault("type") ?? "", b.GetValueOrDefault("label") ?? "");
                });
                break;
            case ("POST", "/api/records/branch/delete"):
                Write(res, () =>
                {
                    var type = Read<Dictionary<string, string?>>(req).GetValueOrDefault("type") ?? "";
                    RecordEditor.DeleteBranch(root, type);
                    return $"Deleted the {type} branch";
                });
                break;
            case ("POST", "/api/records/entry/new"):
            {
                string made = "";
                Write(res, () =>
                {
                    var b = Read<EntryRequest>(req);
                    made = RecordEditor.NewEntry(root, b.Type ?? "", b.Name ?? "", b.Values);
                    return $"Made {made}";
                }, () => [made]);
                break;
            }
            case ("POST", "/api/records/entry/delete"):
                Write(res, () =>
                {
                    var id = Read<Dictionary<string, string?>>(req).GetValueOrDefault("id") ?? "";
                    RecordEditor.DeleteEntry(root, id);
                    return $"Deleted {id}";
                });
                break;
            case ("POST", "/api/records/score"):
            {
                var b = Read<ScoreRequest>(req);
                var data = Repo().Data;
                var rates = Valuation.Load(data, out var problem);
                if (rates is null) { Fail(res, 400, problem!); break; }
                if (Scorer.Score(data, rates, b.Sub ?? "", b.Overlay) is { } card) SendJson(res, card);
                else if (BackgroundScorer.Score(data, rates, b.Sub ?? "", b.Overlay) is { } bg) SendJson(res, bg);
                else Fail(res, 404, $"There's no subspecies, Origin or History at {b.Sub}.");
                break;
            }
            case ("POST", "/api/records/preview"):
            {
                var b = Read<Dictionary<string, string?>>(req);
                var text = RecordEditor.FixLinks(b.GetValueOrDefault("text") ?? "");
                var o = Options();
                Send(res, Rendering.HtmlRenderer.RenderMarkupSample(Repo(), text, new Rendering.HtmlOptions { FontBase = o.FontBase, Theme = o.Theme, Scheme = "light" },
                    heading: b.GetValueOrDefault("name")), "text/html");
                break;
            }
            case ("POST", "/api/records/set"):
            {
                Write(res, () =>
                {
                    var b = Read<Dictionary<string, string?>>(req);
                    var id = b.GetValueOrDefault("id") ?? "";
                    var key = b.GetValueOrDefault("key") ?? "";
                    var file = RecordEditor.Set(root, id, key, b.GetValueOrDefault("value"));
                    return $"Saved {key.Replace('_', ' ')} in {file}";
                });
                break;
            }
            case ("POST", "/api/records/feature/new"):
            {
                string made = "";
                Write(res, () =>
                {
                    var b = Read<Dictionary<string, string?>>(req);
                    made = RecordEditor.NewFeature(root, b.GetValueOrDefault("owner") ?? "", b.GetValueOrDefault("name") ?? "",
                        b.GetValueOrDefault("points"), b.GetValueOrDefault("text"));
                    return $"Made {made}";
                }, () => [made]);
                break;
            }
            case ("POST", "/api/records/feature/move"):
                Write(res, () =>
                {
                    var b = Read<Dictionary<string, string?>>(req);
                    var id = b.GetValueOrDefault("id") ?? "";
                    var owner = b.GetValueOrDefault("owner") ?? "";
                    RecordEditor.MoveFeature(root, id, owner);
                    return $"Moved {id} to {owner}";
                });
                break;
            case ("POST", "/api/records/feature/reorder"):
                Write(res, () =>
                {
                    var b = Read<Dictionary<string, string?>>(req);
                    var id = b.GetValueOrDefault("id") ?? "";
                    RecordEditor.ReorderFeature(root, id, int.TryParse(b.GetValueOrDefault("by"), out var by) ? by : 0);
                    return $"Moved {id}";
                });
                break;
            case ("POST", "/api/records/feature/delete"):
                Write(res, () =>
                {
                    var id = Read<Dictionary<string, string?>>(req).GetValueOrDefault("id") ?? "";
                    RecordEditor.DeleteFeature(root, id);
                    return $"Deleted {id}";
                });
                break;
            case ("POST", "/api/records/subspecies/new"):
            {
                string made = "";
                Write(res, () =>
                {
                    var b = Read<Dictionary<string, string?>>(req);
                    made = RecordEditor.NewSubspecies(root, b.GetValueOrDefault("species") ?? "", b.GetValueOrDefault("name") ?? "");
                    return $"Made {made}";
                }, () => [made]);
                break;
            }
            default:
                Fail(res, 404, "Not found");
                break;
        }
    }
}
