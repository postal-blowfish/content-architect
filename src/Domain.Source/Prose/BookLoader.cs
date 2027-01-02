using Domain.Source.Styling;

namespace Domain.Source.Prose;

/// <summary>
/// Loads the publication: text/publication.yaml (text/book.yaml before migrate), each chapter's
/// chapter.yaml, and its text in one of two layouts:
/// <list type="bullet">
/// <item>sections (Milestone 3): paragraphs.txt holds every block with its ID, and each file in
/// sections/ lists its blocks' IDs in order; a sidebar file in sidebars/ is a container preset
/// and its blocks, placed where a section lists its ID;</item>
/// <item>passages (the first layout, still read so old releases load for patch notes): .passage
/// files in the order chapter.yaml lists them.</item>
/// </list>
/// </summary>
public static class BookLoader
{
    public const string ParagraphsFile = "paragraphs.txt";

    public static string? PublicationPath(string root)
    {
        var pub = Path.Combine(root, "text", "publication.yaml");
        if (File.Exists(pub)) return pub;
        var old = Path.Combine(root, "text", "book.yaml");
        return File.Exists(old) ? old : null;
    }

    public static Book Load(string root, DiagnosticBag diags)
    {
        var bookPath = PublicationPath(root) ?? Path.Combine(root, "text", "publication.yaml");
        var bookRel = Paths.Rel(root, bookPath);
        var map = Yaml.TryLoadFile(bookPath, bookRel, diags) ?? new();
        if (File.Exists(Path.Combine(root, "text", "publication.yaml")) && File.Exists(Path.Combine(root, "text", "book.yaml")))
            diags.Warn("text/book.yaml", 0, "text/publication.yaml replaces book.yaml, so this file is ignored.");
        foreach (var key in map.Keys.Where(k => k is not ("id" or "title" or "format") && !Parts.All.Contains(k) && map[k] is List<object?>))
            diags.Warn(bookRel, 0, $"{key}: isn't one of the publication's parts ({string.Join(", ", Parts.All)}), so its folders aren't loaded.");
        var book = new Book { Id = map.Str("id") ?? "book", Title = map.Str("title") ?? "", File = bookRel, Format = Formats.Of(map) };

        Chapter? bookPart = null;   // the book part the chapters being read are in
        foreach (var part in Parts.All)
        foreach (var folder in map.StrList(part))
        {
            var dir = Path.Combine(root, "text", folder);
            var chapterPath = Path.Combine(dir, "chapter.yaml");
            var chapterRel = Paths.Rel(root, chapterPath);
            if (!File.Exists(chapterPath))
            {
                diags.Error(bookRel, 0, $"Chapter folder text/{folder} has no chapter.yaml.");
                continue;
            }
            var cm = Yaml.TryLoadFile(chapterPath, chapterRel, diags);
            if (cm is null) continue;

            int? number = int.TryParse(cm.Str("number"), out var n) ? n : null;
            var kind = cm.Str("kind") ?? PageKinds.Chapter;
            if (!PageKinds.All.Contains(kind))
                diags.Error(chapterRel, 0, $"kind {kind} isn't one of {string.Join(", ", PageKinds.All)}.");
            bool sections = cm.ContainsKey("sections");
            if (sections && cm.ContainsKey("passages"))
                diags.Error(chapterRel, 0, "A chapter lists either sections or passages, not both.");
            var chapter = new Chapter
            {
                Id = cm.Str("id") ?? $"chapter.{folder}",
                Number = number,
                Title = cm.Str("title") ?? folder,
                Folder = folder,
                File = chapterRel,
                ParagraphsFile = sections ? Paths.Rel(root, Path.Combine(dir, ParagraphsFile)) : null,
                Format = Formats.Of(cm),
                Part = part,
                Kind = kind,
                Fields = cm,
            };
            if (cm.Str("id") is null) diags.Error(chapterRel, 0, "Chapter has no id.");
            if (cm.Str("title") is null) diags.Error(chapterRel, 0, "Chapter has no title.");
            // A book part heads the chapters after it in the chapters: list, up to the next one.
            if (chapter.IsPart)
            {
                if (part == Parts.Main) bookPart = chapter;
                else diags.Error(chapterRel, 0, $"A book part goes in the chapters: list, where it heads the chapters after it; this one is in {part}:.");
                if (sections || cm.ContainsKey("passages")) diags.Warn(chapterRel, 0, "A book part has no text of its own, so its sections aren't loaded. Its page is laid out in a chapter, like any art page.");
            }
            else if (chapter.IsMain) chapter.BookPart = bookPart;

            if (!chapter.HasText) { book.All.Add(chapter); continue; }   // drawn from the project: no text of its own
            if (sections) LoadSections(root, dir, chapter, cm.StrList("sections"), diags);
            else LoadPassages(root, dir, chapter, cm.StrList("passages"), diags);
            book.All.Add(chapter);
        }
        foreach (var bp in book.BookParts.Where(bp => book.ChaptersIn(bp).Count == 0))
            diags.Warn(bp.File, 0, $"{bp.DisplayTitle} has no chapters after it yet, so it heads nothing.");
        return book;
    }

    static void LoadPassages(string root, string dir, Chapter chapter, List<string> listed, DiagnosticBag diags)
    {
        foreach (var name in listed)
        {
            var path = Path.Combine(dir, name + ".passage");
            var rel = Paths.Rel(root, path);
            if (!File.Exists(path))
            {
                diags.Error(chapter.File, 0, $"Passage {name} is listed but {rel} does not exist.");
                continue;
            }
            var passage = PassageParser.Parse(File.ReadAllText(path), rel, path, diags);
            passage.Chapter = chapter;
            chapter.Passages.Add(passage);
        }
        foreach (var extra in Directory.GetFiles(dir, "*.passage").Select(Path.GetFileNameWithoutExtension))
            if (!listed.Contains(extra!))
                diags.Warn(chapter.File, 0, $"{extra}.passage is in the folder but not in the passage order, so it is not built.");
    }

    static void LoadSections(string root, string dir, Chapter chapter, List<string> listed, DiagnosticBag diags)
    {
        var paraPath = Path.Combine(dir, ParagraphsFile);
        var paraRel = chapter.ParagraphsFile!;
        string[] lines = [];
        List<Block> blocks = [];
        if (File.Exists(paraPath))
        {
            lines = File.ReadAllText(paraPath).Replace("\r\n", "\n").Split('\n');
            blocks = PassageParser.ParseBody(lines, paraRel, diags);
        }
        else if (listed.Count > 0)
        {
            diags.Error(chapter.File, 0, $"The chapter lists sections, so it needs {paraRel} for their text.");
        }

        // Top-level blocks by ID. Blocks inside a container (a table's cells) go with their container.
        var top = new Dictionary<string, Block>();
        foreach (var b in blocks.Where(b => b.Id is not null))
            top.TryAdd(b.Id!, b);   // a repeated ID is reported by the index
        var nested = new HashSet<string>(blocks.OfType<Container>().SelectMany(Inner).Where(b => b.Id is not null).Select(b => b.Id!));
        var used = new Dictionary<string, string>();   // block ID -> the file that lists it

        Passage NewPassage(string id, string? sectionRel, Dictionary<string, object?> fields, string name) => new()
        {
            Id = id, File = paraRel, FullPath = paraPath, Lines = lines, FrontMatter = fields,
            Chapter = chapter, SectionFile = sectionRel, Name = name, Headline = fields.Str("headline"),
            Format = Formats.Of(fields),
        };

        // Sidebars first, so sections can place them.
        var sidebars = new Dictionary<string, Sidebar>();
        var sideDir = Path.Combine(dir, "sidebars");
        if (Directory.Exists(sideDir))
            foreach (var path in Directory.GetFiles(sideDir, "*.sidebar").Order())
            {
                var rel = Paths.Rel(root, path);
                var m = Yaml.TryLoadFile(path, rel, diags);
                if (m is null) continue;
                if (m.Str("id") is not { } sid) { diags.Error(rel, 0, "Sidebar has no id."); continue; }
                var sb = new Sidebar { Id = sid, File = rel, Name = m.Str("name") ?? Path.GetFileNameWithoutExtension(path), Preset = m.Str("preset") ?? "sidebar", Fields = m, Format = Formats.Of(m) };
                sb.BlockIds.AddRange(m.StrList("blocks"));
                if (!sidebars.TryAdd(sid, sb)) { diags.Error(rel, 0, $"Sidebar ID {sid} is used by another sidebar file too."); continue; }
                chapter.Sidebars.Add(sb);
            }

        List<Block> Resolve(IEnumerable<string> ids, string file, bool allowSidebars)
        {
            var result = new List<Block>();
            foreach (var id in ids)
            {
                if (used.TryGetValue(id, out var other))
                {
                    diags.Error(file, 0, $"{id} is already listed in {other}; a block belongs to one section or sidebar.");
                    continue;
                }
                if (allowSidebars && sidebars.TryGetValue(id, out var sb))
                {
                    used[id] = file;
                    var box = new Container { Name = sb.Preset, Id = sb.Id, Line = 0, IdLine = -1, Format = sb.Format };
                    box.Children.AddRange(Resolve(sb.BlockIds, sb.File, allowSidebars: false));
                    result.Add(box);
                    continue;
                }
                if (top.TryGetValue(id, out var block))
                {
                    used[id] = file;
                    result.Add(block);
                }
                else if (nested.Contains(id))
                    diags.Error(file, 0, $"{id} sits inside a box in {paraRel}; list the box's ID instead.");
                else
                    diags.Error(file, 0, $"{id} isn't a paragraph in {paraRel}" + (sidebars.ContainsKey(id) ? " (a sidebar can't hold a sidebar)." : "."));
            }
            return result;
        }

        foreach (var name in listed)
        {
            var path = Path.Combine(dir, "sections", name + ".section");
            var rel = Paths.Rel(root, path);
            if (!File.Exists(path))
            {
                diags.Error(chapter.File, 0, $"Section {name} is listed but {rel} does not exist.");
                continue;
            }
            var m = Yaml.TryLoadFile(path, rel, diags);
            if (m is null) continue;
            if (m.Str("id") is not { } id) diags.Error(rel, 0, "Section has no id.");
            var passage = NewPassage(m.Str("id") ?? "", rel, m, m.Str("name") ?? name);
            passage.Blocks.AddRange(Resolve(m.StrList("blocks"), rel, allowSidebars: true));
            chapter.Passages.Add(passage);
        }
        var sectionDir = Path.Combine(dir, "sections");
        if (Directory.Exists(sectionDir))
            foreach (var extra in Directory.GetFiles(sectionDir, "*.section").Select(Path.GetFileNameWithoutExtension))
                if (!listed.Contains(extra!))
                    diags.Warn(chapter.File, 0, $"sections/{extra}.section is in the folder but not in the chapter's section order, so it is not built.");
        foreach (var sb in chapter.Sidebars.Where(s => !used.ContainsKey(s.Id)))
            diags.Warn(sb.File, 0, $"No section places sidebar {sb.Id}, so it is not built.");

        // What nothing lists: the check reports it, and check (without --no-fix) places it.
        var loose = NewPassage("", null, new(), "(not in any section)");
        loose.Blocks.AddRange(blocks.Where(b => b is not Comment && (b.Id is null || !used.ContainsKey(b.Id))));
        chapter.Loose = loose;
    }

    static IEnumerable<Block> Inner(Container c) =>
        c.Children.Concat(c.Children.OfType<Container>().SelectMany(Inner));
}
