using System.Text;
using System.Text.RegularExpressions;
using Domain.Source.Checking;

namespace Domain.Source.Prose;

/// <summary>A refusal the editor shows as it is, like "That paragraph isn't in a section."</summary>
public sealed class BlockEditException(string message) : InvalidOperationException(message);

/// <summary>One block as the text panel shows it: its markup without its own ID, and where it sits.</summary>
public sealed record EditorBlock(string Id, string Kind, string Markup, string? Style, int Line, string Owner, List<EditorBlock>? Children);

/// <summary>
/// Writes the text panel's changes (Milestone 3, slice 4) into a chapter's paragraphs.txt and its
/// section and sidebar lists: save a paragraph (splitting it where a blank line now stands), add
/// one after another, delete, duplicate, and move one to another section or chapter. IDs stay
/// out of the markup the writer sees: the editor keeps each block's ID and gives new blocks new
/// ones. The paragraph file stays in reading order: a moved block's text moves with it.
/// </summary>
public static partial class BlockEditor
{
    [GeneratedRegex(@"\s\^[a-z][a-z0-9]*(?:[.-][a-z0-9]+)+\s*$")]
    private static partial Regex TrailingId();

    // ---- reading ---------------------------------------------------------------------

    /// <summary>The blocks of a section (or of a sidebar) in order, a section's sidebars with their blocks inside.</summary>
    public static List<EditorBlock> Blocks(SourceRepo repo, string ownerId)
    {
        foreach (var c in repo.Book.Chapters.Where(c => c.UsesSections))
            foreach (var p in c.Passages)
                if (p.Blocks.FirstOrDefault(b => b.Id == ownerId) is Container { IdLine: < 0 } box)
                    return box.Children.Select(b => Describe(p, b, ownerId)).ToList();
        var (_, passage) = Section(repo, ownerId);
        return passage.Blocks.Select(b => Describe(passage, b, ownerId)).ToList();
    }

    /// <summary>Everything @ can link to: records (symbols first), aliases, sections and headings, with the names people see.</summary>
    public static List<(string Address, string Name, string Kind)> Addresses(SourceRepo repo)
    {
        var list = new List<(string, string, string)>();
        foreach (var r in repo.Data.Records.Values.OrderBy(r => r.Has("symbol") ? 0 : 1).ThenBy(r => r.Id, StringComparer.Ordinal))
            list.Add((r.Id, r.Name, r.Has("symbol") ? "symbol" : r.Schema.Type));
        foreach (var (alias, target) in repo.Data.Aliases)
            list.Add((alias, $"{(repo.Data.TryGet(target, out var t) ? t.Name : target)} (alias of {target})", "alias"));
        foreach (var c in repo.Book.Chapters)
            foreach (var p in c.Passages)
            {
                list.Add((p.Id, p.Name.Length > 0 ? p.Name : p.Id, "section"));
                foreach (var h in p.AllBlocks().OfType<Heading>().Where(h => h.Id is not null))
                    list.Add((h.Id!, h.PlainText, "heading"));
            }
        return list;
    }

    static EditorBlock Describe(Passage p, Block b, string owner)
    {
        if (b is Container { IdLine: < 0 } box)
            return new EditorBlock(box.Id!, "sidebar", "", box.Name, 0, owner,
                                   box.Children.Select(c => Describe(p, c, box.Id!)).ToList());
        var kind = b switch
        {
            Heading h => h.Level == 1 ? "headline" : "header",
            Paragraph => "paragraph",
            ListBlock => "list",
            Embed e => e.Kind,
            Container c => c.Name,
            _ => "block",
        };
        return new EditorBlock(b.Id!, kind, Markup(p, b), (b as Paragraph)?.Style ?? (b as Container)?.Name, b.Line, owner, null);
    }

    /// <summary>A block's text as written, without its own trailing ID (IDs inside a table stay).</summary>
    public static string Markup(Passage p, Block b)
    {
        var lines = p.Lines[(b.Line - 1)..(b.EndLine + 1)].ToArray();
        int at = b.IdLine - (b.Line - 1);
        if (at >= 0 && at < lines.Length) lines[at] = TrailingId().Replace(lines[at], "");
        return string.Join("\n", lines);
    }

    // ---- writing ---------------------------------------------------------------------

    /// <summary>
    /// Replaces a block's text. A blank line in the new text splits it: the first part keeps the
    /// ID and the rest become new blocks right after it. Empty text deletes the block. Returns the
    /// IDs of the blocks the text now makes, in order.
    /// </summary>
    public static List<string> Save(string root, string id, string markup)
    {
        markup = Data.RecordEditor.FixLinks(markup);   // @{...} as typed, saved as @[...]
        var repo = SourceRepo.Load(root);
        var at = Locate(repo, id);
        if (at.Block is Container { IdLine: < 0 })
            throw new BlockEditException("A sidebar's text is its paragraphs; edit those.");
        if (string.IsNullOrWhiteSpace(markup)) { Delete(root, id); return []; }

        var used = new SourceIndex(repo).AllIds();
        var (text, ids) = WithIds(markup, used, id);
        var lines = at.Passage.Lines.ToList();
        // Line is 1-based and EndLine 0-based, so the block is lines [Line-1, EndLine].
        lines.RemoveRange(at.Block.Line - 1, at.Block.EndLine - at.Block.Line + 2);
        lines.InsertRange(at.Block.Line - 1, text.Split('\n'));
        WriteLines(at.Passage.FullPath, lines);
        var after = id;
        foreach (var extra in ids.Skip(1)) { SectionFiles.InsertBlock(at.OwnerFile, extra, after); after = extra; }
        return ids;
    }

    /// <summary>
    /// Adds new text as one or more blocks right after <paramref name="afterId"/> in the same list,
    /// or at the start of <paramref name="ownerId"/> (a section or sidebar) when afterId is null.
    /// Returns the new IDs.
    /// </summary>
    public static List<string> Add(string root, string ownerId, string? afterId, string markup)
    {
        if (string.IsNullOrWhiteSpace(markup)) throw new BlockEditException("There's no text to add.");
        markup = Data.RecordEditor.FixLinks(markup);   // @{...} as typed, saved as @[...]
        var repo = SourceRepo.Load(root);
        var (chapter, ownerFile, ownerBlocks) = Owner(repo, ownerId);
        var used = new SourceIndex(repo).AllIds();
        var (text, ids) = WithIds(markup, used, null);
        var anchor = afterId is null ? null : Locate(repo, afterId);
        if (anchor is not null && anchor.OwnerFile != ownerFile)
            throw new BlockEditException($"{afterId} isn't in {ownerId}.");
        InsertText(repo, chapter, anchor?.Block ?? ownerBlocks.FirstOrDefault(), before: anchor is null, text);
        var after = afterId;
        foreach (var nid in ids) { SectionFiles.InsertBlock(ownerFile, nid, after); after = nid; }
        return ids;
    }

    /// <summary>Removes a block, its text and its place in its list. A sidebar goes with its paragraphs and file.</summary>
    public static void Delete(string root, string id)
    {
        var repo = SourceRepo.Load(root);
        var at = Locate(repo, id);
        RemoveFromList(at.OwnerFile, id);
        if (at.Block is Container { IdLine: < 0 } box)
        {
            var sidebar = at.Chapter.Sidebars.Single(s => s.Id == id);
            RemoveText(at.Passage, box.Children);
            File.Delete(Path.Combine(root, sidebar.File));
            return;
        }
        RemoveText(at.Passage, [at.Block]);
    }

    /// <summary>Copies a block (with new IDs, inside a table too) right after itself, or after another block. Returns the new IDs.</summary>
    public static List<string> Duplicate(string root, string id, string? ownerId = null, string? afterId = null)
    {
        var repo = SourceRepo.Load(root);
        var at = Locate(repo, id);
        if (at.Block is Container { IdLine: < 0 })
            throw new BlockEditException("Copying a whole sidebar isn't there yet; copy its paragraphs.");
        var markup = StripAllIds(Markup(at.Passage, at.Block));
        return Add(root, ownerId ?? at.OwnerId, ownerId is null ? id : afterId, markup);
    }

    /// <summary>
    /// Moves a block, ID and all, to another place: after <paramref name="afterId"/>, or to the
    /// start of <paramref name="ownerId"/>. Its text moves too, so paragraphs.txt stays in reading
    /// order, into another chapter's file if the place is there. A sidebar moves within its chapter.
    /// </summary>
    public static void Move(string root, string id, string ownerId, string? afterId)
    {
        if (id == afterId) return;
        var repo = SourceRepo.Load(root);
        var at = Locate(repo, id);
        var (chapter, ownerFile, ownerBlocks) = Owner(repo, ownerId);
        var anchor = afterId is null ? null : Locate(repo, afterId);
        if (anchor is not null && anchor.OwnerFile != ownerFile) throw new BlockEditException($"{afterId} isn't in {ownerId}.");
        bool isSidebar = at.Block is Container { IdLine: < 0 };
        if (isSidebar && chapter != at.Chapter) throw new BlockEditException("A sidebar moves within its chapter.");
        if (isSidebar && ownerFile.EndsWith(".sidebar")) throw new BlockEditException("A sidebar can't go inside another sidebar.");

        RemoveFromList(at.OwnerFile, id);
        SectionFiles.InsertBlock(ownerFile, id, afterId);
        if (isSidebar) return;   // its paragraphs stay where they are

        // Move the text: take it out, then put it where the new place is, in the new chapter's file.
        var text = string.Join("\n", at.Passage.Lines[(at.Block.Line - 1)..(at.Block.EndLine + 1)]);
        RemoveText(at.Passage, [at.Block]);
        repo = SourceRepo.Load(root);
        chapter = repo.Book.Chapters.Single(c => c.Id == chapter.Id);
        anchor = afterId is null ? null : Locate(repo, afterId);
        var first = afterId is null ? Owner(repo, ownerId).Blocks.FirstOrDefault(b => b.Id != id) : null;
        InsertText(repo, chapter, anchor?.Block ?? first, before: anchor is null, text);
    }

    // ---- helpers ---------------------------------------------------------------------

    sealed record Place(Chapter Chapter, Passage Passage, Block Block, string OwnerId, string OwnerFile);

    static (Chapter, Passage) Section(SourceRepo repo, string sectionId)
    {
        foreach (var c in repo.Book.Chapters)
            if (c.Passages.FirstOrDefault(p => p.Id == sectionId) is { } p)
            {
                if (!p.IsSection) throw new BlockEditException($"{sectionId} is in the old passage layout; run domainsrc migrate first.");
                return (c, p);
            }
        throw new BlockEditException($"There's no section {sectionId}.");
    }

    static Place Locate(SourceRepo repo, string id)
    {
        foreach (var c in repo.Book.Chapters.Where(c => c.UsesSections))
            foreach (var p in c.Passages)
                foreach (var b in p.Blocks)
                {
                    if (b.Id == id) return new Place(c, p, b, p.Id, Path.Combine(repo.Root, p.SectionFile!));
                    if (b is Container { IdLine: < 0 } box && box.Children.FirstOrDefault(x => x.Id == id) is { } inner)
                        return new Place(c, p, inner, box.Id!, Path.Combine(repo.Root, c.Sidebars.Single(s => s.Id == box.Id).File));
                }
        throw new BlockEditException($"{id} isn't a block of any section (a table's cells are edited with their table).");
    }

    /// <summary>A section or sidebar to put blocks in: its chapter, its list file and its current blocks.</summary>
    static (Chapter Chapter, string File, List<Block> Blocks) Owner(SourceRepo repo, string ownerId)
    {
        foreach (var c in repo.Book.Chapters.Where(c => c.UsesSections))
        {
            if (c.Passages.FirstOrDefault(p => p.Id == ownerId) is { } p)
                return (c, Path.Combine(repo.Root, p.SectionFile!), p.Blocks);
            foreach (var p2 in c.Passages)
                if (p2.Blocks.FirstOrDefault(b => b.Id == ownerId) is Container { IdLine: < 0 } box)
                    return (c, Path.Combine(repo.Root, c.Sidebars.Single(s => s.Id == ownerId).File), box.Children);
        }
        throw new BlockEditException($"There's no section or sidebar {ownerId}.");
    }

    /// <summary>
    /// Gives every block in the text an ID: the first top-level block gets <paramref name="firstId"/>
    /// when given, and any other block without one gets a new one. Returns the text and the
    /// top-level IDs in order.
    /// </summary>
    static (string Text, List<string> Ids) WithIds(string markup, HashSet<string> used, string? firstId)
    {
        var lines = markup.Replace("\r\n", "\n").Trim('\n').Split('\n').Select(l => l.TrimEnd()).ToArray();
        // The writer's own ^ids on top-level blocks give way to the editor's.
        var diags = new DiagnosticBag();
        var blocks = PassageParser.ParseBody(lines, "(editor)", diags);
        var top = new List<string>();
        bool first = true;
        foreach (var b in blocks.Where(b => b is not Comment))
        {
            var id = first && firstId is not null ? firstId : b.Id is { } own && !used.Contains(own) ? own
                   : b is Heading h ? IdWriter.HeadingId(h, used) : IdWriter.RandomId(used, Random.Shared);
            first = false;
            used.Add(id);
            lines[b.IdLine] = TrailingId().Replace(lines[b.IdLine], "") + " ^" + id;
            top.Add(id);
            if (b is Container c)
                foreach (var inner in Inner(c).Where(x => x.HasId && x.Id is null))
                {
                    var nid = inner is Heading ih ? IdWriter.HeadingId(ih, used) : IdWriter.RandomId(used, Random.Shared);
                    used.Add(nid);
                    lines[inner.IdLine] = lines[inner.IdLine].TrimEnd() + " ^" + nid;
                }
        }
        if (top.Count == 0) throw new BlockEditException("There's no text to save.");
        // Blocks are separated by one blank line in the file.
        return (string.Join("\n", lines), top);
    }

    static IEnumerable<Block> Inner(Container c) => c.Children.Concat(c.Children.OfType<Container>().SelectMany(Inner));

    [GeneratedRegex(@"\s\^[a-z][a-z0-9]*(?:[.-][a-z0-9]+)+(?=\s*$)", RegexOptions.Multiline)]
    private static partial Regex AnyTrailingId();
    static string StripAllIds(string markup) => AnyTrailingId().Replace(markup, "");

    /// <summary>Puts text into the chapter's paragraphs.txt after a block (or before it), with blank lines round it.</summary>
    static void InsertText(SourceRepo repo, Chapter chapter, Block? anchor, bool before, string text)
    {
        var path = Path.Combine(repo.Root, chapter.ParagraphsFile!);
        var lines = File.Exists(path) ? File.ReadAllText(path).Replace("\r\n", "\n").TrimEnd('\n').Split('\n').ToList() : new List<string>();
        int at = anchor is null ? lines.Count : before ? anchor.Line - 1 : anchor.EndLine + 1;
        var insert = new List<string>();
        if (at > 0 && lines[at - 1].Trim().Length > 0) insert.Add("");
        insert.AddRange(text.Split('\n'));
        if (at < lines.Count && lines[at].Trim().Length > 0) insert.Add("");
        lines.InsertRange(at, insert);
        WriteLines(path, lines);
    }

    /// <summary>Takes blocks' text out of their paragraph file, with one blank line that separated each.</summary>
    static void RemoveText(Passage p, IEnumerable<Block> blocks)
    {
        var lines = p.Lines.ToList();
        foreach (var b in blocks.OrderByDescending(b => b.Line))
        {
            int start = b.Line - 1, end = b.EndLine;
            if (end + 1 < lines.Count && lines[end + 1].Trim().Length == 0) end++;
            else if (start > 0 && lines[start - 1].Trim().Length == 0) start--;
            lines.RemoveRange(start, end - start + 1);
        }
        WriteLines(p.FullPath, lines);
    }

    static void RemoveFromList(string file, string id)
    {
        var lines = File.ReadAllText(file).Replace("\r\n", "\n").TrimEnd('\n').Split('\n').ToList();
        lines.RemoveAll(l => l.TrimStart().StartsWith('-') && l.TrimStart().TrimStart('-').Trim() == id);
        File.WriteAllText(file, string.Join("\n", lines) + "\n", new UTF8Encoding(false));
    }

    static void WriteLines(string path, List<string> lines)
    {
        while (lines.Count > 0 && lines[^1].Trim().Length == 0) lines.RemoveAt(lines.Count - 1);
        File.WriteAllText(path, string.Join("\n", lines) + "\n", new UTF8Encoding(false));
    }
}
