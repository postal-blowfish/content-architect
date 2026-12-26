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
/// <summary>{dropword:Marshalls}: a chapter's opening word, drawn with the dropword preset. check writes it in.</summary>
public sealed record DropWord(string Text) : Inline;

// ---- Blocks -----------------------------------------------------------------

public abstract class Block
{
    /// <summary>The block's ID without the ^, or null if the writer left it off.</summary>
    public string? Id { get; set; }
    /// <summary>1-based line where the block starts, for messages.</summary>
    public int Line { get; init; }
    /// <summary>0-based index of the line that carries (or should carry) the trailing ^id.</summary>
    public int IdLine { get; init; }
    /// <summary>0-based index of the block's last line (a container's closing fence), for moving text whole.</summary>
    public int EndLine { get; init; }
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
    /// <summary>A sidebar's formatting overrides (its file's format: map); empty for a box written in the text.</summary>
    public Dictionary<string, string> Format { get; init; } = new();
}

/// <summary>&lt;!-- ... --&gt;: ignored by every renderer.</summary>
public sealed class Comment : Block
{
    public required string Text { get; init; }
    public override bool HasId => false;
}

// ---- Tree -------------------------------------------------------------------

/// <summary>
/// A run of blocks in reading order: a passage file (the first layout) or a section (Milestone 3:
/// a list of paragraph IDs in a section file, with the text in the chapter's paragraphs.txt).
/// </summary>
public sealed class Passage
{
    public required string Id { get; set; }
    /// <summary>The file the blocks' text is in, repo-relative: the .passage file, or the chapter's paragraphs.txt.</summary>
    public required string File { get; init; }
    public required string FullPath { get; init; }
    /// <summary>The raw lines of File, for the ID writer. Sections of one chapter share the same array.</summary>
    public required string[] Lines { get; set; }
    public List<Block> Blocks { get; } = new();
    /// <summary>A passage's front matter, or a section file's fields.</summary>
    public Dictionary<string, object?> FrontMatter { get; init; } = new();
    public Chapter? Chapter { get; set; }
    /// <summary>For a section: its .section file, repo-relative. Null for a passage file.</summary>
    public string? SectionFile { get; init; }
    /// <summary>The name shown to people (a section's name, else its first heading or file name).</summary>
    public string Name { get; init; } = "";
    /// <summary>A section's headline, drawn above its blocks when set.</summary>
    public string? Headline { get; init; }
    public bool IsSection => SectionFile is not null;
    /// <summary>A section's formatting overrides, from its file's format: map.</summary>
    public Dictionary<string, string> Format { get; init; } = new();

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

/// <summary>A sidebar file: a container preset and the paragraph IDs it holds, placed where a section lists its ID.</summary>
public sealed class Sidebar
{
    public required string Id { get; init; }
    public required string File { get; init; }
    public string Name { get; init; } = "";
    public string Preset { get; init; } = "sidebar";
    public List<string> BlockIds { get; } = new();
    public Dictionary<string, object?> Fields { get; init; } = new();
    public Dictionary<string, string> Format { get; init; } = new();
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

    /// <summary>For a chapter in sections: its paragraphs.txt, repo-relative. Null for passage files.</summary>
    public string? ParagraphsFile { get; init; }
    public List<Sidebar> Sidebars { get; } = new();
    /// <summary>
    /// Blocks in paragraphs.txt that no section or sidebar lists, in file order, so the check can
    /// report them, give them IDs, and place them. Not built.
    /// </summary>
    public Passage? Loose { get; set; }
    public bool UsesSections => ParagraphsFile is not null;
    /// <summary>The chapter's formatting overrides, from chapter.yaml's format: map.</summary>
    public Dictionary<string, string> Format { get; init; } = new();
}

public sealed class Book
{
    public string Id { get; init; } = "book";
    public string Title { get; init; } = "";
    /// <summary>text/publication.yaml, or text/book.yaml before migrate.</summary>
    public string File { get; init; } = "text/publication.yaml";
    /// <summary>The publication's formatting overrides, from publication.yaml's format: map.</summary>
    public Dictionary<string, string> Format { get; init; } = new();
    public List<Chapter> Chapters { get; } = new();
}
