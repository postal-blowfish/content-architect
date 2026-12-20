namespace Domain.Source.Prose;

// ---- Inline markup ----------------------------------------------------------

public abstract record Inline;
public sealed record TextRun(string Text) : Inline;
/// <summary>**bold**</summary>
public sealed record Strong(IReadOnlyList<Inline> Children) : Inline;
/// <summary>*italic*</summary>
public sealed record Emphasis(IReadOnlyList<Inline> Children) : Inline;
/// <summary>@[target] or @[target|label]: a link to a record, heading, passage or chapter.</summary>
public sealed record RefLink(string Target, string? Label) : Inline;
/// <summary>{record.id.field}: a record's current value.</summary>
public sealed record ValueRef(string Path) : Inline;
/// <summary>{roll:record.id} or {roll:2d20 + TAL}.</summary>
public sealed record RollRef(string Source) : Inline;

// ---- Blocks -----------------------------------------------------------------

public abstract class Block
{
    /// <summary>The block's ID without the ^, or null if the writer left it off.</summary>
    public string? Id { get; set; }
    /// <summary>1-based line where the block starts, for messages.</summary>
    public int Line { get; init; }
    /// <summary>0-based index of the line that carries (or should carry) the trailing ^id.</summary>
    public int IdLine { get; init; }
    /// <summary>Whether this block gets an ID at all.</summary>
    public virtual bool HasId => true;
}

/// <summary># Headline or ## Header (and lower).</summary>
public sealed class Heading : Block
{
    public int Level { get; init; }
    public required IReadOnlyList<Inline> Inlines { get; init; }
    public required string PlainText { get; init; }
}

/// <summary>A paragraph, with an optional leading [style] tag.</summary>
public sealed class Paragraph : Block
{
    public string? Style { get; init; }
    public required IReadOnlyList<Inline> Inlines { get; init; }
}

public sealed class ListBlock : Block
{
    public bool Ordered { get; init; }
    public int Start { get; init; } = 1;
    public List<IReadOnlyList<Inline>> Items { get; } = new();
}

/// <summary>@@card[power.uppercut] and friends: a whole record drawn in place.</summary>
public sealed class Embed : Block
{
    public required string Kind { get; init; }
    public required string Target { get; init; }
}

/// <summary>::: name ... ::: : a container style (sidebar, end note, table, cell).</summary>
public sealed class Container : Block
{
    public required string Name { get; init; }
    public List<Block> Children { get; } = new();
}

/// <summary>&lt;!-- ... --&gt;: ignored by every renderer.</summary>
public sealed class Comment : Block
{
    public required string Text { get; init; }
    public override bool HasId => false;
}

// ---- Tree -------------------------------------------------------------------

public sealed class Passage
{
    public required string Id { get; set; }
    public required string File { get; init; }        // repo-relative
    public required string FullPath { get; init; }
    public required string[] Lines { get; set; }      // raw file lines, for the ID writer
    public List<Block> Blocks { get; } = new();
    public Dictionary<string, object?> FrontMatter { get; init; } = new();
    public Chapter? Chapter { get; set; }

    public IEnumerable<Block> AllBlocks() => Walk(Blocks);
    static IEnumerable<Block> Walk(IEnumerable<Block> blocks)
    {
        foreach (var b in blocks)
        {
            yield return b;
            if (b is Container c)
                foreach (var inner in Walk(c.Children)) yield return inner;
        }
    }
}

public sealed class Chapter
{
    public required string Id { get; init; }
    public int? Number { get; init; }
    public required string Title { get; init; }
    public required string Folder { get; init; }
    public required string File { get; init; }
    public List<Passage> Passages { get; } = new();
    public string DisplayTitle => Number is null ? Title : $"{Number}: {Title}";
}

public sealed class Book
{
    public string Id { get; init; } = "book";
    public string Title { get; init; } = "";
    public List<Chapter> Chapters { get; } = new();
}
