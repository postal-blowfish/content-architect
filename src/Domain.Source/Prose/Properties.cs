using System.Text.RegularExpressions;
using Domain.Source.Styling;

namespace Domain.Source.Prose;

/// <summary>A property in the properties panel: its own value, if any, and what it would be without it.</summary>
/// <param name="Value">The item's own value, or null when it takes the inherited one.</param>
/// <param name="Inherited">What the property is without the item's own value (null: none).</param>
/// <param name="From">Where <paramref name="Inherited"/> comes from: "chapter The Marshall", "preset sidebar", "theme".</param>
/// <param name="Group">"item" for the item's own fields (name, headline, preset), "format" for formatting.</param>
public sealed record PropField(string Key, string Label, string Type, string[]? Choices, string? Value,
                               string? Inherited, string? From, bool Editable, bool CanReset, string Group);

public sealed record PropInfo(string Label, string Value);

/// <summary>What the properties panel shows for one item.</summary>
/// <param name="Preset">The theme preset the item draws with, if any, for the preset panel.</param>
public sealed record ItemProps(string Kind, string Id, string Name, string? File, List<PropInfo> Info, List<PropField> Fields, string? Note, string? Preset = null);

/// <summary>
/// The properties panel (Milestone 3, P6): what an item's properties are and where each comes
/// from, and changing one. Properties pass down from the theme to the publication, chapter,
/// section, and the sidebar or paragraph inside it; an item's file holds only what it changes.
/// </summary>
public static partial class Properties
{
    sealed record Level(string Label, IReadOnlyDictionary<string, string> Values);

    /// <summary>What an item is and where it sits.</summary>
    sealed record Target(string Kind, string Id, string Name, string? File, Chapter? Chapter, Passage? Section, Sidebar? Sidebar, Block? Block, Container? InBox);

    [GeneratedRegex(@"^\[(?<style>[a-z][a-z0-9-]*)\]\s+")]
    private static partial Regex StyleTag();

    static Target? Find(SourceRepo repo, string id)
    {
        var book = repo.Book;
        if (id == book.Id || id == "publication")
            return new Target("publication", book.Id, book.Title.Length > 0 ? book.Title : "Domain", book.File, null, null, null, null, null);
        foreach (var c in book.All)
        {
            if (c.Id == id) return new Target("chapter", c.Id, c.DisplayTitle, c.File, c, null, null, null, null);
            foreach (var p in c.Passages)
            {
                if (p.Id == id) return new Target(p.IsSection ? "section" : "passage", p.Id, p.Name, p.SectionFile ?? p.File, c, p, null, null, null);
                foreach (var b in p.Blocks)
                {
                    if (b is Container { IdLine: < 0 } box)
                    {
                        if (box.Id == id && c.Sidebars.FirstOrDefault(s => s.Id == id) is { } sb)
                            return new Target("sidebar", id, sb.Name, sb.File, c, p, sb, box, null);
                        if (box.Children.FirstOrDefault(x => x.Id == id) is { } inner)
                            return new Target(Kind(inner), id, Kind(inner), c.ParagraphsFile, c, p, c.Sidebars.FirstOrDefault(s => s.Id == box.Id), inner, box);
                    }
                    else if (b.Id == id) return new Target(Kind(b), id, Kind(b), c.ParagraphsFile ?? p.File, c, p, null, b, null);
                }
            }
            if (c.Sidebars.FirstOrDefault(s => s.Id == id) is { } loose)
                return new Target("sidebar", id, loose.Name, loose.File, c, null, loose, null, null);
        }
        return null;
    }

    static string Kind(Block b) => b switch
    {
        Heading h => h.Level == 1 ? "headline" : "header",
        Paragraph => "paragraph",
        ListBlock => "list",
        Embed e => e.Kind,
        Container => "table",
        _ => "block",
    };

    /// <summary>The levels a property can come from, nearest first, and how many of them belong to the item itself.</summary>
    static (List<Level> Levels, int Own) Chain(SourceRepo repo, Target t)
    {
        var theme = repo.Theme;
        Level Preset(string name) => new($"preset {name}", theme.Presets.TryGetValue(name, out var p) ? p.Props : new Dictionary<string, string>());
        var above = new List<Level>();
        if (t.Section is { } s) above.Add(new($"section {s.Name}", s.Format));
        if (t.Chapter is { } c) above.Add(new($"chapter {c.DisplayTitle}", c.Format));
        above.Add(new("the publication", repo.Book.Format));

        switch (t.Kind)
        {
            case "publication": return ([new("this publication", repo.Book.Format)], 1);
            case "chapter": return ([new("this chapter", t.Chapter!.Format), .. above.Skip(1)], 1);
            case "section" or "passage": return ([new("this section", t.Section!.Format), .. above.Skip(1)], 1);
            case "sidebar": return ([new("this sidebar", t.Sidebar!.Format), Preset(t.Sidebar.Preset), .. above], 2);
        }
        var levels = new List<Level>();
        int own = 0;
        if (t.Block is Paragraph { Style: { } style }) { levels.Add(Preset(style)); own = 1; }
        if (t.Block is Container table) { levels.Add(Preset(table.Name)); own = 1; }
        if (t.InBox is { } box && t.Sidebar is { } sb) { levels.Add(new($"sidebar {sb.Name}", sb.Format)); levels.Add(Preset(box.Name)); }
        levels.AddRange(above);
        return (levels, own);
    }

    /// <summary>A property's value from the levels, nearest first, with where it came from.</summary>
    static (string? Value, string? From) Resolve(SourceRepo repo, FormatProp prop, IEnumerable<Level> levels)
    {
        foreach (var level in levels)
        {
            if (level.Values.TryGetValue(prop.Key, out var v) && v.Length > 0) return (v, level.Label);
            // A font role brings its size along unless a size is set beside it.
            if (prop.Key == "size" && level.Values.TryGetValue("role", out var role) &&
                repo.Theme.Roles.TryGetValue(role, out var r) && r.Get("screen") is { } screen)
                return (screen, $"{level.Label} (font role {role})");
        }
        if (!prop.PassesDown) return (null, null);
        var body = repo.Theme.Roles.GetValueOrDefault("body");
        return prop.Key switch
        {
            "role" => ("body", "theme"),
            "size" => (body?.Get("screen"), "theme (font role body)"),
            "opening" => (Openings.Default, "theme"),
            "opening_small" => ("the chapter opening", "theme"),
            "columns" => ("1", "theme"),
            _ => (null, "theme"),
        };
    }

    /// <summary>The properties of a publication, chapter, section, sidebar or block, or null if nothing has that ID.</summary>
    public static ItemProps? Describe(SourceRepo repo, string id)
    {
        if (Find(repo, id) is not { } t) return null;
        var theme = repo.Theme;
        var info = new List<PropInfo> { new("Kind", Label(t.Kind)), new("ID", t.Id) };
        var fields = new List<PropField>();
        string? note = null;
        void Text(string key, string label, string? value, bool canReset) =>
            fields.Add(new(key, label, "text", null, value, null, null, true, canReset, "item"));

        switch (t.Kind)
        {
            case "publication":
                Text("title", "Title", repo.Book.Title, false);
                info.Add(new("Chapters", repo.Book.Chapters.Count.ToString()));
                break;
            case "chapter" when t.Chapter!.IsPart:
                Text("title", "Title", t.Chapter.Title, false);
                info[0] = new("Kind", "Book part");
                info.Add(new("Number", t.Chapter.Number is { } pn ? $"Part {pn}" : "none"));
                info.Add(new("Chapters", string.Join(", ", repo.Book.ChaptersIn(t.Chapter).Select(c => c.DisplayTitle)) is { Length: > 0 } names ? names : "none yet"));
                note = "A book part: the chapters after it in the project tree are in it, up to the next part. The contents show its title above them. " +
                       "It draws no page of its own; the page that announces it is laid out in a chapter, like any art page. Its number is in its chapter.yaml.";
                break;
            case "chapter":
                Text("title", "Title", t.Chapter!.Title, false);
                info.Add(new("Part", Parts.Label(t.Chapter.Part)));
                if (t.Chapter.BookPart is { } inPart) info.Add(new("Book part", inPart.DisplayTitle));
                if (t.Chapter.Kind != PageKinds.Chapter) info.Add(new("Page", PageLabel(t.Chapter.Kind)));
                if (t.Chapter.HasText) info.Add(new("Sections", t.Chapter.Passages.Count.ToString()));
                note = PageNote(t.Chapter.Kind);
                break;
            case "section":
                Text("name", "Name", t.Section!.Name, false);
                Text("headline", "Headline", t.Section.Headline, true);
                Text("group", "Group", Projects.SectionGroups.Of(t.Section), true);
                info.Add(new("Blocks", t.Section.Blocks.Count.ToString()));
                info.Add(new("Chapter", t.Chapter!.DisplayTitle));
                break;
            case "passage":
                note = "This chapter is in the old passage layout; run domainsrc migrate to edit it here.";
                break;
            case "sidebar":
                Text("name", "Name", t.Sidebar!.Name, false);
                var boxes = theme.Presets.Values.Where(p => p.Kind == PresetKinds.Container && p.Name != "cell").Select(p => p.Name).Order().ToArray();
                fields.Add(new("preset", "Preset", "choice", boxes, t.Sidebar.Preset, null, null, true, false, "item"));
                info.Add(new("Blocks", t.Sidebar.BlockIds.Count.ToString()));
                info.Add(new("In", t.Section?.Name ?? "no section yet"));
                break;
            case "paragraph":
                var paras = theme.Presets.Values.Where(p => p.Kind == PresetKinds.Paragraph).Select(p => p.Name).Order().Prepend("").ToArray();
                fields.Add(new("preset", "Preset", "choice", paras, (t.Block as Paragraph)!.Style, "", "body text", true, true, "item"));
                break;
        }
        if (t.Block is not null && t.Kind != "sidebar")
        {
            info.Add(new("In", t.InBox is not null ? $"sidebar {t.Sidebar?.Name}" : $"section {t.Section?.Name}"));
            info.Add(new("Text in", $"{t.File}, line {t.Block.Line}"));
        }
        if (t.File is not null && t.Block is null) info.Add(new("File", t.File));

        // The book's details (its title, byline and code, the system's name and version, the
        // copyright line), which the covers and the title page print, with the publication and
        // with every page of the covers and front matter, so they're filled in where they show.
        if (t.Kind == "publication" || t.Kind == "chapter" && t.Chapter!.Part is Parts.Covers or Parts.Front)
            foreach (var rec in DetailRecords(repo))
                foreach (var f in rec.Schema.Fields.Where(f => f.Name != "id" && f.Type is "string" or "text"))
                    fields.Add(new($"record:{rec.Id}:{f.Name}", DetailLabel(rec, f.Name), "text", null, rec.Get(f.Name), null, null, true, false, "details"));

        // The print page (Matt, 2026-12-27): its margins, columns' gap, header, footer and page
        // numbers, one setting for the whole print version, saved with the print context in theme.yaml.
        if (t.Kind == "publication" && Rendering.Display.PrintContext(theme) is { } print)
            foreach (var setting in Rendering.PrintLayout.Settings)
            {
                var mine = print.Settings.TryGetValue(setting.Key, out var v) && v.Trim().Length > 0 ? v.Trim() : null;
                fields.Add(new($"print:{setting.Key}", setting.Label, setting.Choices is null ? "text" : "choice", setting.Choices, mine,
                               Rendering.PrintLayout.Defaults[setting.Key], $"the print page's default ({print.Label})", true, mine is not null, "print"));
            }

        // A book part has no formatting of its own yet: nothing it draws would take it.
        bool owns = t.Kind is "publication" or "chapter" or "section" or "sidebar" && !(t.Kind == "chapter" && t.Chapter!.IsPart);
        bool shows = owns || t.Kind is "paragraph" or "list" or "table";
        if (shows)
        {
            var (levels, own) = Chain(repo, t);
            bool pageBox = t.Kind == "section" && t.Chapter is { } pc && PageKinds.LaidOut.Contains(pc.Kind);
            bool opens = t.Kind == "publication" || t.Kind == "chapter" && t.Chapter is { IsMain: true };
            // Art goes on a box: a section, a sidebar, or a laid-out page as a whole (Matt, 2026-12-31).
            bool artHere = t.Kind is "section" or "sidebar" || t.Kind == "chapter" && PageKinds.LaidOut.Contains(t.Chapter!.Kind);
            // An art box anywhere takes a height and keeps its text to its top, middle or bottom, as a page box does.
            bool artBox = t.Kind is "section" or "sidebar" && Rendering.Art.Of(levels[0].Values) is not null;
            foreach (var prop in Formats.All.Where(p => (!p.PageBox || pageBox || artBox) && (!p.Opening || opens) && (!p.Art || artHere) &&
                                                        (p.On is null || owns && p.OfferedOn(t.Kind == "passage" ? "section" : t.Kind))))
            {
                // Box properties stay on the box they're set on: only the item and its preset count.
                var reach = prop.PassesDown ? levels : levels.Take(own).ToList();
                string? mine = null;
                IEnumerable<Level> rest = reach;
                if (owns)
                {
                    mine = levels[0].Values.GetValueOrDefault(prop.Key);
                    rest = reach.Skip(1);
                }
                var (value, from) = Resolve(repo, prop, rest);
                fields.Add(new(prop.Key, prop.Label, prop.Type, prop.Type == "role" ? theme.Roles.Keys.ToArray() : prop.Choices,
                               mine, value ?? Rendering.Art.Default(prop.Key), value is null && Rendering.Art.Default(prop.Key) is not null ? "the art box's default" : from,
                               owns, owns && mine is not null, prop.Art ? "art" : "format"));
            }
            if (!owns) note = "A block takes its formatting from its preset and the section it's in; change it there.";
        }
        else if (t.Kind is "headline" or "header")
            note = $"Headings take their font from the {t.Kind} role in the Format tab.";
        var preset = t.Sidebar is not null && t.Kind == "sidebar" ? t.Sidebar.Preset
                   : t.Block is Paragraph { Style: { } ps } ? ps
                   : t.Block is Container { IdLine: >= 0 } tb ? tb.Name : null;
        return new ItemProps(t.Kind, t.Id, t.Name, t.File, info, fields, note, preset);
    }

    /// <summary>The types whose records are the book's details, in the order the panel lists them.</summary>
    static readonly string[] DetailTypes = ["product", "ruleset"];

    static IEnumerable<Data.Record> DetailRecords(SourceRepo repo) =>
        DetailTypes.SelectMany(type => repo.Data.OfType(type));

    static string DetailLabel(Data.Record rec, string field) =>
        (rec.Schema.Type, field) switch
        {
            ("product", "name") => "Book title",
            ("ruleset", "name") => "System name",
            (_, "name") => rec.Schema.Label,
            _ => $"{rec.Schema.Label} {field.Replace('_', ' ')}",
        };

    static string PageLabel(string kind) => kind switch
    {
        PageKinds.Page => "a laid-out page",
        PageKinds.Art => "full-page art",
        PageKinds.Contents => "table of contents",
        PageKinds.Glossary => "glossary",
        PageKinds.Index => "index",
        PageKinds.Cover => "front cover",
        PageKinds.Spine => "spine",
        _ => kind,
    };

    static string? PageNote(string kind) => kind switch
    {
        PageKinds.Page => "One printed page. Each section is a box on it: pick one to set its Height (auto, fill, or a share like 67%) and its Vertical align. Art under Art fills the page behind its boxes.",
        PageKinds.Cover => "The front cover, drawn in the cover preset. Each section is a box on it, with a Height and Vertical align like the title page's.",
        PageKinds.Spine => "The spine, drawn lying flat and standing on a shelf in the preview. Each section is a box along it, with a Height (a share of its length) and Vertical align (top is its top end on a shelf), like the cover's; the spine preset sets its colors, font and thickness.",
        PageKinds.Art => "A page like any other, with full-page art: set its picture under Art, and write sections on it as boxes over the art, each with a Height and Vertical align. A placeholder stands in until the picture is there.",
        PageKinds.Contents => "Built from the chapters and their sections every time the page is drawn, with a place for each page number. The numbers come with the print renderer (docs/LATER.md).",
        PageKinds.Glossary => "Built from every glossary entry the text links to, grouped by kind. Entries are edited in the Records tab.",
        PageKinds.Index => "A placeholder for now. The index is planned for later (docs/LATER.md).",
        _ => null,
    };

    static string Label(string kind) => kind switch
    {
        "publication" => "Publication",
        "chapter" => "Chapter",
        "section" => "Section",
        "passage" => "Passage (old layout)",
        "sidebar" => "Sidebar",
        "statblock" => "Stat block",
        _ => char.ToUpperInvariant(kind[0]) + kind[1..],
    };

    /// <summary>
    /// Sets one property, or takes the item's own value away when <paramref name="value"/> is null,
    /// so it inherits again. Returns a line saying what changed.
    /// </summary>
    public static string Set(string root, string id, string key, string? value)
    {
        var repo = SourceRepo.Load(root);
        var t = Find(repo, id) ?? throw new BlockEditException($"There's nothing with the ID {id}.");
        var path = t.File is null ? null : Path.Combine(root, t.File);
        if (value is not null) value = value.Trim();

        if (key.StartsWith("record:"))
        {
            var parts = key.Split(':');
            if (parts.Length != 3 || !repo.Data.TryGet(parts[1], out var rec) || !DetailTypes.Contains(rec.Schema.Type))
                throw new BlockEditException($"{key} isn't one of the book's details.");
            if (parts[2] == "name" && value is not { Length: > 0 }) throw new BlockEditException($"{rec.Schema.Label} can't be empty.");
            Data.RecordEditor.Set(root, rec.Id, parts[2], value is { Length: > 0 } ? value : null);
            return $"{DetailLabel(rec, parts[2])} set to {value}";
        }

        if (key.StartsWith("print:"))
        {
            var setting = key["print:".Length..];
            if (t.Kind != "publication") throw new BlockEditException("The print page's settings are the publication's.");
            if (value is { Length: 0 }) value = null;
            if (value is not null && Rendering.PrintLayout.Problem(setting, value) is { } bad) throw new BlockEditException(bad);
            var label = Rendering.PrintLayout.Settings.First(s => s.Key == setting).Label;
            var themePath = Path.Combine(root, "theme.yaml");
            var yaml = File.ReadAllText(themePath);
            var context = Rendering.Display.PrintContext(repo.Theme);
            if (context is null)
            {
                // No printed page yet: the hardcover page, at the size the book has used so far.
                if (value is null) return $"{label} is the default already";
                yaml = ThemeFile.AddItem(yaml, "contexts", "hardcover", new Dictionary<string, string> { ["label"] = "Hardcover page", ["width"] = "816", ["height"] = "1056" });
            }
            yaml = ThemeFile.SetProps(yaml, "contexts", context?.Name ?? "hardcover", new Dictionary<string, string?> { [setting] = value });
            File.WriteAllText(themePath, yaml, new System.Text.UTF8Encoding(false));
            return value is null ? $"{label} back to its default, {Rendering.PrintLayout.Defaults[setting]}" : $"{label} set to {value}";
        }

        if (Formats.Find(key) is { } prop)
        {
            if (t.Kind is not ("publication" or "chapter" or "section" or "sidebar"))
                throw new BlockEditException($"A {t.Kind} takes its formatting from its preset and its section; change it there.");
            if (!prop.OfferedOn(t.Kind))
                throw new BlockEditException($"{prop.Label} isn't set on a {t.Kind}.");
            if (value is { Length: 0 }) value = null;
            if (value is not null && Formats.Problem(repo.Theme, key, value) is { } problem) throw new BlockEditException(problem);
            YamlLines.SetNested(path!, "format", key, value);
            return value is null ? $"{t.Name}: {prop.Label} now inherited" : $"{t.Name}: {prop.Label} set to {value}";
        }

        string Need(string label) => value is { Length: > 0 } v ? v : throw new BlockEditException($"{label} can't be empty.");
        switch (t.Kind, key)
        {
            case ("publication" or "chapter", "title"):
                YamlLines.SetTop(path!, "title", Need("The title"));
                return $"Title set to {value}";
            case ("section" or "sidebar", "name"):
                YamlLines.SetTop(path!, "name", Need("The name"));
                return $"Renamed {t.Name} to {value}";
            case ("section", "group"):
                YamlLines.SetTop(path!, "group", value is { Length: > 0 } ? value : null);
                return value is { Length: > 0 } ? $"{t.Name} is in the group {value}" : $"{t.Name} is in no group";
            case ("section", "headline"):
                YamlLines.SetTop(path!, "headline", value is { Length: > 0 } ? value : null);
                return value is { Length: > 0 } ? $"{t.Name}: headline set" : $"{t.Name}: headline taken off";
            case ("sidebar", "preset"):
                if (!repo.Theme.Presets.TryGetValue(Need("The preset"), out var box) || box.Kind != PresetKinds.Container || box.Name == "cell")
                    throw new BlockEditException($"{value} isn't a box preset.");
                YamlLines.SetTop(path!, "preset", value);
                return $"{t.Name} now uses {value}";
            case ("paragraph", "preset"):
            {
                var markup = BlockEditor.Markup(t.Section!, t.Block!);
                markup = StyleTag().Replace(markup, "", 1);
                if (value is { Length: > 0 })
                {
                    if (!repo.Theme.Presets.TryGetValue(value, out var para) || para.Kind != PresetKinds.Paragraph)
                        throw new BlockEditException($"{value} isn't a paragraph preset.");
                    markup = $"[{value}] " + markup;
                }
                BlockEditor.Save(root, id, markup);
                return value is { Length: > 0 } ? $"{id} now uses {value}" : $"{id} is body text again";
            }
        }
        throw new BlockEditException($"A {t.Kind} has no property {key} to change here.");
    }
}
