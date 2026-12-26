using System.Text;
using Domain.Source.Prose;

namespace Domain.Source.Releases;

/// <summary>One field of one record that differs between two releases.</summary>
public sealed record FieldChange(string RecordId, string RecordName, string Field, string Before, string After);

/// <summary>A record that only one of the two releases has.</summary>
public sealed record RecordEntry(string RecordId, string RecordName);

/// <summary>How many blocks in one chapter were edited, added or removed.</summary>
public sealed record TextChange(string Chapter, int Edited, int Added, int Removed);

/// <summary>
/// Patch notes between two loaded sources: every record compared field by field (nested fields by
/// dot path, lists joined with commas), records added and removed, and per chapter how many blocks
/// of text changed. Blocks are matched by their ^id, so moving a paragraph isn't an edit.
/// </summary>
public sealed class PatchNotes
{
    public List<FieldChange> Changed { get; } = new();
    public List<RecordEntry> Added { get; } = new();
    public List<RecordEntry> Removed { get; } = new();
    public List<TextChange> Text { get; } = new();

    public bool IsEmpty => Changed.Count == 0 && Added.Count == 0 && Removed.Count == 0 && Text.Count == 0;

    public static PatchNotes Compare(SourceRepo before, SourceRepo after)
    {
        var notes = new PatchNotes();
        foreach (var rec in after.Data.Records.Values.OrderBy(r => r.Id, StringComparer.Ordinal))
        {
            if (!before.Data.TryGet(rec.Id, out var old))
            {
                notes.Added.Add(new RecordEntry(rec.Id, rec.Name));
                continue;
            }
            var a = Flatten(old.Fields);
            var b = Flatten(rec.Fields);
            foreach (var key in b.Keys.Concat(a.Keys.Where(k => !b.ContainsKey(k))))
            {
                if (key == "id") continue;
                var was = a.GetValueOrDefault(key) ?? "(none)";
                var now = b.GetValueOrDefault(key) ?? "(none)";
                if (was != now) notes.Changed.Add(new FieldChange(rec.Id, rec.Name, key, was, now));
            }
        }
        foreach (var rec in before.Data.Records.Values.OrderBy(r => r.Id, StringComparer.Ordinal))
            if (!after.Data.Records.ContainsKey(rec.Id))
                notes.Removed.Add(new RecordEntry(rec.Id, rec.Name));

        var oldBlocks = Blocks(before);
        var seen = new HashSet<string>();
        foreach (var chapter in after.Book.Chapters)
        {
            int edited = 0, added = 0, removed = 0;
            foreach (var (id, text) in Blocks(chapter))
            {
                seen.Add(id);
                if (!oldBlocks.TryGetValue(id, out var was)) added++;
                else if (was.Text != text) edited++;
            }
            var beforeChapter = before.Book.Chapters.FirstOrDefault(c => c.Id == chapter.Id);
            if (beforeChapter is not null)
                removed += Blocks(beforeChapter).Count(x => !after.Passages.SelectMany(p => p.AllBlocks()).Any(b => b.Id == x.Id));
            if (edited + added + removed > 0) notes.Text.Add(new TextChange(chapter.Title, edited, added, removed));
        }
        foreach (var chapter in before.Book.Chapters.Where(c => after.Book.Chapters.All(x => x.Id != c.Id)))
        {
            var removed = Blocks(chapter).Count(x => !seen.Contains(x.Id));
            if (removed > 0) notes.Text.Add(new TextChange(chapter.Title, 0, 0, removed));
        }
        return notes;
    }

    public string Format(string heading)
    {
        var sb = new StringBuilder(heading).Append('\n');
        void Section(string title, IEnumerable<string> lines)
        {
            var list = lines.ToList();
            if (list.Count == 0) return;
            sb.Append('\n').Append(title).Append('\n');
            foreach (var line in list) sb.Append("- ").Append(line).Append('\n');
        }
        Section("Changed", Changed.Select(c => $"{c.RecordName} ({c.RecordId}) {c.Field}: {c.Before} -> {c.After}"));
        Section("Added", Added.Select(r => $"{r.RecordName} ({r.RecordId})"));
        Section("Removed", Removed.Select(r => $"{r.RecordName} ({r.RecordId})"));
        Section("Text", Text.Select(t =>
        {
            var parts = new List<string>();
            if (t.Edited > 0) parts.Add($"{t.Edited} {Para(t.Edited)} edited");
            if (t.Added > 0) parts.Add(parts.Count == 0 ? $"{t.Added} {Para(t.Added)} added" : $"{t.Added} added");
            if (t.Removed > 0) parts.Add(parts.Count == 0 ? $"{t.Removed} {Para(t.Removed)} removed" : $"{t.Removed} removed");
            return $"{t.Chapter}: {string.Join(", ", parts)}";
        }));
        if (IsEmpty) sb.Append("\nNo changes.\n");
        return sb.ToString();
    }

    static string Para(int n) => n == 1 ? "paragraph" : "paragraphs";

    // ---- Records ------------------------------------------------------------------

    static Dictionary<string, string?> Flatten(Dictionary<string, object?> fields)
    {
        var flat = new Dictionary<string, string?>();
        void Walk(Dictionary<string, object?> map, string prefix)
        {
            foreach (var (key, value) in map)
            {
                if (value is Dictionary<string, object?> inner) Walk(inner, $"{prefix}{key}.");
                else flat[prefix + key] = Show(value);
            }
        }
        Walk(fields, "");
        return flat;
    }

    static string? Show(object? value) => value switch
    {
        null => null,
        List<object?> list => string.Join(", ", list.Select(Show)),
        Dictionary<string, object?> map => string.Join(", ", map.Select(p => $"{p.Key}: {Show(p.Value)}")),
        _ => value.ToString(),
    };

    // ---- Text ---------------------------------------------------------------------

    sealed record BlockText(string Id, string Text);

    static Dictionary<string, BlockText> Blocks(SourceRepo repo)
    {
        var map = new Dictionary<string, BlockText>();
        foreach (var chapter in repo.Book.Chapters)
            foreach (var (id, text) in Blocks(chapter))
                map.TryAdd(id, new BlockText(id, text));
        return map;
    }

    static IEnumerable<(string Id, string Text)> Blocks(Chapter chapter) =>
        chapter.Passages.SelectMany(p => p.AllBlocks())
            .Where(b => b.Id is not null)
            .Select(b => (b.Id!, Describe(b)));

    static string Describe(Block b) => b switch
    {
        Heading h => $"h{h.Level} {Inlines(h.Inlines)}",
        Paragraph p => $"[{p.Style}] {Inlines(p.Inlines)}",
        ListBlock l => $"list {l.Ordered} {l.Start} " + string.Join(" | ", l.Items.Select(Inlines)),
        Embed e => $"@@{e.Kind}[{e.Target}]",
        Container c => $"::: {c.Name}",
        _ => b.GetType().Name,
    };

    static string Inlines(IEnumerable<Inline> inlines) => string.Concat(inlines.Select(x => x switch
    {
        TextRun t => t.Text,
        Strong s => $"**{Inlines(s.Children)}**",
        Emphasis e => $"*{Inlines(e.Children)}*",
        RefLink r => r.Label is null ? $"@[{r.Target}]" : $"@[{r.Target}|{r.Label}]",
        ValueRef v => $"{{{v.Path}}}",
        RollRef r => $"{{roll:{r.Source}}}",
        DropWord w => $"{{dropword:{w.Text}}}",
        _ => "",
    }));
}
