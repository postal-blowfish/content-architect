using Domain.Source.Data;
using Domain.Source.Prose;

namespace Domain.Source;

/// <summary>What an ID points at. Exactly one of the properties is set.</summary>
public sealed record Target(Record? Record = null, Heading? Heading = null, Passage? Passage = null, Chapter? Chapter = null, Block? Block = null);

/// <summary>Resolves every ID in the repository: records, chapters, passages and blocks.</summary>
public sealed class SourceIndex
{
    readonly SourceRepo repo;
    public Dictionary<string, Target> Targets { get; } = new();
    /// <summary>Block IDs and the passage that holds each, for duplicate checks.</summary>
    public Dictionary<string, (Passage Passage, Block Block)> Blocks { get; } = new();
    public List<(string Id, string File, int Line, string Other)> Duplicates { get; } = new();

    public SourceIndex(SourceRepo repo)
    {
        this.repo = repo;
        foreach (var r in repo.Data.Records.Values) Targets[r.Id] = new Target(Record: r);
        foreach (var ch in repo.Book.All)
        {
            Add(ch.Id, new Target(Chapter: ch), ch.File, 0);
            foreach (var p in ch.Passages)
            {
                if (p.Id.Length > 0) Add(p.Id, new Target(Passage: p), p.File, 1);
                foreach (var b in p.AllBlocks())
                {
                    if (b.Id is null) continue;
                    if (Blocks.TryGetValue(b.Id, out var prev))
                    {
                        Duplicates.Add((b.Id, p.File, b.Line, $"{prev.Passage.File}:{prev.Block.Line}"));
                        continue;
                    }
                    Blocks[b.Id] = (p, b);
                    if (b is Heading h) Add(b.Id, new Target(Heading: h), p.File, b.Line);
                }
            }
            // Blocks no section lists aren't built, but their IDs are taken all the same.
            if (ch.Loose is { } loose)
                foreach (var b in loose.AllBlocks().Where(b => b.Id is not null))
                {
                    if (Blocks.TryGetValue(b.Id!, out var prev))
                        Duplicates.Add((b.Id!, loose.File, b.Line, $"{prev.Passage.File}:{prev.Block.Line}"));
                    else
                        Blocks[b.Id!] = (loose, b);
                }
        }
    }

    void Add(string id, Target t, string file, int line)
    {
        if (Targets.TryGetValue(id, out var existing))
        {
            var where = existing.Record?.File ?? existing.Chapter?.File ?? existing.Passage?.File ?? "another heading";
            Duplicates.Add((id, file, line, where));
            return;
        }
        Targets[id] = t;
    }

    /// <summary>
    /// What an ID or an alias points at (an alias like body resolves as domain.body), or a section
    /// entry written section.entry (advice.near-stone): see <see cref="ResolveEntry"/>.
    /// </summary>
    public Target? Resolve(string id) =>
        Targets.GetValueOrDefault(id) ??
        (repo.Data.Aliases.TryGetValue(id, out var full) ? Targets.GetValueOrDefault(full) : null) ??
        ResolveEntry(id);

    /// <summary>
    /// A link to an entry inside a section, written section.entry (Matt, 2026-12-24): the section by
    /// its own short ID, the last part of its full ID (advice for passage.dm.advice), wherever its
    /// chapter is; the entry by its ID inside that section, the last part of a block's ID
    /// (near-stone for h.near-stone). Entry names only have to be unique within their section.
    /// Null when nothing matches, or when the section's short ID fits more than one section.
    /// </summary>
    public Target? ResolveEntry(string id)
    {
        var dot = id.IndexOf('.');
        if (dot <= 0 || dot == id.Length - 1 || id.IndexOf('.', dot + 1) >= 0) return null;
        var (sec, entry) = (id[..dot], id[(dot + 1)..]);
        var sections = SectionsNamed(sec);
        if (sections.Count != 1) return null;
        var block = sections[0].AllBlocks().FirstOrDefault(b => b.Id is { } bid && (bid == entry || Last(bid) == entry));
        return block switch
        {
            null => null,
            Heading h => new Target(Heading: h, Passage: sections[0], Block: h),
            _ => new Target(Passage: sections[0], Block: block),
        };
    }

    /// <summary>The sections whose own short ID (the last part of the full ID) or full ID is the given name.</summary>
    public List<Passage> SectionsNamed(string name) =>
        repo.Passages.Where(p => p.Id.Length > 0 && (p.Id == name || Last(p.Id) == name)).ToList();

    static string Last(string id) => id[(id.LastIndexOf('.') + 1)..];

    /// <summary>Splits "domain.body.name" into the record "domain.body" and the field "name".</summary>
    /// <summary>
    /// Values of the chapter a paragraph is in, as data tokens (Matt, 2026-12-27: the opener's title
    /// "a data token, so if i change the title this text changes too"): {chapter.title} and {chapter.number}.
    /// </summary>
    public static readonly string[] ChapterValues = ["chapter.title", "chapter.number"];

    public (Record? Record, string? Field) ResolveValue(string path)
    {
        var parts = path.Split('.');
        for (int n = parts.Length - 1; n >= 1; n--)
        {
            var id = string.Join('.', parts[..n]);
            if (repo.Data.Records.TryGetValue(id, out var rec))
                return (rec, string.Join('.', parts[n..]));
        }
        return (null, null);
    }

    /// <summary>All IDs in use, so new ones never collide.</summary>
    public HashSet<string> AllIds() => Targets.Keys.Concat(Blocks.Keys).ToHashSet();
}
