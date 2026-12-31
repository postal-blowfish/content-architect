using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Domain.Source.Prose;
using Domain.Source.Styling;

namespace Domain.Source.Rendering;

/// <summary>One setting of the print page, as the properties panel offers it.</summary>
public sealed record PrintSetting(string Key, string Label, string Help, string[]? Choices = null);

/// <summary>
/// The print version's pages (Matt, 2026-12-27: "hardcover preview should match the finished print
/// as closely as possible"). A context with a page height (the hardcover page) is drawn as real
/// pages: the page's margins (top, bottom, inside and outside, which swap sides on left and right
/// pages), its columns, a header and footer in the margins, and page numbers. The page is laid out
/// by a script in the page itself, since only the browser knows how tall each paragraph is: it pours
/// the book into pages one block at a time, splits a paragraph or a list where a column ends, keeps
/// boxes, cards and tables whole, and starts a page where a chapter, a page break or a section set
/// to start on a new page says. The same page prints page for page.
/// The settings live with the print context in theme.yaml (contexts: hardcover:), beside its width
/// and height, and the properties panel shows them with the publication, under Print page.
/// </summary>
public static partial class PrintLayout
{
    public static readonly string[] RunningChoices = ["none", "book", "chapter", "book-and-chapter"];
    public static readonly string[] NumberChoices = ["bottom-outside", "bottom-center", "top-outside", "none"];

    public static readonly PrintSetting[] Settings =
    [
        new("margin_top", "Top margin", "Space above the text, where the header sits (0.75in, 20mm...)."),
        new("margin_bottom", "Bottom margin", "Space below the text, where the footer and page number sit."),
        new("margin_inside", "Inside margin", "Space on the side toward the spine (the gutter): the left of a right-hand page, the right of a left-hand one."),
        new("margin_outside", "Outside margin", "Space on the side away from the spine."),
        new("column_gap", "Column gap", "Space between columns."),
        new("header", "Header", "What the top margin prints: the book's title, the chapter's, or the book's on left pages and the chapter's on right ones. Not on a chapter's first page.", RunningChoices),
        new("footer", "Footer", "What the bottom margin prints beside the page number, chosen the same way.", RunningChoices),
        new("page_numbers", "Page numbers", "Where each page's number goes: the outside corner at the bottom, the bottom's middle, or the outside corner at the top.", NumberChoices),
    ];

    /// <summary>
    /// What each setting is when the theme doesn't say. The margins are roomier than the screen
    /// page's padding, which Matt found too tight for print (2026-12-27).
    /// </summary>
    public static readonly IReadOnlyDictionary<string, string> Defaults = new Dictionary<string, string>
    {
        ["margin_top"] = "0.75in",
        ["margin_bottom"] = "0.75in",
        ["margin_inside"] = "0.875in",
        ["margin_outside"] = "0.625in",
        ["column_gap"] = "0.25in",
        ["header"] = "book-and-chapter",
        ["footer"] = "none",
        ["page_numbers"] = "bottom-outside",
    };

    [GeneratedRegex(@"^(?:0|\d+(?:\.\d+)?(?:in|mm|cm|pt|pc|px|rem|em))$")]
    private static partial Regex Length();

    public static bool IsLength(string value) => Length().IsMatch(value.Trim());

    /// <summary>Why a print setting can't take a value, or null when it can.</summary>
    public static string? Problem(string key, string value)
    {
        var setting = Settings.FirstOrDefault(s => s.Key == key);
        if (setting is null) return $"{key} isn't a print page setting.";
        if (setting.Choices is { } choices)
            return choices.Contains(value) ? null : $"{setting.Label} is one of {string.Join(", ", choices)}.";
        return IsLength(value) ? null : $"{setting.Label} is a length like 0.75in, 18mm or 54pt.";
    }

    /// <summary>A length in CSS pixels (96 to the inch), or null when it isn't one.</summary>
    public static double? Pixels(string value)
    {
        var m = Regex.Match(value.Trim(), @"^(\d+(?:\.\d+)?)(in|mm|cm|pt|pc|px|rem|em)?$");
        if (!m.Success) return null;
        var n = double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
        return n * (m.Groups[2].Value switch { "in" => 96, "mm" => 96 / 25.4, "cm" => 96 / 2.54, "pt" => 96 / 72.0, "pc" => 16, "rem" or "em" => 16, _ => 1 });
    }

    /// <summary>
    /// The printed page's text area (inside its margins), in CSS pixels: the hardcover page's, or a
    /// letter page with the default margins when there's no printed page yet. An art box's height is
    /// a share of it.
    /// </summary>
    public static (double W, double H) BodySize(Theme theme)
    {
        var c = Display.PrintContext(theme);
        double width = c?.Width ?? 816, height = c?.Height ?? 1056;
        string Get(string key) => c?.Print(key) ?? Defaults[key];
        double M(string key) => Pixels(Get(key)) ?? Pixels(Defaults[key])!.Value;
        return (Math.Max(1, width - M("margin_inside") - M("margin_outside")), Math.Max(1, height - M("margin_top") - M("margin_bottom")));
    }

    /// <summary>The settings the page's script lays the pages out with, as JSON.</summary>
    public static string SettingsJson(SourceRepo repo, Display.ContextInfo context)
    {
        var product = repo.Data.OfType("product").FirstOrDefault()?.Get("name");
        var settings = new Dictionary<string, object?>
        {
            ["width"] = context.Width,
            ["height"] = context.Height,
            ["bookTitle"] = product is { Length: > 0 } ? product : repo.Book.Title,
        };
        foreach (var s in Settings) settings[s.Key] = context.Print(s.Key);
        // Escaped so the JSON can't close its script element.
        return JsonSerializer.Serialize(settings).Replace("<", "\\u003c");
    }

    /// <summary>The role print sizes, which a printed page draws its type at (each role's print: size in theme.yaml).</summary>
    public static string RoleSizes(Theme theme)
    {
        var decl = theme.Roles.Values
            .Where(r => r.Get("print") is { } size && Theme.IsSafeValue(size))
            .Select(r => $"--role-{r.Name}-size: {r.Get("print")}");
        return $"html.print-layout {{ {string.Join("; ", decl)}; }}\n";
    }

    /// <summary>The columns a setting asks for (1 to 6), or null when it says nothing usable.</summary>
    public static int? Columns(IReadOnlyDictionary<string, string> format) =>
        format.TryGetValue("columns", out var v) && int.TryParse(v, out var n) && n is >= 1 and <= 6 ? n : null;

    public const string Css = """
        /* The print version's pages: drawn by the script below, page by page. */
        html.print-layout, html.print-layout body { background: #e9e1cc; }
        html.print-layout .page { max-width: none; width: auto; margin: 0; padding: 0; background: transparent; box-shadow: none; }
        html.print-layout .page.paging { visibility: hidden; }
        .sheets { display: flex; flex-direction: column; align-items: safe center; gap: 18px; padding: 18px 0 40px; }
        .sheet { position: relative; flex: none; background: #fcf9f1; box-shadow: 0 1px 5px rgba(60, 45, 20, .3); overflow: hidden; }
        .sheet-body { position: absolute; display: flex; flex-direction: column; }
        .band { flex: none; width: 100%; column-fill: auto; overflow: hidden; }
        .band.closed { column-fill: balance; }
        /* Only a band at the page's top starts flush with the top margin: a band lower down (after a box
           across the columns, say) keeps its first block's space above it (Matt, 2026-12-27). */
        .band.top > :first-child, .band.top > :first-child > :first-child, .band.top > :first-child > :first-child > :first-child { margin-top: 0; }
        html.print-layout .band .chapter { margin: 0; }
        html.print-layout .band .chapter + .chapter { margin-top: 0; }
        html.print-layout .band .glossary { margin-top: 0; }
        html.print-layout .band .title { margin: 0 0 1.4rem; }
        .band.span .opener { padding-bottom: 0.6rem; }
        .sheet-body > .matter-page { aspect-ratio: auto; height: 100%; }
        .sheet-head, .sheet-foot { position: absolute; display: flex; align-items: center; gap: 0.6em;
                                   font-family: var(--role-table-font); font-size: 8.5pt; color: #7a6a48; }
        .sheet.right .sheet-head, .sheet.right .sheet-foot { justify-content: flex-end; }
        .sheet.left .sheet-head, .sheet.left .sheet-foot { justify-content: flex-start; }
        .sheet-head.center, .sheet-foot.center { justify-content: center !important; }
        .sheet .running { letter-spacing: 0.04em; text-transform: uppercase; }
        .sheet .folio { font-variant-numeric: tabular-nums; font-weight: 600; }
        /* A page left blank says so on screen, so what moved past it doesn't seem to have gone. */
        .sheet.blank::after { content: "Left blank: what follows is set to start on a left or right page"; position: absolute;
                              inset: 45% 15% auto; text-align: center; font: italic 9pt var(--role-table-font); color: #b3a57f; }
        p.body.cont { text-indent: 0; }
        /* A heading stays with what follows it, in a column as on a page. */
        .band h1, .band h2, .band h3, .band h4 { break-after: avoid; }
        .break { display: none; }
        html.print-layout .break-column { display: block; height: 0; border: 0; break-before: column; margin: 0; }
        html.print-layout .break-column > span { display: none; }
        /* The print run: one sheet to a sheet of paper, edge to edge. */
        @media print {
          html.print-layout, html.print-layout body { background: none; }
          .sheets { display: block; padding: 0; }
          .sheet { box-shadow: none; break-after: page; margin: 0; }
          .sheet.blank::after { content: none; }
        }
        """;

    /// <summary>
    /// Pours the book into pages. Each page holds bands stacked down it: a band is a run of the same
    /// number of columns (a section's, its chapter's or the publication's), or one block across the
    /// page (a chapter's opener, a box set to go across the columns). A band fills its columns in
    /// turn; one that ends before the page does is balanced, so its columns end level and the next
    /// band starts below. The blocks keep their IDs (a block split across a page keeps its ID on the
    /// first part), so the editor finds them on the pages as it did on the long page.
    /// </summary>
    public const string Script = """
        (function () {
          var holder = document.getElementById('print-settings');
          var main = document.querySelector('main.page');
          if (!holder || !main) return;
          var S = JSON.parse(holder.textContent);
          main.classList.add('paging');

          function px(len) {
            var probe = document.createElement('div');
            probe.style.cssText = 'position:absolute;visibility:hidden;width:' + len;
            document.body.appendChild(probe);
            var w = probe.getBoundingClientRect().width;
            probe.remove();
            return w;
          }

          function run() {
            var W = S.width, H = S.height;
            var M = { top: px(S.margin_top), bottom: px(S.margin_bottom), inside: px(S.margin_inside), outside: px(S.margin_outside) };
            var gap = S.column_gap;
            var bodyW = W - M.inside - M.outside, bodyH = H - M.top - M.bottom;
            // An art box's height is a share of the page's text area.
            main.style.setProperty('--page-body-h', bodyH + 'px');
            // Lay the text out at the page's width first, so chapter titles fit the page and not the window.
            main.style.width = bodyW + 'px';
            if (window.domainFitTitles) window.domainFitTitles();
            main.style.width = '';

            // ---- the blocks to pour, in reading order ----
            var items = [];
            var DESCEND = function (el) {
              // A chapter's opener goes whole, across the page; other sections are poured block by block.
              // So does an art box (Matt, 2026-12-31): its picture and the text over it stay together.
              return (el.classList.contains('passage') && !el.classList.contains('opener') && !el.classList.contains('artbox')) || (el.tagName === 'DIV' && el.classList.contains('entry')) || (el.tagName === 'DIV' && el.classList.contains('glossary')) || el.tagName === 'DL' && el.closest('.glossary');
            };
            function cols(el) {
              var c = el.closest('[data-columns]');
              var n = c ? parseInt(c.getAttribute('data-columns'), 10) : 1;
              return n >= 1 && n <= 6 ? n : 1;
            }
            function collect(el, chain) {
              Array.prototype.slice.call(el.children).forEach(function (child) {
                if (DESCEND(child)) { collect(child, chain.concat([child])); return; }
                items.push({ el: child, chain: chain, top: chain[0] });
              });
            }
            Array.prototype.slice.call(main.children).forEach(function (top) {
              if (top.tagName === 'svg' || top.tagName === 'SCRIPT' || top.tagName === 'STYLE') return;
              if (top.classList.contains('matter-page')) { items.push({ el: top, chain: [], top: top, whole: true }); return; }
              collect(top, [top]);
            });

            // ---- pages ----
            var sheets = document.createElement('div');
            sheets.className = 'sheets';
            // The pages go into the page at once, so what's poured into them can be measured.
            main.appendChild(sheets);
            var pages = [], page = null, band = null, lastTop = null;
            function newPage(blank) {
              var n = pages.length + 1, right = n % 2 === 1;
              var sheet = document.createElement('div');
              sheet.className = 'sheet ' + (right ? 'right' : 'left') + (blank ? ' blank' : '');
              sheet.setAttribute('data-page', n);
              sheet.style.width = W + 'px'; sheet.style.height = H + 'px';
              var body = document.createElement('div');
              body.className = 'sheet-body';
              body.style.top = M.top + 'px'; body.style.height = bodyH + 'px'; body.style.width = bodyW + 'px';
              body.style.left = (right ? M.inside : M.outside) + 'px';
              sheet.appendChild(body);
              sheets.appendChild(sheet);
              page = { sheet: sheet, body: body, n: n, right: right, used: 0, blank: !!blank, starts: null, topEl: null, placed: 0 };
              pages.push(page);
              band = null;
              return page;
            }
            function overflowing(b) { return b.scrollWidth > b.clientWidth + 1 || b.scrollHeight > b.clientHeight + 1; }
            /**
             * Ends the band. One that another band follows on the same page is balanced, so its columns end
             * level above the next; the last band on a page fills its columns in turn, as a book's do.
             */
            function closeBand(last) {
              if (!band) return;
              var b = band.el, room = b.offsetHeight;
              if (!band.items) { b.remove(); band = null; return; }
              if (last) { band = null; return; }
              b.classList.add('closed');
              b.style.height = 'auto';
              if (b.offsetHeight > room || overflowing(b)) { b.classList.remove('closed'); b.style.height = room + 'px'; }
              page.used += b.offsetHeight;
              band = null;
            }
            function openBand(n, span) {
              closeBand();
              var room = bodyH - page.used;
              if (page.placed > 0 && room < 48) { newPage(); room = bodyH; }
              var b = document.createElement('div');
              // A band with nothing above it on the page (a page-break mark takes no room) starts at the top margin.
              b.className = 'band' + (span ? ' span' : '') + (page.used < 1 ? ' top' : '');
              b.style.columnCount = n; b.style.columnGap = gap; b.style.height = room + 'px';
              page.body.appendChild(b);
              band = { el: b, n: n, span: span, chain: [], shells: [], items: 0 };
            }
            // The chapter, section and list holders a block sits in, as copies in this band. The first copy
            // of each keeps its ID; later ones carry it as data-cont, so the editor still knows whose they are.
            var seen = new Set();
            function shellFor(chain) {
              var i = 0;
              while (i < band.chain.length && i < chain.length && band.chain[i] === chain[i]) i++;
              band.chain = band.chain.slice(0, i); band.shells = band.shells.slice(0, i);
              for (; i < chain.length; i++) {
                var src = chain[i], copy = src.cloneNode(false);
                if (src.id) {
                  if (seen.has(src)) { copy.removeAttribute('id'); copy.setAttribute('data-cont', src.id); }
                  else seen.add(src);
                }
                (i === 0 ? band.el : band.shells[i - 1]).appendChild(copy);
                band.chain.push(src); band.shells.push(copy);
              }
              return band.shells.length ? band.shells[band.shells.length - 1] : band.el;
            }
            function put(item) {
              var into = shellFor(item.chain);
              into.appendChild(item.el);
              band.items++;
              page.placed++;
              if (!page.topEl) page.topEl = item.top;
            }
            function take(item) {
              var parent = item.el.parentNode;
              item.el.remove();
              band.items--; page.placed--;
              // A holder left empty goes too.
              while (parent && parent !== band.el && !parent.firstChild) {
                var up = parent.parentNode;
                var at = band.shells.indexOf(parent);
                if (at >= 0) { band.shells = band.shells.slice(0, at); band.chain = band.chain.slice(0, at); }
                parent.remove();
                parent = up;
              }
            }

            // ---- splitting a paragraph or a list where a column ends ----
            function splittable(el) {
              return (el.tagName === 'P' && el.classList.contains('body')) || ((el.tagName === 'UL' || el.tagName === 'OL') && el.children.length > 1) ||
                     (el.tagName === 'OL' && el.classList.contains('contents'));
            }
            function words(el) {
              var out = [], walker = document.createTreeWalker(el, NodeFilter.SHOW_TEXT), node, m;
              while ((node = walker.nextNode())) {
                if (node.parentElement && node.parentElement.closest('.tip')) continue;
                var re = /\S+/g;
                while ((m = re.exec(node.data))) out.push({ node: node, end: m.index + m[0].length });
              }
              return out;
            }
            function cutText(el, at) {
              var r1 = document.createRange(); r1.setStart(el, 0); r1.setEnd(at.node, at.end);
              var r2 = document.createRange(); r2.setStart(at.node, at.end); r2.setEnd(el, el.childNodes.length);
              var a = el.cloneNode(false), b = el.cloneNode(false);
              a.appendChild(r1.cloneContents()); b.appendChild(r2.cloneContents());
              return [a, b];
            }
            function cutList(el, n) {
              var a = el.cloneNode(false), b = el.cloneNode(false), kids = Array.prototype.slice.call(el.children);
              kids.slice(0, n).forEach(function (k) { a.appendChild(k.cloneNode(true)); });
              kids.slice(n).forEach(function (k) { b.appendChild(k.cloneNode(true)); });
              if (el.tagName === 'OL' && !el.classList.contains('contents')) b.setAttribute('start', (parseInt(el.getAttribute('start') || '1', 10) + n));
              return [a, b];
            }
            function marked(parts, el) {
              var a = parts[0], b = parts[1];
              b.removeAttribute('id');
              if (el.id) b.setAttribute('data-cont', el.id);
              b.classList.add('cont'); b.classList.remove('first');
              if (b.firstChild && b.firstChild.nodeType === 3) b.firstChild.data = b.firstChild.data.replace(/^\s+/, '');
              return [a, b];
            }
            /** The most of a block that fits where it is, and the rest; null when not even a line fits. */
            function split(item) {
              var el = item.el, isList = el.tagName !== 'P', units = isList ? el.children.length : words(el).length;
              if (units < 2) return null;
              var ws = isList ? null : words(el);
              function trial(n) {
                var parts = marked(isList ? cutList(el, n) : cutText(el, ws[n - 1]), el);
                var placeholder = { el: parts[0], chain: item.chain, top: item.top };
                put(placeholder);
                var ok = !overflowing(band.el);
                take(placeholder);
                return ok ? parts : null;
              }
              var lo = 1, hi = units - 1, best = null;
              while (lo <= hi) {
                var mid = (lo + hi) >> 1, got = trial(mid);
                if (got) { best = { n: mid, parts: got }; lo = mid + 1; } else hi = mid - 1;
              }
              // Leave at least a few words on each side, so a page doesn't start or end on a stray word.
              if (!best || (!isList && best.n < 3)) return null;
              return best.parts;
            }

            function keepsWithNext(el) { return /^H[1-6]$/.test(el.tagName); }
            function wantsPage(el) {
              var b = el.getAttribute && el.getAttribute('data-break');
              return b === 'page' || b === 'left' || b === 'right' ? b : null;
            }
            /** Starts a page (side: page, left or right), unless the page is still empty and on the right side. */
            function startPage(side) {
              closeBand(true);
              var fits = function () { return side === 'page' || (side === 'right') === page.right; };
              if (page.placed > 0) newPage();
              if (!fits()) { page.blank = true; page.sheet.classList.add('blank'); newPage(); }
            }

            // ---- pour ----
            var queue = items.slice(), placedOnPage = [];
            newPage();
            var starting = new Set();
            while (queue.length) {
              var item = queue.shift(), el = item.el;
              if (item.whole) {
                // A laid-out page (the title page, an art page) is a page of its own.
                startPage(wantsPage(item.top) || 'page');
                page.body.appendChild(el);
                page.placed++; page.topEl = el; page.whole = true;
                newPage(); placedOnPage = [];
                continue;
              }
              // A chapter starts a page (or the next right or left page, as it's set).
              if (item.top !== lastTop) {
                lastTop = item.top;
                startPage(wantsPage(item.top) || 'page');
                page.starts = item.top;
                placedOnPage = [];
              } else {
                // A section set to start a page (checked at its first block), or a block set to.
                var holder = item.chain.length > 1 ? item.chain[item.chain.length - 1] : null;
                var first = holder && !starting.has(holder);
                if (holder) starting.add(holder);
                var brk = (first && wantsPage(holder)) || (!item.again && wantsPage(el));
                if (brk) { startPage(brk); placedOnPage = []; }
              }
              if (el.classList && el.classList.contains('break')) {
                if (el.classList.contains('break-page') || el.classList.contains('break-left') || el.classList.contains('break-right')) {
                  startPage(el.classList.contains('break-left') ? 'left' : el.classList.contains('break-right') ? 'right' : 'page');
                  placedOnPage = [];
                  // The mark stays in the text, out of sight, so the editor can still find it.
                  if (!band) openBand(cols(el), false);
                  put(item);
                  continue;
                }
              }
              var span = el.classList && (el.classList.contains('span-all') || el.classList.contains('opener') || (el.tagName === 'H1' && el.classList.contains('title')));
              // An end note carries its own section's columns (it's drawn after the chapter's sections).
              var n = span || !item.chain.length ? 1 : el.hasAttribute && el.hasAttribute('data-columns') ? cols(el) : cols(item.chain[item.chain.length - 1]);
              if (!band || band.n !== n || band.span || span) openBand(n, span);
              put(item);
              if (!overflowing(band.el)) { placedOnPage.push(item); continue; }
              // It doesn't fit: split it where the column ends, or move it to the next page.
              take(item);
              var parts = splittable(el) ? split(item) : null;
              if (parts) {
                var head = { el: parts[0], chain: item.chain, top: item.top }, rest = { el: parts[1], chain: item.chain, top: item.top, again: true };
                put(head);
                queue.unshift(rest);
                newPage(); placedOnPage = [];
                continue;
              }
              if (page.placed === 0 && band.items === 0) {
                // Taller than a whole page: it goes here anyway, cut off at the page's foot.
                put(item); placedOnPage.push(item);
                newPage(); placedOnPage = [];
                continue;
              }
              // A heading never ends a page: it moves with what follows it.
              var back = [];
              while (placedOnPage.length && page.placed > 1) {
                var h = placedOnPage[placedOnPage.length - 1];
                if (!keepsWithNext(h.el) || h.el.closest('.band') !== band.el) break;
                placedOnPage.pop();
                take(h); h.again = true; back.unshift(h);
              }
              item.again = true;
              queue.unshift(item);
              for (var bi = back.length - 1; bi >= 0; bi--) queue.unshift(back[bi]);
              closeBand(true);
              newPage(); placedOnPage = [];
            }
            closeBand(true);
            // A last page left empty goes.
            while (pages.length > 1 && pages[pages.length - 1].placed === 0) { pages.pop().sheet.remove(); }

            // ---- headers, footers and page numbers ----
            var current = null;
            pages.forEach(function (p) {
              if (p.topEl) current = p.topEl;
              p.chapter = current;
            });
            function title(top) {
              if (!top) return '';
              var h = top.querySelector('h1.title, .opener') || null;
              var name = top.getAttribute('data-title');
              return name || (h ? h.textContent.trim() : '');
            }
            function running(choice, p) {
              if (choice === 'book') return S.bookTitle;
              if (choice === 'chapter') return title(p.chapter);
              if (choice === 'book-and-chapter') return p.right ? title(p.chapter) : S.bookTitle;
              return '';
            }
            function strip(where, p, text, number) {
              var d = document.createElement('div');
              d.className = where;
              var room = where === 'sheet-head' ? M.top : M.bottom;
              d.style.left = (p.right ? M.inside : M.outside) + 'px';
              d.style.width = bodyW + 'px';
              d.style.height = room + 'px';
              d.style[where === 'sheet-head' ? 'top' : 'bottom'] = '0px';
              var parts = [];
              if (text) { var t = document.createElement('span'); t.className = 'running'; t.textContent = text; parts.push(t); }
              if (number === 'outside' || number === 'center') { var f = document.createElement('span'); f.className = 'folio'; f.textContent = p.n; if (p.right) parts.push(f); else parts.unshift(f); }
              if (number === 'center') d.classList.add('center');
              if (!parts.length) return;
              parts.forEach(function (x) { d.appendChild(x); });
              p.sheet.appendChild(d);
            }
            pages.forEach(function (p) {
              if (p.blank || p.whole || p.placed === 0) return;
              var opening = p.starts !== null && p.starts !== undefined;
              var head = opening ? '' : running(S.header, p), foot = running(S.footer, p);
              var num = S.page_numbers;
              strip('sheet-head', p, head, num === 'top-outside' && !opening ? 'outside' : null);
              strip('sheet-foot', p, foot, num === 'bottom-outside' ? 'outside' : num === 'bottom-center' ? 'center' : null);
            });

            // What's left of the long page (its emptied holders) goes; the symbols stay, since every reference draws from them.
            Array.prototype.slice.call(main.children).forEach(function (c) { if (c !== sheets && !c.classList.contains('symbol-defs')) c.remove(); });
            // ---- the contents' page numbers ----
            document.querySelectorAll('.contents-row[href]').forEach(function (a) {
              var t = document.getElementById(a.getAttribute('href').slice(1)), sheet = t && t.closest('.sheet');
              var slot = a.querySelector('.contents-page');
              if (sheet && slot) { slot.textContent = sheet.getAttribute('data-page'); slot.title = 'Page ' + sheet.getAttribute('data-page'); slot.style.opacity = '1'; }
            });

            // ---- art that runs past the margins: its picture reaches the paper's edge on the sides it says ----
            document.querySelectorAll('.sheet [data-bleed]').forEach(function (box) {
              var sheet = box.closest('.sheet'), layer = null;
              Array.prototype.forEach.call(box.children, function (c) { if (c.classList.contains('art-layer')) layer = c; });
              if (!sheet || !layer) return;
              var b = box.getBoundingClientRect(), s = sheet.getBoundingClientRect(), how = box.getAttribute('data-bleed');
              var top = b.top + box.clientTop, left = b.left + box.clientLeft;
              var inW = box.clientWidth, inH = box.clientHeight;
              var sides = { top: how === 'all' || how.indexOf('top') === 0, bottom: how === 'all' || how.indexOf('bottom') === 0,
                            left: how === 'all' || how.indexOf('sides') >= 0, right: how === 'all' || how.indexOf('sides') >= 0 };
              if (how.indexOf('outside') >= 0) sides[sheet.classList.contains('right') ? 'right' : 'left'] = true;
              if (sides.top) layer.style.top = (s.top - top) + 'px';
              if (sides.left) layer.style.left = (s.left - left) + 'px';
              if (sides.bottom) layer.style.bottom = (top + inH - s.bottom) + 'px';
              if (sides.right) layer.style.right = (left + inW - s.right) + 'px';
              layer.style.borderRadius = '0';
              var band = box.closest('.band');
              if (band) band.classList.add('bleeds');
            });

            main.classList.remove('paging');
            document.documentElement.setAttribute('data-pages', pages.length);
            window.domainPaged = true;
            window.dispatchEvent(new Event('domain-paged'));
          }

          function start() {
            try { run(); }
            catch (e) { main.classList.remove('paging'); main.style.width = ''; if (window.console) console.error('Laying out the pages failed: ' + e.message); }
          }
          // A preview drawn while its tab is hidden has no size to measure with: everything would seem
          // to fit, with no margins (Matt, 2026-12-31: text off the side of the page, a section missing
          // until the view was switched). The pages are laid out once the page has a size.
          function sized() { return document.documentElement.clientWidth > 0 && document.documentElement.clientHeight > 0; }
          function whenSized(fn) {
            if (sized()) return fn();
            var done = false, go = function () { if (done || !sized()) return; done = true; if (ro) ro.disconnect(); clearInterval(timer); requestAnimationFrame(fn); };
            var ro = window.ResizeObserver ? new ResizeObserver(go) : null;
            if (ro) ro.observe(document.documentElement);
            var timer = setInterval(go, 300);
          }
          var ready = document.fonts && document.fonts.ready ? document.fonts.ready : Promise.resolve();
          ready.then(function () { requestAnimationFrame(function () { whenSized(start); }); });
        })();
        """;
}
