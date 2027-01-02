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
    public string DisplayTitle => IsPart ? (Number is null ? Title : $"Part {Number}: {Title}") : Number is null ? Title : $"{Number}: {Title}";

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
    /// <summary>
    /// Which part of the publication it's in (<see cref="Parts"/>): the covers, the front matter,
    /// the main chapters, or the back matter. Set by the list in publication.yaml that names it.
    /// </summary>
    public string Part { get; init; } = Parts.Main;
    /// <summary>What it draws (<see cref="PageKinds"/>), from chapter.yaml's kind: (chapter when left out).</summary>
    public string Kind { get; init; } = PageKinds.Chapter;
    /// <summary>chapter.yaml's other fields (art:, note:), for kinds that read them.</summary>
    public Dictionary<string, object?> Fields { get; init; } = new();
    /// <summary>A main chapter: one in the chapters: list that isn't a book part's heading.</summary>
    public bool IsMain => Part == Parts.Main && !IsPart;
    /// <summary>
    /// A book part's heading (Matt, 2027-01-01: "mostly an organizational tool"): a folder in the
    /// chapters: list with kind: part. The chapters after it are in it, up to the next part; the
    /// chapters before the first part (an introduction) are in none.
    /// </summary>
    public bool IsPart => Kind == PageKinds.Part;
    /// <summary>The book part this chapter is in, or null (one before the first part, or not a main chapter).</summary>
    public Chapter? BookPart { get; set; }
    /// <summary>A page drawn from the project rather than written: the contents, glossary and index.</summary>
    public bool IsGenerated => PageKinds.Generated.Contains(Kind);
    /// <summary>Whether it has text of its own to write in: every kind but the drawn ones and a book part.</summary>
    public bool HasText => !IsGenerated && !IsPart;
    /// <summary>A laid-out page with no boxes yet (an art page, say): nothing to migrate, and its first new section starts its sections.</summary>
    public bool AwaitsBoxes => !UsesSections && Passages.Count == 0 && !Fields.ContainsKey("passages") && PageKinds.LaidOut.Contains(Kind);
}

/// <summary>
/// The parts of a publication, each a list in publication.yaml, in this order (Matt, 2026-12-26):
/// the covers (front cover and spine, previewed only), the front matter (inside cover, title page,
/// contents), the chapters, and the back matter (appendices, glossary, index, credits). Front and
/// back matter are edited apart from the chapters, as Scrivener keeps them.
/// </summary>
public static class Parts
{
    public const string Covers = "covers";
    public const string Front = "front";
    public const string Main = "chapters";
    public const string Back = "back";
    /// <summary>The publication.yaml list for each part, in reading order (the list's key is the part's name).</summary>
    public static readonly string[] All = [Covers, Front, Main, Back];

    public static string Label(string part) => part switch
    {
        Covers => "Covers",
        Front => "Front matter",
        Back => "Back matter",
        _ => "Chapters",
    };
}

/// <summary>
/// What a chapter folder draws, from chapter.yaml's kind:. A chapter flows like any chapter; a page
/// is one printed page, its sections the boxes laid out on it (the title page, the credits); the
/// rest are drawn from the project.
/// </summary>
public static class PageKinds
{
    public const string Chapter = "chapter";
    public const string Page = "page";
    /// <summary>
    /// A page of full-page art (the inside cover): a laid-out page like any other (Matt, 2026-12-31),
    /// its picture set under Art and its sections boxes over it. Kept so older books still load.
    /// </summary>
    public const string Art = "art";
    /// <summary>The table of contents, built from the chapters and their sections.</summary>
    public const string Contents = "contents";
    /// <summary>The glossary: every glossary entry the text links to.</summary>
    public const string Glossary = "glossary";
    /// <summary>The index: a placeholder until the index is built (docs/LATER.md).</summary>
    public const string Index = "index";
    /// <summary>The front cover, laid out like a page, in the cover preset.</summary>
    public const string Cover = "cover";
    /// <summary>The spine, lying flat and standing on a shelf: each section is a box along it, laid out like a page's.</summary>
    public const string Spine = "spine";
    /// <summary>
    /// A book part (Matt, 2027-01-01): a heading over the chapters that follow it in the chapters:
    /// list, up to the next part. It has a title and a number (Part 1) and no text of its own; the
    /// contents show it above its chapters and the project tree folds its chapters under it. The
    /// page that announces a part is an ordinary page the book's author lays out.
    /// </summary>
    public const string Part = "part";

    public static readonly string[] All = [Chapter, Page, Art, Contents, Glossary, Index, Cover, Spine, Part];
    public static readonly string[] Generated = [Contents, Glossary, Index];
    /// <summary>
    /// Kinds drawn as one page whose sections are boxes with a height and a vertical alignment. On
    /// the spine the boxes run along it, so a height is a share of its length and top is its top end.
    /// </summary>
    public static readonly string[] LaidOut = [Page, Art, Cover, Spine];
}

public sealed class Book
{
    public string Id { get; init; } = "book";
    public string Title { get; init; } = "";
    /// <summary>text/publication.yaml, or text/book.yaml before migrate.</summary>
    public string File { get; init; } = "text/publication.yaml";
    /// <summary>The publication's formatting overrides, from publication.yaml's format: map.</summary>
    public Dictionary<string, string> Format { get; init; } = new();
    /// <summary>Every chapter folder in reading order: the covers, the front matter, the chapters and the back matter.</summary>
    public List<Chapter> All { get; } = new();
    /// <summary>The main chapters only, in order (not the covers, front or back matter, or the book parts' headings).</summary>
    public List<Chapter> Chapters => All.Where(c => c.IsMain).ToList();
    /// <summary>The book parts, in order (Matt, 2027-01-01): each a heading over the chapters after it.</summary>
    public List<Chapter> BookParts => All.Where(c => c.IsPart).ToList();
    /// <summary>The main chapters in a book part, in order.</summary>
    public List<Chapter> ChaptersIn(Chapter part) => All.Where(c => c.IsMain && c.BookPart == part).ToList();
}
