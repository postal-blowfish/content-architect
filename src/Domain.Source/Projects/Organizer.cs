using Domain.Source.Checking;
using Domain.Source.Prose;

namespace Domain.Source.Projects;

/// <summary>
/// Arranging the publication from the editor's menus: new chapters, sections and sidebars,
/// moving chapters and sections up and down or to another chapter, folding a section into the
/// one before it, and taking out an empty chapter. Every change is plain edits to the YAML lists
/// and text files, as if made by hand.
/// </summary>
public static class Organizer
{
    static Chapter ChapterOf(SourceRepo repo, string id) =>
        repo.Book.All.FirstOrDefault(c => c.Id == id) ?? throw new ProjectException($"There's no chapter {id}.");

    static (Chapter Chapter, Passage Section, int Index) SectionOf(SourceRepo repo, string id)
    {
        foreach (var c in repo.Book.All)
            for (int i = 0; i < c.Passages.Count; i++)
                if (c.Passages[i].Id == id)
                {
                    if (!c.Passages[i].IsSection) throw new ProjectException($"{c.DisplayTitle} is in the old passage layout; run domainsrc migrate first.");
                    return (c, c.Passages[i], i);
                }
        throw new ProjectException($"There's no section {id}.");
    }

    static string Stem(Passage p) => Path.GetFileNameWithoutExtension(p.SectionFile!);
    static string PubPath(SourceRepo repo) => Path.Combine(repo.Root, repo.Book.File);

    /// <summary>Adds a chapter after <paramref name="afterId"/> (or last), with one section to write in. Returns its ID.</summary>
    public static string NewChapter(string root, string title, string? afterId)
    {
        if (string.IsNullOrWhiteSpace(title)) throw new ProjectException("Give the chapter a title.");
        var repo = SourceRepo.Load(root);
        var slug = ProjectMaker.Slug(title);
        var used = new SourceIndex(repo).AllIds();
        var id = $"chapter.{slug}";
        for (int n = 2; used.Contains(id); n++) id = $"chapter.{slug}-{n}";
        // A chapter added after a back matter page (another appendix) joins the back matter, with
        // no number; one added from the covers or front matter opens the chapters.
        var afterChapter = afterId is null ? null : ChapterOf(repo, afterId);
        var part = afterChapter?.Part == Parts.Back ? Parts.Back : Parts.Main;
        int? number = part == Parts.Main ? repo.Book.Chapters.Count(c => c.Number is not null) + 1 : null;
        var folder = number is { } num ? $"ch{num:00}-{slug}" : $"back-{slug}";
        for (int n = 2; Directory.Exists(Path.Combine(root, "text", folder)); n++) folder = (number is { } nn ? $"ch{nn:00}-{slug}" : $"back-{slug}") + $"-{n}";
        var cslug = id.Split('.').Last();
        var header = $"sec.{cslug}.opening";
        while (used.Contains(header)) header += "-1";
        ProjectMaker.NewChapterFiles(root, folder, id, number, title.Trim(), "opening", "Opening", header);
        var after = afterChapter is null ? repo.Book.All.LastOrDefault(c => c.Part == Parts.Main)?.Folder
                  : afterChapter.Part == part ? afterChapter.Folder : null;
        YamlLines.InsertInList(PubPath(repo), part, folder, after);
        // Every chapter starts with its opener (Matt, 2026-12-27): its title, across the page.
        ChapterOpeners.Add(root, id);
        return id;
    }

    /// <summary>
    /// Adds a book part (Matt, 2027-01-01) after <paramref name="afterId"/> (or last in the
    /// chapters): a folder with a chapter.yaml of kind part, its title and the next part number.
    /// The chapters after it, up to the next part, are in it. Returns its ID.
    /// </summary>
    public static string NewPart(string root, string title, string? afterId)
    {
        if (string.IsNullOrWhiteSpace(title)) throw new ProjectException("Give the part a title.");
        var repo = SourceRepo.Load(root);
        var afterChapter = afterId is null ? null : ChapterOf(repo, afterId);
        if (afterChapter is not null && afterChapter.Part != Parts.Main)
            throw new ProjectException($"A part goes among the chapters, and {afterChapter.Title} is in the {Parts.Label(afterChapter.Part).ToLowerInvariant()}.");
        var slug = ProjectMaker.Slug(title);
        var used = new SourceIndex(repo).AllIds();
        var id = $"part.{slug}";
        for (int n = 2; used.Contains(id); n++) id = $"part.{slug}-{n}";
        int number = repo.Book.BookParts.Select(p => p.Number ?? 0).DefaultIfEmpty(0).Max() + 1;
        var folder = $"part{number}-{slug}";
        for (int n = 2; Directory.Exists(Path.Combine(root, "text", folder)); n++) folder = $"part{number}-{slug}-{n}";
        var dir = Path.Combine(root, "text", folder);
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "chapter.yaml"),
            "# A book part: the chapters after it in publication.yaml, up to the next part, are in it.\n" +
            $"id: {id}\nkind: {PageKinds.Part}\nnumber: {number}\ntitle: {SectionFiles.Scalar(title.Trim())}\n",
            new System.Text.UTF8Encoding(false));
        var after = afterChapter?.Folder ?? repo.Book.All.LastOrDefault(c => c.Part == Parts.Main)?.Folder;
        YamlLines.InsertInList(PubPath(repo), Parts.Main, folder, after);
        return id;
    }

    /// <summary>Adds a section with a header after <paramref name="afterSectionId"/> (or last) in a chapter. Returns its ID.</summary>
    public static string NewSection(string root, string chapterId, string name, string? afterSectionId)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ProjectException("Give the section a name.");
        var repo = SourceRepo.Load(root);
        var chapter = ChapterOf(repo, chapterId);
        if (!chapter.HasText) throw new ProjectException($"{chapter.Title} is drawn from the project, so it has no sections to add.");
        // A laid-out page with nothing on it yet (an art page, say) takes its first box here, which starts its sections.
        if (!chapter.UsesSections && !chapter.AwaitsBoxes) throw new ProjectException($"{chapter.DisplayTitle} is in the old passage layout; run domainsrc migrate first.");
        var cslug = chapter.Id.Split('.').Last();
        var stem = ProjectMaker.Slug(name);
        var dir = Path.Combine(root, "text", chapter.Folder, "sections");
        for (int n = 2; File.Exists(Path.Combine(dir, stem + ".section")); n++) stem = $"{ProjectMaker.Slug(name)}-{n}";
        var used = new SourceIndex(repo).AllIds();
        var id = $"passage.{cslug}.{stem}";
        for (int n = 2; used.Contains(id); n++) id = $"passage.{cslug}.{stem}-{n}";
        var header = $"sec.{cslug}.{stem}";
        for (int n = 2; used.Contains(header); n++) header = $"sec.{cslug}.{stem}-{n}";

        // The header's text goes after the last block of the section it follows, so the file stays in reading order.
        var anchor = afterSectionId is null ? chapter.Passages.LastOrDefault() : SectionOf(repo, afterSectionId).Section;
        var last = anchor?.Blocks.Where(b => b.IdLine >= 0).LastOrDefault();
        var paraPath = Path.Combine(root, chapter.ParagraphsFile ?? Path.Combine("text", chapter.Folder, BookLoader.ParagraphsFile));
        var lines = File.Exists(paraPath) ? File.ReadAllText(paraPath).Replace("\r\n", "\n").TrimEnd('\n').Split('\n').ToList() : new List<string>();
        int at = last is null ? lines.Count : last.EndLine + 1;
        lines.InsertRange(at, ["", $"<!-- Section: {name.Trim()} -->", $"## {name.Trim()} ^{header}"]);
        File.WriteAllText(paraPath, string.Join("\n", lines) + "\n", new System.Text.UTF8Encoding(false));

        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, stem + ".section"),
            SectionFiles.Write($"Section of chapter {(chapter.Number is { } num ? $"{num}, " : "")}{chapter.Title}: its blocks in reading order, by ID.\nThe text is in ../paragraphs.txt.",
                               [("id", id), ("name", name.Trim())], [header]),
            new System.Text.UTF8Encoding(false));
        YamlLines.InsertInList(Path.Combine(root, chapter.File), "sections", stem, anchor is null ? null : Stem(anchor));
        return id;
    }

    /// <summary>Adds a sidebar with one paragraph at the end of a section. Returns its ID.</summary>
    public static string NewSidebar(string root, string sectionId, string name, string preset)
    {
        var repo = SourceRepo.Load(root);
        var (chapter, section, _) = SectionOf(repo, sectionId);
        if (!repo.Theme.Presets.TryGetValue(preset, out var p) || p.Kind != Styling.PresetKinds.Container || preset == "cell")
            throw new ProjectException($"{preset} isn't a box preset.");
        name = string.IsNullOrWhiteSpace(name) ? $"{section.Name} {preset}" : name.Trim();
        var used = new SourceIndex(repo).AllIds();
        var id = IdWriter.RandomId(used, Random.Shared);
        var dir = Path.Combine(root, "text", chapter.Folder, "sidebars");
        var stem = ProjectMaker.Slug(name);
        for (int n = 2; File.Exists(Path.Combine(dir, stem + ".sidebar")); n++) stem = $"{ProjectMaker.Slug(name)}-{n}";
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, stem + ".sidebar"),
            SectionFiles.Write($"The {preset} box in {section.Name}. Its paragraphs are in ../paragraphs.txt.", [("id", id), ("name", name), ("preset", preset)], []),
            new System.Text.UTF8Encoding(false));
        var last = section.Blocks.LastOrDefault(b => b.Id is not null)?.Id;
        YamlLines.InsertInList(Path.Combine(root, section.SectionFile!), "blocks", id, last);
        BlockEditor.Add(root, id, null, "Write the sidebar here.");
        return id;
    }

    /// <summary>Moves a chapter one place earlier (-1) or later (+1) in the publication.</summary>
    public static void MoveChapter(string root, string id, int delta)
    {
        var repo = SourceRepo.Load(root);
        var chapter = ChapterOf(repo, id);
        // A chapter moves among its own part: the front matter's pages among themselves, and so on.
        var list = repo.Book.All.Where(c => c.Part == chapter.Part).ToList();
        int i = list.FindIndex(c => c.Id == id);
        int j = i + Math.Sign(delta);
        var what = chapter.IsPart ? "place among the chapters" : chapter.IsMain ? "chapter" : $"page of the {Parts.Label(chapter.Part).ToLowerInvariant()}";
        if (j < 0 || j >= list.Count) throw new ProjectException(delta < 0 ? $"It's already the first {what}." : $"It's already the last {what}.");
        var order = list.Select(c => c.Folder).ToList();
        (order[i], order[j]) = (order[j], order[i]);
        RewriteList(PubPath(repo), chapter.Part, order);
    }

    /// <summary>Moves a section one place earlier (-1) or later (+1) in its chapter.</summary>
    public static void MoveSection(string root, string id, int delta)
    {
        var repo = SourceRepo.Load(root);
        var (chapter, _, i) = SectionOf(repo, id);
        int j = i + Math.Sign(delta);
        if (j < 0 || j >= chapter.Passages.Count) throw new ProjectException(delta < 0 ? "It's already the chapter's first section." : "It's already the chapter's last section.");
        var order = chapter.Passages.Select(Stem).ToList();
        (order[i], order[j]) = (order[j], order[i]);
        RewriteList(Path.Combine(root, chapter.File), "sections", order);
    }

    /// <summary>
    /// Moves a section, its text included, to the end of another chapter. A section that places a
    /// sidebar can't move yet, as sidebars belong to their chapter.
    /// </summary>
    public static void MoveSectionToChapter(string root, string id, string chapterId)
    {
        var repo = SourceRepo.Load(root);
        var (from, section, _) = SectionOf(repo, id);
        var to = ChapterOf(repo, chapterId);
        if (from.Id == to.Id) throw new ProjectException($"{section.Name} is already in {to.DisplayTitle}.");
        if (!to.UsesSections) throw new ProjectException($"{to.DisplayTitle} is in the old passage layout; run domainsrc migrate first.");
        if (section.Blocks.Any(b => b is Container { IdLine: < 0 }))
            throw new ProjectException($"{section.Name} places a sidebar, and sidebars stay in their chapter; move the sidebar's text out of it first.");
        var stem = Stem(section);
        var dest = Path.Combine(root, "text", to.Folder, "sections");
        for (int n = 2; File.Exists(Path.Combine(dest, stem + ".section")); n++) stem = $"{Stem(section)}-{n}";
        Directory.CreateDirectory(dest);
        var ids = section.Blocks.Select(b => b.Id).Where(x => x is not null).Cast<string>().ToList();
        // A new section file in the other chapter under a passing ID, each block moved into it in
        // order (BlockEditor carries the text across), then the old file goes and the new one
        // takes the section's own ID, so links to the section keep working.
        var passing = $"passage.moving.{Guid.NewGuid():N}"[..32];
        var newFile = Path.Combine(dest, stem + ".section");
        File.WriteAllText(newFile,
            SectionFiles.Write($"Section of chapter {(to.Number is { } num ? $"{num}, " : "")}{to.Title}: its blocks in reading order, by ID.\nThe text is in ../paragraphs.txt.",
                               [("id", passing), ("name", section.Name)], []),
            new System.Text.UTF8Encoding(false));
        YamlLines.InsertInList(Path.Combine(root, to.File), "sections", stem, to.Passages.LastOrDefault() is { } lastSec ? Stem(lastSec) : null);
        string? after = null;
        foreach (var b in ids)
        {
            BlockEditor.Move(root, b, passing, after);
            after = b;
        }
        File.Delete(Path.Combine(root, section.SectionFile!));
        YamlLines.RemoveFromList(Path.Combine(root, from.File), Stem(section));
        DropSectionComment(Path.Combine(root, from.ParagraphsFile!), section.Name);
        YamlLines.SetTop(newFile, "id", section.Id);
        if (section.Headline is { } headline) YamlLines.SetTop(newFile, "headline", headline);
    }

    /// <summary>Folds a section into the one before it: its blocks join that section's end, and its file goes.</summary>
    public static void MergeIntoPrevious(string root, string id)
    {
        var repo = SourceRepo.Load(root);
        var (chapter, section, i) = SectionOf(repo, id);
        if (i == 0) throw new ProjectException($"{section.Name} is the chapter's first section, so there's none before it to join.");
        var prev = chapter.Passages[i - 1];
        var prevFile = Path.Combine(root, prev.SectionFile!);
        var after = prev.Blocks.LastOrDefault(b => b.Id is not null)?.Id;
        foreach (var b in section.Blocks.Where(b => b.Id is not null))
        {
            YamlLines.InsertInList(prevFile, "blocks", b.Id!, after);
            after = b.Id;
        }
        File.Delete(Path.Combine(root, section.SectionFile!));
        YamlLines.RemoveFromList(Path.Combine(root, chapter.File), Stem(section));
        DropSectionComment(Path.Combine(root, chapter.ParagraphsFile!), section.Name);
    }

    /// <summary>Takes out the "&lt;!-- Section: Name --&gt;" line that marks a section in paragraphs.txt, once the section is gone from there.</summary>
    static void DropSectionComment(string paragraphs, string name)
    {
        if (!File.Exists(paragraphs)) return;
        var lines = File.ReadAllText(paragraphs).Replace("\r\n", "\n").TrimEnd('\n').Split('\n').ToList();
        int at = lines.FindIndex(l => l.Trim().Equals($"<!-- Section: {name} -->", StringComparison.OrdinalIgnoreCase));
        if (at < 0) return;
        lines.RemoveAt(at);
        if (at < lines.Count && at > 0 && lines[at].Trim().Length == 0 && lines[at - 1].Trim().Length == 0) lines.RemoveAt(at);
        while (lines.Count > 0 && lines[^1].Trim().Length == 0) lines.RemoveAt(lines.Count - 1);
        File.WriteAllText(paragraphs, string.Join("\n", lines) + "\n", new System.Text.UTF8Encoding(false));
    }

    /// <summary>Takes a chapter out of the publication and deletes its folder, only when it holds no text but what a new chapter starts with.</summary>
    public static void DeleteEmptyChapter(string root, string id)
    {
        var repo = SourceRepo.Load(root);
        var chapter = ChapterOf(repo, id);
        var blocks = chapter.Passages.SelectMany(p => p.AllBlocks()).Concat(chapter.Loose?.Blocks ?? []).ToList();
        // What a new chapter starts with: headings, the starter line, and its opener's title token.
        bool starter = blocks.All(b => b is Heading || b is Paragraph { Inlines.Count: 1 } p && p.Inlines[0] is TextRun { Text: "Start writing here." }
                                       || b is Paragraph { Inlines.Count: 1 } t && t.Inlines[0] is ValueRef v && SourceIndex.ChapterValues.Contains(v.Path));
        if (!starter || chapter.Sidebars.Count > 0)
            throw new ProjectException($"{chapter.DisplayTitle} has text in it, so it isn't deleted. Move or delete its sections first.");
        if (chapter.IsMain && repo.Book.Chapters.Count == 1) throw new ProjectException("It's the only chapter; a publication needs one.");
        YamlLines.RemoveFromList(PubPath(repo), chapter.Folder);
        Directory.Delete(Path.Combine(root, "text", chapter.Folder), recursive: true);
    }

    /// <summary>Replaces a top-level list's entries with <paramref name="order"/>, keeping the lines around it.</summary>
    static void RewriteList(string path, string key, List<string> order)
    {
        var lines = File.ReadAllText(path).Replace("\r\n", "\n").TrimEnd('\n').Split('\n').ToList();
        int head = lines.FindIndex(l => l.TrimEnd() == key + ":");
        if (head < 0) throw new ProjectException($"{Path.GetFileName(path)} has no {key}: list.");
        int end = head + 1;
        while (end < lines.Count && (lines[end].TrimStart().StartsWith('-') || lines[end].Trim().Length == 0 && end + 1 < lines.Count && lines[end + 1].TrimStart().StartsWith('-'))) end++;
        lines.RemoveRange(head + 1, end - head - 1);
        lines.InsertRange(head + 1, order.Select(o => "  - " + o));
        File.WriteAllText(path, string.Join("\n", lines) + "\n", new System.Text.UTF8Encoding(false));
    }
}
