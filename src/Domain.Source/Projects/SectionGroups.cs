using Domain.Source.Checking;
using System.Text;
using Domain.Source.Prose;

namespace Domain.Source.Projects;

/// <summary>
/// Groups of sections in the project tree, and copies of several sections at once (Matt,
/// 2026-12-31: "group things up in the project tree, and/or select more than one item at a time
/// and copy the group", to block out a page per species: an art box section and a section with
/// the record's entry, duplicated, then the name and the record changed in each copy).
/// A group is only a name the sections share (group: in each section file), shown in the tree as
/// one fold round the run of sections that carry it. The book is drawn just as before: the
/// sections stay a flat list in the chapter, in their order.
/// </summary>
public static class SectionGroups
{
    /// <summary>A section's group, or null when it's in none.</summary>
    public static string? Of(Passage p) =>
        p.FrontMatter.TryGetValue("group", out var g) && g?.ToString() is { Length: > 0 } s ? s.Trim() : null;

    /// <summary>Puts sections into a group (one name for all of them); an empty name takes them out of theirs.</summary>
    public static void Set(string root, IEnumerable<string> sectionIds, string? name)
    {
        var repo = SourceRepo.Load(root);
        name = string.IsNullOrWhiteSpace(name) ? null : name.Trim();
        foreach (var id in sectionIds.Distinct())
        {
            var (_, section) = Find(repo, id);
            YamlLines.SetTop(Path.Combine(root, section.SectionFile!), "group", name);
        }
    }

    /// <summary>Renames a group in a chapter: every section carrying the old name takes the new one.</summary>
    public static void Rename(string root, string chapterId, string from, string to)
    {
        if (string.IsNullOrWhiteSpace(to)) throw new ProjectException("Give the group a name.");
        var repo = SourceRepo.Load(root);
        var chapter = repo.Book.All.FirstOrDefault(c => c.Id == chapterId) ?? throw new ProjectException($"There's no chapter {chapterId}.");
        var ids = chapter.Passages.Where(p => Of(p) == from).Select(p => p.Id).ToList();
        if (ids.Count == 0) throw new ProjectException($"{chapter.DisplayTitle} has no group {from}.");
        Set(root, ids, to);
    }

    /// <summary>
    /// Copies sections, all of one chapter, after the last of them: each with its name and " copy",
    /// its format (its art too) and its group, and every block in it (a sidebar's too) written
    /// again with new IDs. A group copied whole becomes a new group of its own ("Drakeborn copy").
    /// Returns the new sections' IDs in order.
    /// </summary>
    public static List<string> Duplicate(string root, IReadOnlyList<string> sectionIds)
    {
        if (sectionIds.Count == 0) throw new ProjectException("Pick the sections to copy.");
        var repo = SourceRepo.Load(root);
        var found = sectionIds.Distinct().Select(id => Find(repo, id)).ToList();
        var chapter = found[0].Chapter;
        if (found.Any(f => f.Chapter != chapter)) throw new ProjectException("Copy sections from one chapter at a time.");
        if (!chapter.UsesSections || chapter.ParagraphsFile is null) throw new ProjectException($"{chapter.DisplayTitle} is in the old passage layout; run domainsrc migrate first.");
        var sections = found.Select(f => f.Section).OrderBy(s => chapter.Passages.IndexOf(s)).ToList();

        var used = new SourceIndex(repo).AllIds();
        var cslug = chapter.Id.Split('.').Last();
        var dir = Path.Combine(root, "text", chapter.Folder);
        var taken = new HashSet<string>(Directory.Exists(Path.Combine(dir, "sections"))
            ? Directory.GetFiles(Path.Combine(dir, "sections"), "*.section").Select(f => Path.GetFileNameWithoutExtension(f)!) : []);
        var sidebarStems = new HashSet<string>(Directory.Exists(Path.Combine(dir, "sidebars"))
            ? Directory.GetFiles(Path.Combine(dir, "sidebars"), "*.sidebar").Select(f => Path.GetFileNameWithoutExtension(f)!) : []);
        var groups = chapter.Passages.Select(Of).OfType<string>().ToHashSet();
        var newGroup = new Dictionary<string, string>();
        // A group copied whole (every section of it picked) gets a new group; a part of one stays in its group.
        foreach (var g in sections.Select(Of).OfType<string>().Distinct())
            if (chapter.Passages.Where(p => Of(p) == g).All(sections.Contains))
                newGroup[g] = Unique($"{g} copy", n => groups.Contains(n), " ");

        var text = new StringBuilder();
        var created = new List<(string Stem, string Id)>();
        foreach (var s in sections)
        {
            var name = s.Name.Length > 0 ? $"{s.Name} copy" : "Section copy";
            var stem = Unique(ProjectMaker.Slug(name), taken.Contains, "-");
            taken.Add(stem);
            var id = Unique($"passage.{cslug}.{stem}", used.Contains, "-");
            used.Add(id);
            text.Append($"\n<!-- Section: {name} -->\n");
            var blockIds = new List<string>();
            foreach (var b in s.Blocks)
            {
                if (b is Container { IdLine: < 0 } box && chapter.Sidebars.FirstOrDefault(x => x.Id == box.Id) is { } sidebar)
                {
                    var sid = IdWriter.RandomId(used, Random.Shared);
                    used.Add(sid);
                    var inner = new List<string>();
                    foreach (var child in box.Children)
                        inner.AddRange(Copy(s, child, used, text));
                    var sname = $"{sidebar.Name} copy";
                    var sstem = Unique(ProjectMaker.Slug(sname), sidebarStems.Contains, "-");
                    sidebarStems.Add(sstem);
                    var spath = Path.Combine(dir, "sidebars", sstem + ".sidebar");
                    Directory.CreateDirectory(Path.GetDirectoryName(spath)!);
                    File.WriteAllText(spath, SectionFiles.Write($"The {sidebar.Preset} box in {name}. Its paragraphs are in ../paragraphs.txt.",
                        [("id", sid), ("name", sname), ("preset", sidebar.Preset)], inner), new UTF8Encoding(false));
                    foreach (var (k, v) in sidebar.Format) YamlLines.SetNested(spath, "format", k, v);
                    blockIds.Add(sid);
                }
                else if (b.Id is not null && b is not Comment)
                    blockIds.AddRange(Copy(s, b, used, text));
            }
            var fields = new List<(string, string)> { ("id", id), ("name", name) };
            if (s.Headline is { Length: > 0 } headline) fields.Add(("headline", headline));
            if (Of(s) is { } g) fields.Add(("group", newGroup.GetValueOrDefault(g, g)));
            var path = Path.Combine(dir, "sections", stem + ".section");
            File.WriteAllText(path, SectionFiles.Write($"Section of {chapter.DisplayTitle}: its blocks in reading order, by ID.\nThe text is in ../paragraphs.txt.\nCopied from {s.Name}.",
                fields, blockIds), new UTF8Encoding(false));
            foreach (var (k, v) in s.Format) YamlLines.SetNested(path, "format", k, v);
            created.Add((stem, id));
        }

        // The copies' text goes after the last copied section's text, so the file stays in reading order.
        var last = sections[^1];
        var paraPath = Path.Combine(root, chapter.ParagraphsFile);
        var lines = File.Exists(paraPath) ? File.ReadAllText(paraPath).Replace("\r\n", "\n").TrimEnd('\n').Split('\n').ToList() : [];
        var ends = last.AllBlocks().Where(b => b is not Container { IdLine: < 0 } && b.Line > 0).Select(b => b.EndLine + 1).ToList();
        int at = ends.Count > 0 ? ends.Max() : lines.Count;
        lines.InsertRange(Math.Min(at, lines.Count), text.ToString().TrimEnd('\n').Split('\n'));
        File.WriteAllText(paraPath, string.Join("\n", lines) + "\n", new UTF8Encoding(false));

        var after = Path.GetFileNameWithoutExtension(last.SectionFile!);
        foreach (var (stem, _) in created)
        {
            YamlLines.InsertInList(Path.Combine(root, chapter.File), "sections", stem, after);
            after = stem;
        }
        return created.Select(c => c.Id).ToList();
    }

    /// <summary>A block's markup, written again with new IDs into the text being built. Returns its new IDs.</summary>
    static List<string> Copy(Passage from, Block b, HashSet<string> used, StringBuilder text)
    {
        var (markup, ids) = BlockEditor.WithIds(BlockEditor.StripAllIds(BlockEditor.Markup(from, b)), used, null);
        text.Append('\n').Append(markup).Append('\n');
        return ids;
    }

    static (Chapter Chapter, Passage Section) Find(SourceRepo repo, string id)
    {
        foreach (var c in repo.Book.All)
            if (c.Passages.FirstOrDefault(p => p.Id == id && p.IsSection) is { } s) return (c, s);
        throw new ProjectException($"There's no section {id}.");
    }

    static string Unique(string start, Func<string, bool> taken, string joiner)
    {
        var result = start;
        for (int n = 2; taken(result); n++) result = $"{start}{joiner}{n}";
        return result;
    }
}
