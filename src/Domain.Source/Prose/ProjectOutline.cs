namespace Domain.Source.Prose;

/// <summary>One section or sidebar in the outline: what the editor's project tree shows.</summary>
/// <param name="Group">A section's group in the project tree (Matt, 2026-12-31), or null.</param>
public sealed record OutlineItem(string Kind, string Id, string Name, string File, string? Headline, string? Preset, int Blocks, string? Group = null);

/// <summary>One chapter in the outline, with its sections in reading order and its sidebars.</summary>
/// <param name="Part">covers, front, chapters or back (<see cref="Parts"/>).</param>
/// <param name="Kind">What it draws (<see cref="PageKinds"/>).</param>
/// <param name="HasText">Whether it has sections to write in; the contents, glossary, index and a book part don't.</param>
/// <param name="BookPart">The ID of the book part a main chapter is in, or null (Matt, 2027-01-01).</param>
public sealed record OutlineChapter(string Id, string Title, int? Number, string File, string? ParagraphsFile,
                                    List<OutlineItem> Sections, List<OutlineItem> Sidebars, int Unplaced,
                                    string Part = Parts.Main, string Kind = PageKinds.Chapter, bool HasText = true, string? BookPart = null);

/// <summary>
/// The publication as a tree (publication, chapters, sections and sidebars), and the markup of any
/// one section or sidebar, for the editor window. Reads only; the window's later slices write.
/// </summary>
public static class ProjectOutline
{
    public sealed record Outline(string Id, string Title, string File, List<OutlineChapter> Chapters);

    public static Outline Of(SourceRepo repo) => new(
        repo.Book.Id,
        repo.Book.Title.Length > 0 ? repo.Book.Title : "Domain",
        repo.Book.File,
        repo.Book.All.Select(c => new OutlineChapter(
            c.Id, c.Title, c.Number, c.File, c.ParagraphsFile,
            c.Passages.Select(p => new OutlineItem(p.IsSection ? "section" : "passage", p.Id, p.Name.Length > 0 ? p.Name : FirstHeading(p) ?? p.Id,
                                                   p.SectionFile ?? p.File, p.Headline, null, p.Blocks.Count, Projects.SectionGroups.Of(p))).ToList(),
            c.Sidebars.Select(s => new OutlineItem("sidebar", s.Id, s.Name, s.File, null, s.Preset, s.BlockIds.Count)).ToList(),
            c.Loose?.Blocks.Count ?? 0, c.Part, c.Kind, c.HasText, c.BookPart?.Id)).ToList());

    /// <summary>
    /// The markup of a section, passage or sidebar, block by block exactly as written, with each
    /// sidebar it places shown as a ::: box around its paragraphs. Null if nothing has that ID.
    /// </summary>
    public static string? Markup(SourceRepo repo, string id)
    {
        foreach (var chapter in repo.Book.All)
        {
            if (chapter.Passages.FirstOrDefault(p => p.Id == id) is { } passage)
                return string.Join("\n\n", passage.Blocks.Select(b => Text(passage, b)));
            if (chapter.Sidebars.FirstOrDefault(s => s.Id == id) is { } sidebar)
                foreach (var p in chapter.Passages)
                    if (p.Blocks.FirstOrDefault(b => b.Id == sidebar.Id) is { } box)
                        return Text(p, box);
        }
        return null;
    }

    static string Text(Passage passage, Block block)
    {
        if (block is Container { IdLine: < 0 } box)   // a sidebar file's box: its paragraphs are in the paragraph file
            return $"::: {box.Name} ^{box.Id}\n" + string.Join("\n\n", box.Children.Select(c => Text(passage, c))) + "\n:::";
        return string.Join("\n", passage.Lines[(block.Line - 1)..(block.EndLine + 1)]);
    }

    static string? FirstHeading(Passage p) => p.Blocks.OfType<Heading>().FirstOrDefault()?.PlainText;

    /// <summary>
    /// When the source files last changed (the newest write under text/, data/, schemas/, symbols/
    /// and theme.yaml, the ruleset folder's included), so an open preview can redraw after an edit made anywhere.
    /// </summary>
    public static long LastChange(string root)
    {
        long latest = 0, count = 0;
        var rules = Paths.Ruleset(root);
        // Record layouts too (a pull can bring new ones), and the count of files, so a file taken
        // away (by a pull, or another program) is noticed as well as one written.
        foreach (var full in new[] { "text", "data", "schemas", "symbols", "art", "layouts" }.Select(d => Path.Combine(root, d))
                     .Concat(new[] { "data", "schemas", "symbols" }.Select(d => Path.Combine(rules, d))).Distinct())
        {
            if (!Directory.Exists(full)) continue;
            foreach (var f in Directory.EnumerateFiles(full, "*", SearchOption.AllDirectories))
            {
                latest = Math.Max(latest, File.GetLastWriteTimeUtc(f).Ticks);
                count++;
            }
        }
        var theme = Path.Combine(root, "theme.yaml");
        if (File.Exists(theme)) latest = Math.Max(latest, File.GetLastWriteTimeUtc(theme).Ticks);
        return latest + count;
    }
}
