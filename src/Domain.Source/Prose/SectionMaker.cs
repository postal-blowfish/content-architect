namespace Domain.Source.Prose;

/// <summary>
/// Makes a new section from a run of blocks picked with the preview's drag box (Milestone 3, P5).
/// Sections don't nest, so the blocks leave the section they were in, and the reading order stays
/// as it was: the run has to start or end a section, or run from the end of one section into the
/// start of the next. A sidebar that waits for the chapter's end stays where it is listed.
/// </summary>
public static class SectionMaker
{
    /// <summary>Makes the section and returns its ID.</summary>
    public static string Create(string root, IReadOnlyCollection<string> ids)
    {
        if (ids.Count == 0) throw new BlockEditException("Pick at least one paragraph for the new section.");
        var repo = SourceRepo.Load(root);
        var chapter = repo.Book.Chapters.FirstOrDefault(c => c.Passages.Any(p => p.Blocks.Any(b => ids.Contains(b.Id!))))
            ?? throw new BlockEditException("Those blocks aren't in any section.");
        if (!chapter.UsesSections) throw new BlockEditException($"{chapter.DisplayTitle} is in the old passage layout; run domainsrc migrate first.");

        // Every block in reading order with its section, leaving out end notes, which are drawn at the chapter's end.
        var theme = repo.Theme;
        bool AtEnd(Block b) => b is Container c && theme.Presets.GetValueOrDefault(c.Name)?.Placement == "chapter-end";
        var order = chapter.Passages.SelectMany((p, si) => p.Blocks.Where(b => b.Id is not null && !AtEnd(b)).Select(b => (Section: si, Id: b.Id!))).ToList();
        var picked = order.Select((x, i) => (x, i)).Where(t => ids.Contains(t.x.Id)).ToList();
        if (picked.Count != ids.Count)
            throw new BlockEditException("The blocks have to be in one chapter, and a box's own paragraphs move with their box.");
        int first = picked[0].i, last = picked[^1].i;
        if (last - first + 1 != picked.Count) throw new BlockEditException("The blocks have to follow one another; a section is one run of text.");

        int s1 = order[first].Section, s2 = order[last].Section;
        List<(int Section, string Id)> In(int s) => order.Where(o => o.Section == s).ToList();
        string Name(int s) => chapter.Passages[s].Name;
        bool startsS1 = In(s1)[0].Id == order[first].Id, endsS2 = In(s2)[^1].Id == order[last].Id;
        bool before;   // the new section goes before s1 (true) or after it
        if (s2 - s1 > 1) throw new BlockEditException($"That would take all of {Name(s1 + 1)}; a section can't be left empty.");
        if (s1 == s2)
        {
            if (startsS1 && endsS2) throw new BlockEditException($"Those blocks are already the whole of {Name(s1)}.");
            if (!startsS1 && !endsS2)
                throw new BlockEditException($"A new section has to start or end {Name(s1)}, or the text after it would read out of order. Drag from the top of the section, or down to its end.");
            before = startsS1;
        }
        else
        {
            if (startsS1) throw new BlockEditException($"That would take all of {Name(s1)}; a section can't be left empty.");
            if (endsS2) throw new BlockEditException($"That would take all of {Name(s2)}; a section can't be left empty.");
            before = false;
        }

        // A codename for it: sec.<chapter>.<n>, the first number no file or ID uses yet.
        var slug = chapter.Id.Split('.').Last();
        var used = new SourceIndex(repo).AllIds();
        var dir = Path.Combine(root, "text", chapter.Folder, "sections");
        int n = chapter.Passages.Count + 1;
        while (used.Contains($"sec.{slug}.{n}") || File.Exists(Path.Combine(dir, $"section-{n}.section"))) n++;
        var id = $"sec.{slug}.{n}";
        var stem = $"section-{n}";
        var run = picked.Select(t => t.x.Id).ToList();

        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, stem + ".section"),
            SectionFiles.Write($"Section of chapter {(chapter.Number is { } num ? $"{num}, " : "")}{chapter.Title}: its blocks in reading order, by ID.\nThe text is in ../paragraphs.txt.",
                               [("id", id), ("name", $"Section {n}")], run),
            new System.Text.UTF8Encoding(false));
        foreach (var s in new[] { s1, s2 }.Distinct())
            foreach (var b in run) YamlLines.RemoveFromList(Path.Combine(root, chapter.Passages[s].SectionFile!), b);
        string? after = before ? (s1 == 0 ? null : Stem(chapter.Passages[s1 - 1])) : Stem(chapter.Passages[s1]);
        YamlLines.InsertInList(Path.Combine(root, chapter.File), "sections", stem, after);
        return id;
    }

    static string Stem(Passage p) => Path.GetFileNameWithoutExtension(p.SectionFile!);
}
