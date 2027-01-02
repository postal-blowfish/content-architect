using System.Net;
using System.Text;
using Domain.Source.Data;
using Domain.Source.Prose;
using Domain.Source.Styling;

namespace Domain.Source.Rendering;

public sealed class HtmlOptions
{
    /// <summary>Where the page finds the fonts/ folder, relative to the page or absolute.</summary>
    public string FontBase { get; init; } = "fonts/";
    /// <summary>Use this theme instead of the repo's (the format editor's live preview).</summary>
    public Theme? Theme { get; init; }
    /// <summary>Extra HTML placed at the end of the body (the format editor's hooks).</summary>
    public string? ExtraBody { get; init; }
    /// <summary>
    /// Black and white: every symbol, word and colored element in the plain text color, for
    /// black-and-white print, a monochrome display, or a reader who'd rather not have color.
    /// The page's own colors stay in the file, so the format editor can switch it off and on.
    /// </summary>
    public bool Mono { get; init; }
    /// <summary>A context from theme.yaml (hardcover, phone...): the editor's preview draws the page as it reads there.</summary>
    public string? Context { get; init; }
    /// <summary>Hold the page to one reading theme ("light", "dark"); null lets the reader's device choose.</summary>
    public string? Scheme { get; init; }
    /// <summary>
    /// Draw the covers (front cover and spine) instead of the book: the editor's preview has a view
    /// of its own for them (Matt, 2026-12-27), so they can be styled without pushing the book's pages
    /// out of line with the page lines. A built book leaves them out, since they aren't pages of it.
    /// </summary>
    public bool Covers { get; init; }
    /// <summary>
    /// Where the page finds an art box's picture: the address before the picture's path in the book
    /// (the editor's preview asks its own server, so a big picture isn't written into every redraw).
    /// Null writes each picture into the page itself, so a built page needs nothing beside it.
    /// </summary>
    public string? ArtBase { get; init; }
}

/// <summary>Renders the prose tree as one screen HTML page, drawing references from the data records.</summary>
public sealed class HtmlRenderer
{
    readonly SourceRepo repo;
    readonly Theme theme;
    readonly SourceIndex index;
    readonly HashSet<Record> glossary = new();
    /// <summary>Symbols drawn so far, written once at the top of the page and reused by every reference.</summary>
    readonly SortedDictionary<string, SvgSymbol> symbols = new(StringComparer.Ordinal);

    public HtmlRenderer(SourceRepo repo, Theme? theme = null)
    {
        this.repo = repo;
        this.theme = theme ?? repo.Theme;
        index = new SourceIndex(repo);
    }

    public static string RenderPage(SourceRepo repo, HtmlOptions? options = null)
    {
        options ??= new HtmlOptions();
        return new HtmlRenderer(repo, options.Theme).Page(options);
    }

    public string Page(HtmlOptions options)
    {
        artBase = options.ArtBase;
        var body = new StringBuilder();
        var book = repo.Book;
        if (options.Covers)
        {
            body.Append("<section class=\"covers\" id=\"covers\">\n<p class=\"covers-note\">The covers, apart from the book: they aren't pages of it, and the built book leaves them out.</p>\n");
            foreach (var c in book.All.Where(c => c.Part == Parts.Covers)) RenderMatter(c, body);
            if (book.All.All(c => c.Part != Parts.Covers))
                body.Append("<p class=\"matter-placeholder\">This publication has no covers yet. Arrange \u203a Add the standard front and back matter adds a front cover and a spine.</p>\n");
            body.Append("</section>\n");
            return Document((repo.Book.Title.Length > 0 ? repo.Book.Title : "Domain") + ": covers", "page covers-view", SymbolDefs() + body, options, StyleAttr(repo.Book.Format));
        }
        foreach (var chapter in book.All.Where(c => c.Part == Parts.Front)) RenderMatter(chapter, body);
        foreach (var chapter in book.Chapters) RenderChapter(chapter, body);
        // The back matter's glossary lists what the whole book links to, its own pages included, so
        // it's drawn last and put back in its place.
        var back = book.All.Where(c => c.Part == Parts.Back).ToList();
        var drawn = back.Select(c =>
        {
            if (c.Kind == PageKinds.Glossary) return "";
            var html = new StringBuilder();
            RenderMatter(c, html);
            return html.ToString();
        }).ToList();
        for (int i = 0; i < back.Count; i++)
        {
            if (back[i].Kind != PageKinds.Glossary) continue;
            var html = new StringBuilder();
            RenderMatter(back[i], html);
            drawn[i] = html.ToString();
        }
        foreach (var d in drawn) body.Append(d);
        // A publication with no glossary page of its own still gets one at its end.
        if (back.All(c => c.Kind != PageKinds.Glossary)) RenderGlossary(body);
        var title = repo.Book.Title.Length > 0 ? repo.Book.Title : "Domain";
        return Document(title, "page", SymbolDefs() + body, options, StyleAttr(repo.Book.Format));
    }

    /// <summary>
    /// How many columns a chapter's text runs in on a printed page (Matt, 2026-12-27): its own
    /// setting, else the publication's, else one. A section can set its own. Screens ignore columns
    /// and lay the text out for the reader's screen.
    /// </summary>
    int ColumnsOf(Chapter chapter) => PrintLayout.Columns(chapter.Format) ?? PrintLayout.Columns(repo.Book.Format) ?? 1;

    /// <summary>A chapter's print layout settings, for the page's layout script: its columns, where it starts, and its title for the running heads.</summary>
    string FlowAttrs(Chapter chapter) =>
        $" data-columns=\"{ColumnsOf(chapter)}\"{BreakAttr(chapter.Format)} data-title=\"{Attr(chapter.Title)}\"";

    /// <summary>Where a chapter, section or box starts on a printed page, when it says (a new page, the next left or right page, a new column).</summary>
    static string BreakAttr(IReadOnlyDictionary<string, string> format) =>
        format.TryGetValue("break_before", out var b) && Formats.Find("break_before")!.Choices!.Contains(b) && b != "auto" ? $" data-break=\"{b}\"" : "";

    /// <summary>Whether a box (or a styled paragraph) runs across the columns of a printed page: its own span, else its preset's.</summary>
    static bool Spans(Preset? preset, IReadOnlyDictionary<string, string>? format = null) =>
        (format?.GetValueOrDefault("span") ?? preset?.Get("span")) == "all";

    /// <summary>
    /// A sidebar's own width, side and margin, over its preset's. A box in the text takes them as its
    /// style. A margin box keeps its place beside the text on a wide screen, so its settings go to the
    /// printed page (where it flows in its column) as --print-width and --box-margin.
    /// </summary>
    string BoxCss(Preset? preset, IReadOnlyDictionary<string, string> format)
    {
        string? Own(string key) => format.TryGetValue(key, out var v) && Formats.Problem(theme, key, v) is null ? v : null;
        if (Own("width") is null && Own("print_width") is null && Own("box_side") is null && Own("margin") is null) return "";
        var side = Own("box_side") ?? preset?.Get("box_side");
        var decl = new List<string>();
        if (preset?.Placement == "margin")
        {
            if (Own("print_width") is { } pw) decl.Add($"--print-width: {pw}");
            if (Own("box_side") is not null || Own("margin") is not null)
                decl.Add($"--box-margin: {Formats.BoxMargin(Own("margin") ?? preset.Get("margin"), side, "1.2rem 0")}");
        }
        else
        {
            if (Own("width") is { } w) decl.Add($"width: {w}; max-width: 100%");
            if (Own("box_side") is not null || Own("margin") is not null || Own("width") is not null)
            {
                var usual = preset?.Placement == "chapter-end" ? "2.5rem 0 0.5rem" : "1.2rem 0";
                // A box with a width sits centered unless it keeps to a side, as its preset does.
                var hasWidth = (Own("width") ?? preset?.Get("width")) is not null;
                decl.Add($"margin: {Formats.BoxMargin(Own("margin") ?? preset?.Get("margin"), side ?? (hasWidth ? "center" : null), usual)}");
            }
        }
        return string.Join("; ", decl);
    }

    /// <summary>A style attribute for formatting overrides, or nothing when there are none.</summary>
    string StyleAttr(IReadOnlyDictionary<string, string> format) =>
        Formats.Css(theme, format) is { Length: > 0 } css ? $" style=\"{Attr(css)}\"" : "";

    /// <summary>
    /// A small page showing one preset on its own, for the format editor, so a preset can be
    /// styled before any text uses it.
    /// </summary>
    public static string RenderSample(SourceRepo repo, string preset, HtmlOptions? options = null)
    {
        options ??= new HtmlOptions();
        var r = new HtmlRenderer(repo, options.Theme);
        var sample = r.Sample(preset);
        return r.Document($"{preset} sample", "page sample", r.SymbolDefs() + sample, options);
    }

    /// <summary>
    /// A record's markup text (a feature's description) drawn on its own, each paragraph in the body
    /// style, with its symbols: the Records tab shows this under the box as you type.
    /// </summary>
    public static string RenderMarkupSample(SourceRepo repo, string markup, HtmlOptions? options = null, string? heading = null)
    {
        options ??= new HtmlOptions();
        var r = new HtmlRenderer(repo, options.Theme);
        // A feature's name over its description, the way a feature's heading sits over its text in the book.
        var head = string.IsNullOrWhiteSpace(heading) ? "" : $"<h3 class=\"header\">{r.Inlines(InlineParser.Parse(heading.Trim()))}</h3>\n";
        var paras = markup.Replace("\r\n", "\n").Split("\n\n", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(p => $"<p class=\"body first\">{r.Inlines(InlineParser.Parse(p))}</p>");
        var body = head + string.Join("\n", paras);
        return r.Document("Description", "page sample markup-sample", r.SymbolDefs() + body, options);
    }

    /// <summary>
    /// A record's entry drawn on its own page, for the Records tab: its markup (or its type's layout)
    /// with the values filled in, what's still being typed included, and a note where prose is still
    /// to write.
    /// </summary>
    public static string RenderEntry(SourceRepo repo, Record rec, Layouts.Drafts? drafts, HtmlOptions? options = null)
    {
        options ??= new HtmlOptions();
        var r = new HtmlRenderer(repo, options.Theme);
        var html = new StringBuilder();
        r.Entry(rec, html, new ChapterState { DropWordDone = true }, inContainer: false, id: null, drafts, placeholders: true);
        return r.Document(rec.Name, "page sample entry-sample", r.SymbolDefs() + EntryNoteCss + html, options);
    }

    const string EntryNoteCss = "<style>.preset-placeholder { color: #8a7b58; font-style: italic; border: 1px dashed #c9b98f; border-radius: 4px; padding: 0.3em 0.6em; }</style>\n";

    void Entry(Record rec, StringBuilder html, ChapterState state, bool inContainer, string? id, Layouts.Drafts? drafts, bool placeholders)
    {
        var markup = Layouts.Expand(repo, rec, drafts, placeholders);
        var blocks = PassageParser.ParseBody(markup.Split('\n'), Layouts.OwnFile(rec), new DiagnosticBag());
        html.Append($"<div class=\"entry entry-{Attr(rec.Schema.Type)}\" data-record=\"{Attr(rec.Id)}\"{IdAttr(id)}>\n");
        RenderBlocks(blocks, html, state, inContainer);
        html.Append("</div>\n");
    }

    string Sample(string name)
    {
        if (!theme.Presets.TryGetValue(name, out var p)) return $"<p class=\"sample-note\">No preset named {Enc(name)}.</p>";
        // Prefer a record with a color of its own (a domain), so the sample shows BODY rather than an attribute.
        var glyphRecord = repo.Data.Records.Values.Where(x => x.Has("symbol") || x.Has("glyph"))
                              .OrderBy(x => x.Has("color") ? 0 : 1).ThenBy(x => x.Id, StringComparer.Ordinal).FirstOrDefault();
        var reference = glyphRecord is null ? "" : $", next to a {Ref(new RefLink(glyphRecord.Id, null))} reference";
        var text = $"Sample text in the <b>{Enc(name)}</b> preset. A second sentence shows how lines wrap{reference}.";
        var cls = $"preset-{Attr(name)}";
        var note = $"<p class=\"sample-note\">{Enc(name)}: {Enc(p.Kind)}" +
                   (p.Kind == PresetKinds.Container ? $", placement {Enc(p.Placement)} (shown in place here)" : "") + "</p>";
        var cell = theme.Presets.ContainsKey("cell") ? "box preset-cell placement-inline" : "box";
        return note + (p.Kind switch
        {
            PresetKinds.Container => $"<aside class=\"box {cls} placement-{Attr(p.Placement)}\"><p class=\"body\">{text}</p></aside>",
            PresetKinds.Paragraph => $"<p class=\"{cls}\">{text}</p>",
            PresetKinds.Table => $"<div class=\"box {cls} grid\" style=\"--cols: 2\"><div class=\"{cell}\"><ul class=\"body\"><li><strong>First cell</strong>: {text}</li></ul></div>" +
                                 $"<div class=\"{cell}\"><ul class=\"body\"><li><strong>Second cell</strong>: a shorter entry.</li></ul></div></div>",
            _ when name == "dropword" => $"<p class=\"body first\"><span class=\"dropword {cls}\">Sample</span> text opening a chapter. The drop word styles only this first word.</p>",
            _ when name == "dropcap" => $"<p class=\"body first\"><span class=\"dropcap {cls}\">S</span>ample text opening a chapter. The drop cap styles only the first letter, beside the lines it drops into, and the paragraph runs on around it for a line or two more.</p>",
            _ => $"<p class=\"body first\">{text}</p>",
        });
    }

    string Document(string title, string mainClass, string body, HtmlOptions options, string mainAttrs = "")
    {
        // A printed page (a context with a page height) is drawn as real pages, the book only: not the covers' view or a sample.
        var print = options.Context is { } cn && mainClass == "page" && Display.Context(theme, cn) is { IsPrint: true } pc ? pc : null;
        var classes = new List<string>();
        if (options.Scheme is { } scheme && System.Text.RegularExpressions.Regex.IsMatch(scheme, "^[a-z][a-z0-9-]*$")) classes.Add($"scheme-{scheme}");
        if (print is not null) classes.Add("print-layout");
        var printCss = print is null ? "" : PrintLayout.Css + "\n" + PrintLayout.RoleSizes(theme);
        var printScript = print is null ? "" : $"<script id=\"print-settings\" type=\"application/json\">{PrintLayout.SettingsJson(repo, print)}</script>\n<script>\n{PrintLayout.Script}\n</script>";
        return $"""
        <!DOCTYPE html>
        <html lang="en"{(classes.Count > 0 ? $" class=\"{string.Join(' ', classes)}\"" : "")}>
        <head>
        <meta charset="utf-8">
        <meta name="viewport" content="width=device-width, initial-scale=1">
        <title>{Enc(title)}</title>
        <style id="theme-css">
        {ThemeCss.Generate(theme, options.FontBase)}
        </style>
        <style>
        {PageAssets.BaseCss}
        {Art.Css}
        </style>
        <style id="scheme-css">
        {Display.SchemesCss(theme, ThemeCss.Generate(theme, options.FontBase) + PageAssets.BaseCss + Art.Css + printCss)}
        </style>{(options.Context is null ? "" : $"\n<style id=\"context-css\">\n{Display.ContextCss(theme, options.Context)}</style>")}{(print is null ? "" : $"\n<style id=\"print-css\">\n{printCss}</style>")}
        </head>
        <body{(options.Mono ? " class=\"mono\"" : "")}>
        <main class="{mainClass}"{mainAttrs}>
        {body}
        </main>
        <script>
        {PageAssets.Script}
        </script>
        {printScript}
        {options.ExtraBody}
        </body>
        </html>
        """;
    }

    // ---- Chapters and blocks -------------------------------------------------------

    sealed class ChapterState
    {
        public bool DropWordDone;
        public bool First = true;           // next body paragraph follows a heading or opens the chapter
        public List<(Container Box, string Section, int Columns)> EndNotes { get; } = new();
        public string Section = "";
        /// <summary>The columns of the section being drawn, so an end note keeps its section's columns in print.</summary>
        public int Columns = 1;
        /// <summary>Drawing an art box's text: a box in it (an end note, say) stays over the art, where it was put.</summary>
        public bool InArt;
    }

    /// <summary>How the chapter being drawn opens (wide pages and print, and small screens): set while a main chapter is drawn.</summary>
    (string Wide, string Small) opening = (Openings.None, Openings.None);

    void RenderChapter(Chapter chapter, StringBuilder html, string extraClass = "")
    {
        drawing = chapter;
        // Only a main chapter has an opening; an appendix reads like a chapter without one.
        opening = chapter.IsMain ? Openings.Of(chapter.Format, repo.Book.Format) : (Openings.None, Openings.None);
        openingChapter = chapter.IsMain ? chapter : null;
        var state = new ChapterState { DropWordDone = opening is (Openings.None, Openings.None) };
        html.Append($"<section class=\"chapter{extraClass}\" id=\"{Attr(chapter.Id)}\"{StyleAttr(chapter.Format)}{FlowAttrs(chapter)}>\n");
        // A chapter with an opener draws it in place of its plain title: across the page, above its columns.
        var opener = Projects.ChapterOpeners.Of(chapter);
        if (opener is null) html.Append($"<h1 class=\"title\"><span class=\"title-fit\">{Enc(chapter.DisplayTitle)}</span></h1>\n");
        var chapterColumns = ColumnsOf(chapter);
        foreach (var passage in chapter.Passages)
        {
            state.Section = passage.Id;
            state.Columns = passage == opener ? 1 : PrintLayout.Columns(passage.Format) ?? chapterColumns;
            var art = ArtOf(passage.Format, flowing: true);
            if (passage == opener)
            {
                html.Append($"<div class=\"passage opener{art?.Class}\" id=\"{Attr(passage.Id)}\"{StyleWith(passage.Format, art)}{art?.Attrs}{BreakAttr(passage.Format)} data-columns=\"1\">\n{art?.Layer}");
                if (passage.Headline is { } oh) html.Append($"<h2 class=\"headline\">{Inlines(InlineParser.Parse(oh))}</h2>\n");
                // The chapter's opening word is in the text below it, not in the opener.
                RenderBlocks(passage.Blocks, html, new ChapterState { DropWordDone = true, Section = passage.Id, InArt = art is not null }, inContainer: false);
                html.Append("</div>\n");
                continue;
            }
            html.Append($"<div class=\"passage{art?.Class}\" id=\"{Attr(passage.Id)}\"{StyleWith(passage.Format, art)}{art?.Attrs}{BreakAttr(passage.Format)} data-columns=\"{PrintLayout.Columns(passage.Format) ?? chapterColumns}\">\n{art?.Layer}");
            if (passage.Headline is { } headline)
            {
                html.Append($"<h2 class=\"headline\">{Inlines(InlineParser.Parse(headline))}</h2>\n");
                state.First = true;
            }
            state.InArt = art is not null;
            RenderBlocks(passage.Blocks, html, state, inContainer: false);
            state.InArt = false;
            html.Append("</div>\n");
        }
        foreach (var (note, section, columns) in state.EndNotes) RenderContainer(note, html, state, section, columns);
        html.Append("</section>\n");
        opening = (Openings.None, Openings.None);
        openingChapter = null;
    }

    // ---- Front and back matter, and the covers ----------------------------------------

    /// <summary>A chapter folder of the covers, front or back matter, drawn as its kind says.</summary>
    void RenderMatter(Chapter chapter, StringBuilder html)
    {
        drawing = chapter;
        var id = Attr(chapter.Id);
        var style = StyleAttr(chapter.Format);
        var kind = Attr(chapter.Kind);
        switch (chapter.Kind)
        {
            case PageKinds.Chapter:
                RenderChapter(chapter, html, " matter kind-chapter");
                break;
            case PageKinds.Page or PageKinds.Cover or PageKinds.Art:
            {
                // An art page is a page like any other (Matt, 2026-12-31): its art, like any laid-out
                // page's, fills the page behind its boxes, and its sections are the boxes over it.
                var box = chapter.Kind == PageKinds.Cover ? " box preset-cover" : "";
                var pageArt = ArtOf(chapter.Format, flowing: false);
                html.Append($"<section class=\"chapter matter matter-page kind-{kind}{box}{pageArt?.Class}\" id=\"{id}\"{StyleWith(chapter.Format, pageArt)}{pageArt?.Attrs}{BreakAttr(chapter.Format)}>\n{pageArt?.Layer}");
                var state = new ChapterState { DropWordDone = true };
                foreach (var region in chapter.Passages)
                {
                    state.Section = region.Id;
                    var art = ArtOf(region.Format, flowing: false);
                    var css = string.Join("; ", new[] { RegionCss(region.Format), Formats.Css(theme, region.Format), art?.Style ?? "" }.Where(x => x.Length > 0));
                    html.Append($"<div class=\"passage region{art?.Class}\" id=\"{Attr(region.Id)}\" style=\"{Attr(css)}\"{art?.Attrs}>\n{art?.Layer}");
                    if (region.Headline is { } headline) html.Append($"<h2 class=\"headline\">{Inlines(InlineParser.Parse(headline))}</h2>\n");
                    state.InArt = art is not null;
                    RenderBlocks(region.Blocks, html, state, inContainer: false);
                    html.Append("</div>\n");
                }
                html.Append("</section>\n");
                break;
            }
            case PageKinds.Spine:
                RenderSpine(chapter, html);
                break;
            case PageKinds.Contents:
                html.Append($"<section class=\"chapter matter kind-contents\" id=\"{id}\"{style}{FlowAttrs(chapter)}>\n");
                html.Append($"<h1 class=\"title\"><span class=\"title-fit\">{Enc(chapter.Title)}</span></h1>\n<ol class=\"contents\">\n");
                foreach (var c in repo.Book.All.Where(c => c.Part is Parts.Main or Parts.Back))
                {
                    // A book part's line stands above its chapters' (Matt, 2027-01-01), with the page its first chapter starts on.
                    if (c.IsPart)
                    {
                        html.Append($"<li class=\"contents-entry contents-part\">{ContentsRow(Anchor(c), c.DisplayTitle, "contents-part")}</li>\n");
                        continue;
                    }
                    html.Append($"<li class=\"contents-entry\">{ContentsRow(c.Id, c.DisplayTitle, "contents-chapter")}");
                    var sections = c.Passages.Where(p => p.IsSection && p.Name.Length > 0 && !Projects.ChapterOpeners.IsOpener(p)).ToList();
                    if (c.Kind == PageKinds.Chapter && sections.Count > 0)
                    {
                        html.Append("\n<ol class=\"contents-sections\">\n");
                        foreach (var p in sections) html.Append($"<li>{ContentsRow(p.Id, p.Name, "contents-section")}</li>\n");
                        html.Append("</ol>\n");
                    }
                    html.Append("</li>\n");
                }
                html.Append("</ol>\n</section>\n");
                break;
            case PageKinds.Glossary:
                html.Append($"<section class=\"chapter matter kind-glossary\" id=\"{id}\"{style}{FlowAttrs(chapter)}>\n");
                html.Append($"<h1 class=\"title\"><span class=\"title-fit\">{Enc(chapter.Title)}</span></h1>\n<div class=\"glossary\" id=\"glossary\">\n");
                if (glossary.Count == 0)
                    html.Append("<p class=\"matter-placeholder\">No entries yet. Every glossary entry the text links to is listed here.</p>\n");
                GlossaryEntries(glossary, html);
                html.Append("</div>\n</section>\n");
                break;
            case PageKinds.Index:
                html.Append($"<section class=\"chapter matter kind-index\" id=\"{id}\"{style}{FlowAttrs(chapter)}>\n");
                html.Append($"<h1 class=\"title\"><span class=\"title-fit\">{Enc(chapter.Title)}</span></h1>\n" +
                            "<p class=\"matter-placeholder\">The index goes here. It's planned for later: a list of suggested words to keep or delete, then a search of the text that fills in where each one is found.</p>\n</section>\n");
                break;
        }
    }

    /// <summary>
    /// Where a link to a chapter goes: the chapter itself, or for a book part, which draws nothing of
    /// its own, its first chapter (the part itself when it has none yet).
    /// </summary>
    string Anchor(Chapter c) => c.IsPart && repo.Book.ChaptersIn(c).FirstOrDefault() is { } first ? first.Id : c.Id;

    /// <summary>
    /// One line of the table of contents: the name, a dotted leader, and the page number's place.
    /// The number comes with the print renderer, so it's an empty slot until then.
    /// </summary>
    static string ContentsRow(string target, string name, string preset) =>
        $"<a class=\"contents-row preset-{preset}\" href=\"#{Attr(target)}\"><span class=\"contents-name\">{Enc(name)}</span>" +
        "<span class=\"contents-leader\" aria-hidden=\"true\"></span><span class=\"contents-page\" title=\"Page numbers come with the print renderer\">00</span></a>";

    /// <summary>A page box's height and vertical alignment, as flex settings in the page's column.</summary>
    static string RegionCss(IReadOnlyDictionary<string, string> format)
    {
        var height = format.GetValueOrDefault("height")?.Trim();
        var flex = height switch
        {
            "auto" => "flex: 0 0 auto",
            { } h when h.EndsWith('%') && Formats.IsBoxHeight(h) => $"flex: 0 0 {h}",
            _ => "flex: 1 1 0",
        };
        var justify = format.GetValueOrDefault("vertical_align")?.Trim() switch
        {
            "middle" => "center",
            "bottom" => "flex-end",
            _ => "flex-start",
        };
        return $"{flex}; justify-content: {justify}";
    }

    /// <summary>
    /// The spine twice: lying flat with the cover up, its text running left to right, and standing
    /// on a shelf, the same text turned to run top to bottom. Each section is a box along it, laid
    /// out like a page's boxes (Matt, 2026-12-26: the system against the top end, the title
    /// centered): its height is a share of the spine's length and its vertical align where its text
    /// sits, top being the spine's top end. Its length is the hardcover page's height and its
    /// thickness the spine preset's width.
    /// </summary>
    void RenderSpine(Chapter chapter, StringBuilder html)
    {
        var length = Display.Context(theme, "hardcover")?.Height is { } h ? $"{h}px" : "11in";
        var thickness = theme.Presets.GetValueOrDefault("spine")?.Get("width") is { Length: > 0 } w && Theme.IsSafeValue(w) ? w : "1in";
        var areas = new StringBuilder();
        var state = new ChapterState { DropWordDone = true };
        foreach (var region in chapter.Passages)
        {
            var css = string.Join("; ", new[] { RegionCss(region.Format), Formats.Css(theme, region.Format) }.Where(x => x.Length > 0));
            areas.Append($"<div class=\"spine-area\" style=\"{Attr(css)}\">\n");
            RenderBlocks(region.Blocks, areas, state, inContainer: true);
            areas.Append("</div>\n");
        }
        var own = Formats.Css(theme, chapter.Format);
        string Style(string width, string height) => $" style=\"{Attr($"width: {width}; height: {height}" + (own.Length > 0 ? "; " + own : ""))}\"";
        // The second drawing carries no IDs, so the editor finds each paragraph once.
        var copy = System.Text.RegularExpressions.Regex.Replace(areas.ToString(), " id=\"[^\"]*\"", "");
        html.Append($"<section class=\"chapter matter kind-spine\" id=\"{Attr(chapter.Id)}\">\n");
        // A mark for each of its sections, so picking one in the editor scrolls the preview here.
        foreach (var p in chapter.Passages) html.Append($"<span class=\"spine-anchor\" id=\"{Attr(p.Id)}\"></span>");
        html.Append($"<figure class=\"spine-view\"><figcaption>{Enc(chapter.Title)}, lying flat with the cover up</figcaption>\n" +
                    $"<div class=\"spine-scroll\"><div class=\"spine box preset-spine spine-flat\"{Style(length, thickness)}>\n{areas}</div></div></figure>\n");
        html.Append($"<figure class=\"spine-view\"><figcaption>Standing on a shelf</figcaption>\n" +
                    $"<div class=\"spine-scroll\"><div class=\"spine box preset-spine spine-shelf\"{Style(thickness, length)}>\n{copy}</div></div></figure>\n");
        html.Append("</section>\n");
    }

    void RenderBlocks(IEnumerable<Block> blocks, StringBuilder html, ChapterState state, bool inContainer)
    {
        foreach (var block in blocks)
        {
            switch (block)
            {
                case Comment:
                    break;

                case Heading h:
                    var tag = h.Level == 1 ? "h2" : "h3";
                    var cls = h.Level == 1 ? "headline" : "header";
                    html.Append($"<{tag} class=\"{cls}\"{IdAttr(h.Id)}>{Inlines(h.Inlines)}</{tag}>\n");
                    if (!inContainer) state.First = true;
                    break;

                case Paragraph p when p.Style is not null:
                    html.Append($"<p class=\"preset-{Attr(p.Style)}{(Spans(theme.Presets.GetValueOrDefault(p.Style)) ? " span-all" : "")}\"{IdAttr(p.Id)}>{Inlines(p.Inlines)}</p>\n");
                    if (!inContainer) state.First = false;
                    break;

                case Paragraph p:
                    var classes = "body" + (!inContainer && state.First ? " first" : "");
                    string content;
                    if (!inContainer && !state.DropWordDone)
                    {
                        content = WithDropWord(p.Inlines);
                        state.DropWordDone = true;
                    }
                    else content = Inlines(p.Inlines);
                    html.Append($"<p class=\"{classes}\"{IdAttr(p.Id)}>{content}</p>\n");
                    if (!inContainer) state.First = false;
                    break;

                case ListBlock l:
                    var ltag = l.Ordered ? "ol" : "ul";
                    var start = l.Ordered && l.Start != 1 ? $" start=\"{l.Start}\"" : "";
                    html.Append($"<{ltag} class=\"body\"{start}{IdAttr(l.Id)}>\n");
                    foreach (var item in l.Items) html.Append($"<li>{Inlines(item)}</li>\n");
                    html.Append($"</{ltag}>\n");
                    if (!inContainer) state.First = false;
                    break;

                case Embed { Kind: "break" } br:
                    // Drawn only on the printed pages; a screen reads on. The editor's text panel shows where it is.
                    var where = br.Target switch { "column" => "Column break", "left" => "Page break: next left page", "right" => "Page break: next right page", _ => "Page break" };
                    html.Append($"<div class=\"break break-{Attr(br.Target)}\"{IdAttr(br.Id)}><span>{where}</span></div>\n");
                    break;

                case Embed { Kind: "entry" } en:
                    // A record's whole entry, drawn from its type's layout (or its own markup).
                    if (index.Resolve(en.Target)?.Record is { } entryRec)
                        Entry(entryRec, html, state, inContainer, en.Id, drafts: null, placeholders: false);
                    else
                        html.Append($"<div class=\"embed-placeholder\"{IdAttr(en.Id)}>@@entry: {Enc(en.Target)} (no such record)</div>\n");
                    break;

                case Embed e:
                    var rec = index.Resolve(e.Target)?.Record;
                    if (rec is not null && e.Kind is "card" or "statblock")
                        html.Append(Card(rec, e.Kind, e.Id));
                    else
                        html.Append($"<div class=\"embed-placeholder\"{IdAttr(e.Id)}>@@{Enc(e.Kind)}: {Enc(rec?.Name ?? e.Target)} (not drawn yet)</div>\n");
                    break;

                case Container c:
                    var preset = theme.Presets.GetValueOrDefault(c.Name);
                    if (!inContainer && !state.InArt && preset?.Placement == "chapter-end")
                        state.EndNotes.Add((c, state.Section, state.Columns));
                    else
                        RenderContainer(c, html, state);
                    if (!inContainer && preset?.Kind == PresetKinds.Table) state.First = false;
                    break;
            }
        }
    }

    /// <param name="from">For an end note drawn at the chapter's end: the section that lists it, so the editor can find it.</param>
    /// <param name="columns">
    /// For an end note: its section's columns, so on a printed page it sits in a band of those columns
    /// (a note from a one-column section runs across the page) and not in the chapter's (Matt, 2026-12-27).
    /// </param>
    void RenderContainer(Container c, StringBuilder html, ChapterState state, string? from = null, int? columns = null)
    {
        var preset = theme.Presets.GetValueOrDefault(c.Name);
        bool isTable = preset?.Kind == PresetKinds.Table;
        var placement = preset?.Placement ?? "inline";
        var tag = isTable ? "div" : "aside";
        var cls = $"box preset-{Attr(c.Name)}" + (isTable ? " grid" : $" placement-{Attr(placement)}") + (Spans(preset, c.Format) ? " span-all" : "");
        var art = isTable ? null : ArtOf(c.Format, flowing: true);
        if (art is not null) cls += art.Class;
        var own = string.Join("; ", new[] { Formats.Css(theme, c.Format), BoxCss(preset, c.Format), art?.Style ?? "" }.Where(x => x.Length > 0));
        var css = isTable ? $"--cols: {Math.Max(1, c.Children.Count(b => b is Container))}" + (own.Length > 0 ? "; " + own : "") : own;
        var style = css.Length > 0 ? $" style=\"{Attr(css)}\"" : "";
        var fromAttr = (from is { Length: > 0 } ? $" data-in=\"{Attr(from)}\"" : "") + (columns is { } n ? $" data-columns=\"{n}\"" : "");
        html.Append($"<{tag} class=\"{cls}\"{style}{IdAttr(c.Id)}{fromAttr}{BreakAttr(c.Format)}{art?.Attrs}>\n{art?.Layer}");
        RenderBlocks(c.Children, html, state, inContainer: true);
        html.Append($"</{tag}>\n");
    }

    /// <summary>
    /// The chapter opener: its first word gets the drop word style. check writes it into the text as
    /// {dropword:Word}, so this only draws it for text check hasn't seen yet.
    /// </summary>
    string WithDropWord(IReadOnlyList<Inline> inlines)
    {
        if (OpeningWord(inlines) is not { } word)
            return Inlines(inlines);
        var text = ((TextRun)inlines[0]).Text;
        return $"{Opener(word)}{Enc(text[word.Length..])}{Inlines(inlines.Skip(1))}";
    }

    /// <summary>
    /// A chapter's opening word, drawn as the chapter's opening says. When small screens open
    /// differently, both are drawn and the page shows one: the small one at and below
    /// <see cref="Openings.SmallWidth"/> pixels wide (the other is hidden from screen readers).
    /// </summary>
    string Opener(string word)
    {
        var (wide, small) = opening;
        if (wide == small) return OpenAs(wide, word);
        return $"<span class=\"opening-wide\">{OpenAs(wide, word)}</span><span class=\"opening-small\" aria-hidden=\"true\">{OpenAs(small, word)}</span>";
    }

    /// <summary>
    /// One way of opening. A drop cap draws the first letter large, beside the lines it drops into,
    /// and the rest of the word as text. Letter art draws the first letter as its picture from the
    /// book's letter folder, with the letter as its description, then the rest of the word; word art
    /// draws the chapter's own picture of the whole word, with the word as its description. Either
    /// draws the missing-art picture when its file isn't there, and both take their size from the
    /// dropcap preset.
    /// </summary>
    string OpenAs(string how, string word)
    {
        switch (how)
        {
            case Openings.DropWord when theme.Presets.ContainsKey("dropword"):
                return $"<span class=\"dropword preset-dropword\">{Enc(word)}</span>";
            case Openings.DropCap when word.Length > 0:
                var first = FirstLetter(word);
                return $"<span class=\"dropcap preset-dropcap\">{Enc(first)}</span>{Enc(word[first.Length..])}";
            case Openings.LetterArt or Openings.WordArt when word.Length > 0 && openingChapter is { } chapter:
            {
                var (file, expected) = Openings.Art(repo.Root, how, chapter.Folder, word);
                var letter = how == Openings.LetterArt ? FirstLetter(word) : word;
                var missing = file is null
                    ? $" missing\" title=\"No art yet: add {Attr(expected)} ({string.Join(", ", Openings.ArtExtensions)})"
                    : "";
                var img = $"<img class=\"dropcap preset-dropcap opening-art{missing}\" src=\"{Attr(file is null ? MissingArt : ArtUri(file))}\" alt=\"{Attr(letter)}\">";
                return how == Openings.LetterArt ? img + Enc(word[letter.Length..]) : img;
            }
            default:
                return Enc(word);
        }
    }

    static string FirstLetter(string word) => char.IsSurrogate(word[0]) && word.Length > 1 ? word[..2] : word[..1];

    /// <summary>The chapter being drawn, for {chapter.title} and {chapter.number}.</summary>
    Chapter? drawing;

    /// <summary>The chapter being drawn, while it's a main chapter: whose folder word art is looked for in.</summary>
    Chapter? openingChapter;

    readonly Dictionary<string, string> artUris = new();

    /// <summary>Where the page finds an art box's picture (<see cref="HtmlOptions.ArtBase"/>), set while a page is drawn.</summary>
    string? artBase;

    (double W, double H)? bodySize;

    /// <summary>What an art box adds to its element, or null when the box has no picture set.</summary>
    Art.Box? ArtOf(IReadOnlyDictionary<string, string> format, bool flowing)
    {
        if (Art.Of(format) is not { } file) return null;
        bodySize ??= PrintLayout.BodySize(theme);
        return Art.Describe(format, ArtSrc(file), flowing, bodySize.Value);
    }

    /// <summary>The page's address for a picture in the book, or null when the file isn't there yet.</summary>
    string? ArtSrc(string rel)
    {
        var full = Path.GetFullPath(Path.Combine(repo.Root, rel));
        if (!full.StartsWith(Path.GetFullPath(repo.Root), StringComparison.Ordinal) || !File.Exists(full)) return null;
        return artBase is { } b ? $"{b}{Uri.EscapeDataString(rel)}&t={File.GetLastWriteTimeUtc(full).Ticks}" : ArtUri(rel);
    }

    /// <summary>A style attribute for formatting overrides and an art box's own settings, or nothing when there are none.</summary>
    string StyleWith(IReadOnlyDictionary<string, string> format, Art.Box? art)
    {
        var css = string.Join("; ", new[] { Formats.Css(theme, format), art?.Style ?? "" }.Where(x => x.Length > 0));
        return css.Length > 0 ? $" style=\"{Attr(css)}\"" : "";
    }

    /// <summary>
    /// A picture of the book's, as a data address in the page, so the preview, the built page and its
    /// copies need nothing beside them to draw it.
    /// </summary>
    string ArtUri(string rel)
    {
        if (artUris.TryGetValue(rel, out var hit)) return hit;
        var ext = Path.GetExtension(rel).ToLowerInvariant();
        var mime = ext switch { ".svg" => "image/svg+xml", ".png" => "image/png", ".webp" => "image/webp", _ => "image/jpeg" };
        return artUris[rel] = $"data:{mime};base64,{Convert.ToBase64String(File.ReadAllBytes(Path.Combine(repo.Root, rel)))}";
    }

    /// <summary>The missing-art picture: a framed square with a crossed-out mountain, drawn where an opening's art isn't there yet.</summary>
    public const string MissingArt = "data:image/svg+xml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9IjAgMCAxMDAgMTAwIj48cmVjdCB4PSI0IiB5PSI0IiB3aWR0aD0iOTIiIGhlaWdodD0iOTIiIHJ4PSI2IiBmaWxsPSIjZjRlZGRhIiBzdHJva2U9IiM5Yzg2NWEiIHN0cm9rZS13aWR0aD0iNCIgc3Ryb2tlLWRhc2hhcnJheT0iMTAgNiIvPjxwYXRoIGQ9Ik0xNiA3NiBMMzggNDYgTDUyIDY0IEw2NCA1MCBMODQgNzYgWiIgZmlsbD0iI2M4Yjg4ZSIvPjxjaXJjbGUgY3g9IjY4IiBjeT0iMzAiIHI9IjciIGZpbGw9IiNjOGI4OGUiLz48cGF0aCBkPSJNMTYgMTYgTDg0IDg0IiBzdHJva2U9IiNiMDQ0MmMiIHN0cm9rZS13aWR0aD0iNSIgc3Ryb2tlLWxpbmVjYXA9InJvdW5kIi8+PC9zdmc+";

    /// <summary>
    /// The word a chapter's opening paragraph would draw as its drop word, or null when it has its
    /// {dropword:...} already or doesn't start with a word.
    /// </summary>
    public static string? OpeningWord(IReadOnlyList<Inline> inlines)
    {
        if (InlineParser.Descendants(inlines).Any(x => x is DropWord)) return null;
        if (inlines.Count == 0 || inlines[0] is not TextRun first) return null;
        var text = first.Text;
        int end = 0;
        while (end < text.Length && (char.IsLetterOrDigit(text[end]) || text[end] is '\'' or '’' or '-')) end++;
        return end == 0 ? null : text[..end];
    }

    /// <summary>The word an opening paragraph opens with: its written {dropword:Word}, or the first word it would draw as one.</summary>
    public static string? OpenerWord(Paragraph p) =>
        InlineParser.Descendants(p.Inlines).OfType<DropWord>().FirstOrDefault()?.Text ?? OpeningWord(p.Inlines);

    /// <summary>
    /// Each chapter's opening paragraph: the first paragraph with no style of its own, outside any
    /// box, in reading order. That's the paragraph the renderer gives the chapter's opening (a drop
    /// word, a drop cap or art). A chapter whose opening is none, on every screen, has none.
    /// </summary>
    public static IEnumerable<(Passage Passage, Paragraph Paragraph)> Openers(Book book)
    {
        foreach (var chapter in book.Chapters)
        {
            // A chapter set to open plainly everywhere has no opening word to mark.
            if (Openings.Of(chapter.Format, book.Format) is (Openings.None, Openings.None)) continue;
            var found = chapter.Passages.Where(p => !Projects.ChapterOpeners.IsOpener(p))
                .SelectMany(p => p.Blocks.OfType<Paragraph>().Where(b => b.Style is null).Select(b => (p, b))).FirstOrDefault();
            if (found.b is not null) yield return found;
        }
    }

    // ---- Cards and stat blocks --------------------------------------------------------

    /// <summary>
    /// A record drawn whole: its name as the title, its mechanics as labelled rows, and its markup
    /// fields as card text. The layout follows the schema's field order until card format records
    /// (cardformat.) say otherwise. A stat block also draws the powers it lists, as small cards.
    /// </summary>
    string Card(Record rec, string kind, string? id, bool nested = false)
    {
        var html = new StringBuilder();
        html.Append($"<div class=\"card{(kind == "statblock" ? " statblock" : "")} card-{Attr(rec.Schema.Type)}{(nested ? " nested" : "")}\"{IdAttr(id)} data-record=\"{Attr(rec.Id)}\">\n");
        html.Append($"<div class=\"card-title\">{Enc(rec.Name)}</div>\n");
        if (rec.Get("summary") is { } summary && kind == "statblock")
            html.Append($"<div class=\"card-summary\">{Enc(summary)}</div>\n");

        var rows = new StringBuilder();
        var text = new StringBuilder();
        var nestedCards = new StringBuilder();
        foreach (var f in rec.Schema.Fields)
        {
            if (f.Name is "id" or "name" or "summary" || !rec.Fields.TryGetValue(f.Name, out var value) || value is null) continue;
            switch (f.Type)
            {
                case "markup":
                    text.Append($"<p class=\"card-text\">{Inlines(InlineParser.Parse(value.ToString()!))}</p>\n");
                    break;
                case "object" when value is Dictionary<string, object?> map:
                    var cells = f.Fields.Where(sub => map.ContainsKey(sub.Name))
                        .Select(sub => $"<span class=\"cell\"><span class=\"label\">{Enc(Label(sub.Name))}</span> {Enc(map[sub.Name]?.ToString() ?? "")}</span>");
                    rows.Append(Row(f.Name, string.Join(" ", cells)));
                    break;
                case "refs" when kind == "statblock" && value is List<object?> ids
                                 && ids.All(x => x is string s && index.Resolve(s)?.Record?.Schema.Type == "power"):
                    foreach (var pid in ids.Cast<string>())
                        nestedCards.Append(Card(index.Resolve(pid)!.Record!, "card", null, nested: true));
                    break;
                case "refs" when value is List<object?> ids:
                    rows.Append(Row(f.Name, string.Join(", ", ids.OfType<string>().Select(x => Ref(new RefLink(x, null))))));
                    break;
                case "ref":
                    rows.Append(Row(f.Name, Ref(new RefLink(value.ToString()!, null))));
                    break;
                case "roll":
                    rows.Append(Row(f.Name, Roll(new RollRef(value.ToString()!))));
                    break;
                case "list" when value is List<object?> items:
                    rows.Append(Row(f.Name, Enc(string.Join(", ", items))));
                    break;
                case "int" or "choice" or "string":
                    rows.Append(Row(f.Name, Enc(value.ToString()!)));
                    break;
            }
        }
        if (rows.Length > 0) html.Append($"<dl class=\"card-rows\">\n{rows}</dl>\n");
        html.Append(text);
        if (nestedCards.Length > 0) html.Append($"<div class=\"card-powers\">\n{nestedCards}</div>\n");
        html.Append("</div>\n");
        return html.ToString();
    }

    static string Row(string field, string valueHtml) =>
        $"<div class=\"card-row\"><dt>{Enc(Label(field))}</dt><dd>{valueHtml}</dd></div>\n";

    static string Label(string field) =>
        field.Length == 0 ? field : char.ToUpperInvariant(field[0]) + field[1..].Replace('_', ' ');

    // ---- Inlines --------------------------------------------------------------------

    string Inlines(IEnumerable<Inline> inlines)
    {
        bool start = true;
        return Inlines(inlines, ref start);
    }

    /// <summary>
    /// Draws inlines. A reference with no label of its own that starts a sentence (the start of the
    /// block, or after . ! or ?) has its name capitalized, so a name kept lowercase for running text
    /// ("once per encounter") reads right at the start of a sentence too.
    /// </summary>
    string Inlines(IEnumerable<Inline> inlines, ref bool sentenceStart)
    {
        var sb = new StringBuilder();
        foreach (var x in inlines)
        {
            switch (x)
            {
                case TextRun t:
                    sb.Append(Enc(t.Text));
                    var trimmed = t.Text.TrimEnd();
                    if (trimmed.Length > 0) sentenceStart = trimmed[^1] is '.' or '!' or '?';
                    break;
                case Strong b:
                    sb.Append($"<strong>{Inlines(b.Children, ref sentenceStart)}</strong>");
                    break;
                case Emphasis e:
                    sb.Append($"<em>{Inlines(e.Children, ref sentenceStart)}</em>");
                    break;
                case RefLink r:
                    sb.Append(Ref(r, sentenceStart));
                    sentenceStart = false;
                    break;
                case ValueRef v:
                    sb.Append(Value(v));
                    sentenceStart = false;
                    break;
                case RollRef r:
                    sb.Append(Roll(r));
                    sentenceStart = false;
                    break;
                case DropWord w:
                    sb.Append(Opener(w.Text));
                    sentenceStart = false;
                    break;
            }
        }
        return sb.ToString();
    }

    static string Cap(string s) => s.Length > 0 && char.IsLower(s[0]) ? char.ToUpperInvariant(s[0]) + s[1..] : s;

    string Ref(RefLink r, bool capitalize = false)
    {
        var target = index.Resolve(r.Target);
        if (target is null)
            return r.Label is null
                ? $"<span class=\"ref broken\">{Enc(r.Target)}</span>"
                // A section link written before its target: its words, marked as a link still to come.
                : $"<span class=\"ref pending\" title=\"{Attr("Link to " + r.Target + ", not written yet")}\">{Enc(r.Label)}</span>";

        if (target.Record is { } linked)
        {
            // A rank perk (Athletics rank 2) opens its skill's entry: the link keeps its own words, and
            // the skill's look, glossary entry and summary stand in for the rank's (Matt, 2026-12-30).
            var rec = repo.Data.Opened(linked);
            string Words() => r.Label ?? (capitalize ? Cap(linked.Name) : linked.Name);
            string Heading() => Cap(linked.Name);
            glossary.Add(rec);
            if (Mark(rec) is { } mark)
            {
                // A record with a symbol (BODY, Physique, Messy) draws as symbol + styled word, with its summary on hover.
                var word = Words();
                var summary = rec.Get("summary");
                var tip = summary is null ? "" :
                    $"<span class=\"tip\" role=\"tooltip\"><b>{Enc(Heading())}</b> {Enc(summary)}</span>";
                return $"<a class=\"domain-ref preset-{Attr(StyleOf(rec))}\" href=\"#glossary-{Attr(rec.Id)}\" data-ref=\"{Attr(rec.Id)}\"" +
                       $" style=\"--domain-color: {Attr(ColorOf(rec) ?? "inherit")}\">" +
                       $"{mark}{Word(rec, word)}{tip}</a>";
            }
            var plainTip = rec.Get("summary") is { } sum ? $" title=\"{Attr(Heading() + ": " + sum)}\"" : "";
            // A glossary entry that belongs to a domain (a damage type, a skill) draws in its domain's
            // color even before it has a symbol, the same as one with a symbol; its own color, if any,
            // wins. Other records that name a domain (a power) stay plain links.
            if (rec.Schema.Fields.Any(f => f.Type == "symbol") && ColorOf(rec) is { } wordColor)
                return $"<a class=\"ref domain-word\" href=\"#glossary-{Attr(rec.Id)}\" data-ref=\"{Attr(rec.Id)}\"{plainTip} style=\"color: {Attr(wordColor)}\">{Enc(Words())}</a>";
            return $"<a class=\"ref\" href=\"#glossary-{Attr(rec.Id)}\" data-ref=\"{Attr(rec.Id)}\"{plainTip}>{Enc(Words())}</a>";
        }
        var (href, text) = target switch
        {
            { Heading: { } h } => (h.Id!, h.PlainText),
            { Block: { Id: { } bid } } => (bid, r.Target),
            { Passage: { } p } => (p.Id, p.Blocks.OfType<Heading>().FirstOrDefault()?.PlainText ?? p.Id),
            { Chapter: { } c } => (Anchor(c), c.DisplayTitle),
            _ => (r.Target, r.Target),
        };
        return $"<a class=\"ref\" href=\"#{Attr(href)}\">{Enc(r.Label ?? text)}</a>";
    }

    string Value(ValueRef v)
    {
        if (SourceIndex.ChapterValues.Contains(v.Path))
        {
            var what = v.Path == "chapter.title" ? drawing?.Title : drawing?.Number?.ToString();
            return what is null
                ? $"<span class=\"value broken\">{{{Enc(v.Path)}}}</span>"
                : $"<span class=\"value\" title=\"{Attr(v.Path == "chapter.title" ? "The chapter's title" : "The chapter's number")}\">{Enc(what)}</span>";
        }
        var (rec, field) = index.ResolveValue(v.Path);
        var value = rec?.Get(field!);
        if (value is null) return $"<span class=\"value broken\">{{{Enc(v.Path)}}}</span>";
        return $"<span class=\"value\" title=\"From {Attr(v.Path)}\">{Enc(value)}</span>";
    }

    string Roll(RollRef r)
    {
        var expr = index.Resolve(r.Source)?.Record?.Get("roll") ?? r.Source;
        return $"<button type=\"button\" class=\"roll\" data-roll=\"{Attr(expr)}\">{Enc(expr)}</button>";
    }

    // ---- Glossary -------------------------------------------------------------------

    void RenderGlossary(StringBuilder html)
    {
        if (glossary.Count == 0) return;
        html.Append("<section class=\"glossary\" id=\"glossary\">\n<h2 class=\"headline\">Glossary</h2>\n");
        GlossaryEntries(glossary, html);
        html.Append("</section>\n");
    }

    /// <summary>The entries, grouped under each type's label (Domains, Outcomes...), the groups and entries in ID order.</summary>
    void GlossaryEntries(IEnumerable<Record> records, StringBuilder html)
    {
        foreach (var group in records.GroupBy(r => r.Schema).OrderBy(g => g.Key.Label, StringComparer.Ordinal))
        {
            html.Append($"<h3 class=\"header glossary-group\">{Enc(group.Key.Label)}</h3>\n<dl>\n");
            foreach (var rec in group.OrderBy(r => r.Id, StringComparer.Ordinal))
            {
                var color = ColorOf(rec) is { } c ? $" style=\"--domain-color: {Attr(c)}\"" : "";
                var glyph = Mark(rec);
                var name = glyph is null ? Enc(Cap(rec.Name)) : glyph + Word(rec, Cap(rec.Name));
                html.Append($"<div class=\"glossary-entry\" id=\"glossary-{Attr(rec.Id)}\" data-ref=\"{Attr(rec.Id)}\"{color}>" +
                            $"<dt>{name}</dt><dd>{Enc(rec.Get("summary") ?? rec.Get("text") ?? "")}</dd></div>\n");
            }
            html.Append("</dl>\n");
        }
    }

    /// <summary>
    /// Each block of a section (or of a sidebar) drawn on its own, keyed by block ID, for the text
    /// panel's formatted view, with the symbol definitions they use. A sidebar's paragraphs are
    /// drawn one by one (the panel draws the box round them); no drop word, and an end note is
    /// drawn where it stands.
    /// </summary>
    public static (string Defs, Dictionary<string, string> Html) RenderFragments(SourceRepo repo, string ownerId, HtmlOptions? options = null)
    {
        options ??= new HtmlOptions();
        var r = new HtmlRenderer(repo, options.Theme);
        var result = new Dictionary<string, string>();
        IEnumerable<Block> blocks = [];
        foreach (var c in repo.Book.All)
            foreach (var p in c.Passages)
            {
                if (p.Id == ownerId) { blocks = p.Blocks; r.drawing = c; }
                else if (p.Blocks.FirstOrDefault(b => b.Id == ownerId) is Container { IdLine: < 0 } box) { blocks = box.Children; r.drawing = c; }
            }
        void Draw(Block b)
        {
            if (b is Container { IdLine: < 0 } sidebar) { foreach (var child in sidebar.Children) Draw(child); return; }
            if (b.Id is null) return;
            var html = new StringBuilder();
            var state = new ChapterState { DropWordDone = true, First = b is Paragraph };
            if (b is Container c) r.RenderContainer(c, html, state);
            else r.RenderBlocks([b], html, state, inContainer: false);
            result[b.Id] = html.ToString();
        }
        foreach (var b in blocks) Draw(b);
        return (r.SymbolDefs(), result);
    }

    /// <summary>The page's stylesheet on its own (theme and layout), for the text panel's formatted view.</summary>
    public static string PageCss(SourceRepo repo, HtmlOptions? options = null)
    {
        options ??= new HtmlOptions();
        return ThemeCss.Generate(options.Theme ?? repo.Theme, options.FontBase) + "\n" + PageAssets.BaseCss + "\n" + Art.Css;
    }

    /// <summary>
    /// A page for checking that every symbol sits level with its word: each symbol beside its word
    /// at three sizes, with a dashed box round the symbol, a line at the text's baseline and one
    /// through the middle of its capital letters, where every symbol's middle should sit.
    /// </summary>
    public static string RenderSymbolTest(SourceRepo repo, HtmlOptions? options = null)
    {
        options ??= new HtmlOptions();
        var r = new HtmlRenderer(repo, options.Theme);
        var body = new StringBuilder("<h1 class=\"title\"><span class=\"title-fit\">Symbol check</span></h1>\n" +
            "<p class=\"body first\">Each symbol's dashed box should be the same size, sit the same distance from its word, " +
            "and have its middle on the red line through the middle of the capitals. The grey line is the baseline.</p>\n");
        var records = repo.Data.Records.Values.Where(x => x.Has("symbol"))
                          .OrderBy(x => x.Schema.Label, StringComparer.Ordinal).ThenBy(x => x.Id, StringComparer.Ordinal);
        foreach (var group in records.GroupBy(x => x.Schema))
        {
            body.Append($"<h2 class=\"headline\">{Enc(group.Key.Label)}</h2>\n");
            foreach (var size in new[] { "16px", "26px", "44px" })
                body.Append($"<p class=\"symtest\" style=\"font-size: {size}\"><span class=\"capline\"></span><span class=\"baseline\"></span>" +
                            string.Join(" ", group.Select(x => r.Ref(new RefLink(x.Id, null)))) + " HxH</p>\n");
        }
        return r.Document("Symbol check", "page sample symbol-test", r.SymbolDefs() + body, options);
    }

    /// <summary>
    /// Every record with a symbol, as a reference in running text and as its glossary entry: the
    /// format editor's Glossary tab shows this, so a symbol can be seen before any text uses it.
    /// </summary>
    public static string RenderSymbolSample(SourceRepo repo, HtmlOptions? options = null)
    {
        options ??= new HtmlOptions();
        var r = new HtmlRenderer(repo, options.Theme);
        var records = repo.Data.Records.Values.Where(x => x.Has("symbol")).ToList();
        var body = new StringBuilder();
        if (records.Count == 0)
            body.Append("<p class=\"sample-note\">No symbols yet.</p>");
        foreach (var group in records.GroupBy(x => x.Schema).OrderBy(g => g.Key.Label, StringComparer.Ordinal))
            body.Append($"<p class=\"body first sample-line\"><span class=\"sample-label\">{Enc(group.Key.Label)}:</span> " +
                        string.Join(", ", group.OrderBy(x => x.Id, StringComparer.Ordinal).Select(x => r.Ref(new RefLink(x.Id, null)))) + "</p>\n");
        body.Append("<section class=\"glossary\">\n");
        r.GlossaryEntries(records, body);
        body.Append("</section>\n");
        return r.Document("Symbols", "page sample", r.SymbolDefs() + body, options);
    }

    // ---- Symbols --------------------------------------------------------------------

    /// <summary>
    /// The color a record's word and symbol draw in: its own color field, or, for a record that
    /// belongs to a domain and has no color of its own (the attributes), its domain's color. So
    /// recoloring BODY recolors Physique and Talent too.
    /// </summary>
    /// <summary>The inline preset that formats a record's symbol: its style field, else domain.</summary>
    static string StyleOf(Record rec) => rec.Get("style") ?? "domain";

    /// <summary>The word after the symbol, in its own color when the record marks the text out with one.</summary>
    static string Word(Record rec, string word) =>
        rec.Get("text_color") is { } c
            ? $"<span class=\"word\" style=\"color: {Attr(c)}\">{Enc(word)}</span>"
            : $"<span class=\"word\">{Enc(word)}</span>";

    string? ColorOf(Record rec) =>
        rec.Get("color") ??
        (rec.Get("domain") is { } d && repo.Data.TryGet(d, out var domain) ? domain.Get("color") : null);

    /// <summary>
    /// The symbol drawn before a record's name: its SVG symbol if it has one (drawn in the text
    /// color, which the reference sets from the record's color), else its text glyph, else nothing.
    /// </summary>
    string? Mark(Record rec)
    {
        if (rec.Get("symbol") is { } name && Load(name) is { } sym)
        {
            symbols[sym.Slug] = sym;
            var width = (sym.Aspect).ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
            // The <symbol> carries the file's viewBox; the outer svg has none of its own, so the drawing
            // fills the box once instead of being offset by the viewBox's origin a second time.
            // xlink:href as well as href, for older web views.
            return $"<svg class=\"glyph symbol\" aria-hidden=\"true\" style=\"width: calc(var(--symbol-height) * {width}){IconColor(rec)}\">" +
                   $"<use href=\"#symbol-{Attr(sym.Slug)}\" xlink:href=\"#symbol-{Attr(sym.Slug)}\" width=\"100%\" height=\"100%\"/></svg>";
        }
        return rec.Get("glyph") is { } g ? $"<span class=\"glyph\" aria-hidden=\"true\"{(IconColor(rec) is { Length: > 0 } ic ? $" style=\"{ic[2..]}\"" : "")}>{Enc(g)}</span>" : null;
    }

    /// <summary>"; color: #..." when the record marks the icon out with a color of its own, else empty.</summary>
    static string IconColor(Record rec) => rec.Get("icon_color") is { } c ? $"; color: {Attr(c)}" : "";

    readonly Dictionary<string, SvgSymbol?> loaded = new();
    SvgSymbol? Load(string name) =>
        loaded.TryGetValue(name, out var s) ? s : loaded[name] = Symbols.TryLoad(repo.RulesetRoot, name, out _);

    /// <summary>Every symbol the page used, defined once in a hidden block at the top.</summary>
    string SymbolDefs()
    {
        if (symbols.Count == 0) return "";
        var sb = new StringBuilder("<svg class=\"symbol-defs\" aria-hidden=\"true\" width=\"0\" height=\"0\" style=\"position: absolute\">\n");
        foreach (var s in symbols.Values)
            sb.Append($"<symbol id=\"symbol-{Attr(s.Slug)}\" viewBox=\"{Attr(s.ViewBox)}\">{s.Inner}</symbol>\n");
        return sb.Append("</svg>\n").ToString();
    }

    // ---- Helpers --------------------------------------------------------------------

    static string Enc(string s) => WebUtility.HtmlEncode(s);
    static string Attr(string s) => WebUtility.HtmlEncode(s);
    static string IdAttr(string? id) => id is null ? "" : $" id=\"{Attr(id)}\"";
}
