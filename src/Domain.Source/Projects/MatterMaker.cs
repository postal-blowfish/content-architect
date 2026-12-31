using System.Text;
using Domain.Source.Checking;
using Domain.Source.Prose;

namespace Domain.Source.Projects;

/// <summary>
/// The standard covers, front matter and back matter (Matt, 2026-12-26), added to a project that
/// lacks them: the front cover and spine; the inside cover's art, the title page and the table of
/// contents; and an appendix, the glossary, the index and the credits. Each page is a folder
/// under text/ like a chapter, named in publication.yaml's covers:, front: or back: list, so it's
/// edited apart from the chapters. A page already there (by folder) is left as it is.
/// </summary>
public static class MatterMaker
{
    /// <summary>A box on a laid-out page: its section file's stem and name, its height and alignment, and its blocks' markup.</summary>
    sealed record Box(string Stem, string Name, string Height, string VerticalAlign, string[] Blocks);

    /// <param name="Format">The page's own format: settings, such as the inside cover's art.</param>
    sealed record Standard(string Part, string Folder, string Id, string Title, string Kind, Box[] Boxes, string Note, (string Key, string Value)[]? Format = null);

    static readonly Standard[] Pages =
    [
        new(Parts.Covers, "cover", "chapter.cover", "Front cover", PageKinds.Cover,
        [
            new("system", "System", "auto", "top", ["[cover-system] {ruleset.domain.name}"]),
            new("title", "Title", "fill", "middle", ["[cover-title] {product.core-codex.name}"]),
        ], "The front cover: each section is a box on it, drawn in the cover preset."),
        new(Parts.Covers, "spine", "chapter.spine", "Spine", PageKinds.Spine,
        [
            // Matt's layout (2026-12-26): the system against the top end and the title centered. The
            // two fill boxes share what the title leaves evenly, so the title sits at the middle.
            new("system", "System", "fill", "top", ["[spine-system] {ruleset.domain.name}"]),
            new("title", "Title", "auto", "middle", ["[spine-title] {product.core-codex.name}"]),
            new("code", "Code", "fill", "bottom", ["[spine-code] {product.core-codex.code}"]),
        ], "The spine: each section is a box along it (top to bottom on a shelf), with a height and a vertical align like the cover's."),
        // A page like any other (Matt, 2026-12-31), with full-page art: a placeholder until the
        // picture is in the book, and a box over it to write in.
        new(Parts.Front, "front-inside-cover", "chapter.inside-cover", "Inside cover", PageKinds.Page,
        [
            new("over-the-art", "Over the art", "fill", "bottom", []),
        ], "The inside cover: a page with full-page art (set under Art in its properties), and a box over the art to write in.",
            [("art", "art/inside-cover.png"), ("bleed", "all")]),
        new(Parts.Front, "front-title-page", "chapter.title-page", "Title page", PageKinds.Page,
        [
            new("title", "Title", "67%", "middle", ["[title] {product.core-codex.name}"]),
            new("byline", "Byline", "auto", "top", ["[byline] {product.core-codex.byline}"]),
            new("system-info", "System info", "fill", "middle",
            [
                "::: systeminfo\n[system] {ruleset.domain.name}\n\nVersion {ruleset.domain.revision}\n\nPublished {ruleset.domain.publish_date}\n:::",
            ]),
            new("copyright", "Copyright", "auto", "bottom", ["[copyright] {product.core-codex.copyright}"]),
        ], "The title page (Matt's layout, 2026-12-26): each section is a box on the page."),
        new(Parts.Front, "front-contents", "chapter.contents", "Contents", PageKinds.Contents, [],
            "The table of contents, built from the chapters and their sections."),
        new(Parts.Back, "back-appendix-a", "chapter.appendix-a", "Appendix A", PageKinds.Chapter,
        [
            new("opening", "Opening", "", "", ["Placeholder: an appendix reads like a chapter, with no number and no drop word. Add another after it from its right-click menu."]),
        ], "An appendix: written like any chapter, with no number or drop word."),
        new(Parts.Back, "back-glossary", "chapter.glossary", "Glossary", PageKinds.Glossary, [],
            "The glossary: every glossary entry the text links to."),
        new(Parts.Back, "back-index", "chapter.index", "Index", PageKinds.Index, [],
            "The index: a placeholder until the index is built (docs/LATER.md)."),
        new(Parts.Back, "back-credits", "chapter.credits", "Credits", PageKinds.Page,
        [
            new("credits", "Credits", "fill", "top", ["# Credits", "Placeholder: list everyone who worked on the book here."]),
        ], "The credits page."),
    ];

    /// <summary>
    /// The records the standard pages print from (the system, and the book with its copyright line), as
    /// schema and record files, each written only when it isn't there.
    /// </summary>
    static readonly (string Path, string Text)[] Records =
    [
        ("schemas/ruleset.yaml", """
            # Schema for ruleset records: the game system a book is written for, with its version.
            type: ruleset
            prefix: ruleset.
            folder: data/rulesets
            label: System
            fields:
              id:
                type: id
                required: true
              name:
                type: string
                required: true
                note: The system's name, as the title page and the spine print it.
              revision:
                type: string
                note: The rules version the book is printed from.
              publish_date:
                type: string
                note: When this version was published, as it reads on the title page.
            """),
        ("schemas/product.yaml", """
            # Schema for product records: one book of the line, with what its covers, spine and title page print about it.
            type: product
            prefix: product.
            folder: data/products
            label: Book
            fields:
              id:
                type: id
                required: true
              name:
                type: string
                required: true
                note: The book's title, as its cover, spine and title page print it.
              byline:
                type: string
                note: Who wrote it, as the title page prints it under the title.
              code:
                type: string
                note: The product code printed on the spine.
              copyright:
                type: string
                note: The book's copyright line, as the bottom of the title page prints it.
            """),
        ("data/rulesets/domain.yaml", "# Revision and date are placeholders until the first release.\nid: ruleset.domain\nname: Domain Roleplaying System\nrevision: 0.0 (placeholder)\npublish_date: not yet published (placeholder)\n"),
        ("data/products/core-codex.yaml", "# The byline and code are placeholders.\nid: product.core-codex\nname: Core Codex\nbyline: M. Rohner - Name2\ncode: CODE-000 (placeholder)\ncopyright: \"Copyright (year) (holder). Placeholder: write the copyright line here.\"\n"),
    ];

    /// <summary>Adds whichever standard pages and records are missing. Returns what was added, by name.</summary>
    public static List<string> AddStandard(string root)
    {
        var added = new List<string>();
        foreach (var (rel, text) in Records)
        {
            var path = Path.Combine(root, rel);
            if (File.Exists(path)) continue;
            Write(path, text.Replace("\r\n", "\n").TrimEnd('\n') + "\n");
            added.Add(rel);
        }

        var pub = BookLoader.PublicationPath(root) ?? throw new ProjectException("There's no text/publication.yaml to add the pages to.");
        var repo = SourceRepo.Load(root);
        var used = new SourceIndex(repo).AllIds();
        foreach (var part in new[] { Parts.Covers, Parts.Front, Parts.Back })
        {
            // Each new page goes after the standard page before it that's listed (first, when none is).
            string? after = null;
            foreach (var page in Pages.Where(p => p.Part == part))
            {
                if (Directory.Exists(Path.Combine(root, "text", page.Folder)) || used.Contains(page.Id))
                {
                    if (repo.Book.All.Any(c => c.Folder == page.Folder)) after = page.Folder;
                    continue;
                }
                MakePage(root, page, used);
                YamlLines.InsertInList(pub, part, page.Folder, after);
                after = page.Folder;
                added.Add($"{Parts.Label(part)}: {page.Title}");
            }
        }
        // A list made new comes after the others it follows: covers, front, chapters, back.
        OrderParts(pub);
        return added;
    }

    static void MakePage(string root, Standard page, HashSet<string> used)
    {
        var dir = Path.Combine(root, "text", page.Folder);
        var yaml = new StringBuilder($"# {page.Note}\nid: {page.Id}\ntitle: {SectionFiles.Scalar(page.Title)}\nkind: {page.Kind}\n");
        if (page.Boxes.Length > 0) yaml.Append("sections:\n").Append(string.Concat(page.Boxes.Select(b => $"  - {b.Stem}\n")));
        Write(Path.Combine(dir, "chapter.yaml"), yaml.ToString());
        foreach (var (key, value) in page.Format ?? []) YamlLines.SetNested(Path.Combine(dir, "chapter.yaml"), "format", key, value);
        if (page.Boxes.Length == 0) return;

        var slug = page.Id.Split('.').Last();
        var text = new StringBuilder();
        foreach (var box in page.Boxes)
        {
            var ids = new List<string>();
            text.Append($"<!-- Section: {box.Name} -->\n");
            foreach (var markup in box.Blocks)
            {
                var id = markup.StartsWith('#') ? Unique(used, $"h.{slug}.{box.Stem}") : IdWriter.RandomId(used, Random.Shared);
                used.Add(id);
                ids.Add(id);
                text.Append(WithIds(markup, id, used)).Append("\n\n");
            }
            var sectionPath = Path.Combine(dir, "sections", box.Stem + ".section");
            Write(sectionPath, SectionFiles.Write($"A box on {page.Title}: its blocks in reading order, by ID.\nThe text is in ../paragraphs.txt.",
                                                  [("id", Unique(used, $"passage.{slug}.{box.Stem}")), ("name", box.Name)], ids));
            if (box.Height.Length > 0) YamlLines.SetNested(sectionPath, "format", "height", box.Height);
            if (box.VerticalAlign.Length > 0) YamlLines.SetNested(sectionPath, "format", "vertical_align", box.VerticalAlign);
        }
        Write(Path.Combine(dir, BookLoader.ParagraphsFile), text.ToString().TrimEnd('\n') + "\n");
    }

    /// <summary>A block's markup with its ID at the end; a box gets its ID on its opening fence and each paragraph inside one of its own.</summary>
    static string WithIds(string markup, string id, HashSet<string> used)
    {
        if (!markup.StartsWith(":::")) return $"{markup} ^{id}";
        var lines = markup.Split('\n').ToList();
        lines[0] += $" ^{id}";
        for (int i = 1; i < lines.Count - 1; i++)
        {
            bool endsParagraph = lines[i].Trim().Length > 0 && (i + 1 == lines.Count - 1 || lines[i + 1].Trim().Length == 0);
            if (!endsParagraph) continue;
            var inner = IdWriter.RandomId(used, Random.Shared);
            used.Add(inner);
            lines[i] += $" ^{inner}";
        }
        return string.Join("\n", lines);
    }

    static string Unique(HashSet<string> used, string id)
    {
        var result = id;
        for (int n = 2; used.Contains(result); n++) result = $"{id}-{n}";
        used.Add(result);
        return result;
    }

    /// <summary>Puts publication.yaml's part lists in reading order (covers, front, chapters, back), keeping every other line.</summary>
    static void OrderParts(string pub)
    {
        var lines = File.ReadAllText(pub).Replace("\r\n", "\n").TrimEnd('\n').Split('\n').ToList();
        var blocks = new Dictionary<string, List<string>>();
        foreach (var part in Parts.All)
        {
            int head = lines.FindIndex(l => l.TrimEnd() == part + ":");
            if (head < 0) continue;
            int end = head + 1;
            while (end < lines.Count && (lines[end].StartsWith(' ') || lines[end].StartsWith('-'))) end++;
            blocks[part] = lines.GetRange(head, end - head);
            lines.RemoveRange(head, end - head);
        }
        while (lines.Count > 0 && lines[^1].Trim().Length == 0) lines.RemoveAt(lines.Count - 1);
        foreach (var part in Parts.All)
            if (blocks.TryGetValue(part, out var block)) lines.AddRange(block);
        File.WriteAllText(pub, string.Join("\n", lines) + "\n", new UTF8Encoding(false));
    }

    static void Write(string path, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text, new UTF8Encoding(false));
    }
}
