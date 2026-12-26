using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Domain.Source.Server;

/// <summary>
/// The editor window's own dark theme (Matt, 2026-12-24: "places like the editor where im likely to
/// spend a lot of time would be more comfortable in a dark theme"). It isn't a second stylesheet to
/// keep in step: each page's light CSS is turned into dark overrides when it's served, every color
/// flipped in lightness with its hue kept, under html.ui-dark. Rules that are already dark (the text
/// panel, the header) and rules marked /*light*/ (book previews) are left as they are. The book's
/// own reading themes are separate and unchanged.
/// </summary>
public static partial class UiTheme
{
    [GeneratedRegex(@"<style>(.*?)</style>", RegexOptions.Singleline)]
    private static partial Regex StyleBlock();
    [GeneratedRegex(@"([^{}]+)\{([^{}]*)\}")]
    private static partial Regex Rule();
    [GeneratedRegex(@"#(?:[0-9a-fA-F]{6}|[0-9a-fA-F]{3})\b")]
    private static partial Regex Hex();

    static readonly string[] ColorProps =
        ["color", "background", "background-color", "border", "border-color", "border-top", "border-bottom", "border-left",
         "border-right", "border-top-color", "border-bottom-color", "border-left-color", "border-right-color", "outline",
         "outline-color", "text-decoration-color", "fill", "stroke", "caret-color", "accent-color"];

    /// <summary>
    /// A page with its dark overrides added and the script that turns them on: the window's choice is
    /// kept in the browser's storage (dark unless set to light), and every open page follows a change.
    /// </summary>
    public static string WithDark(string html)
    {
        var css = string.Concat(StyleBlock().Matches(html).Select(m => m.Groups[1].Value));
        var dark = DarkOverrides(css);
        const string script = """
            <script>
            (function () {
              function apply() { var t = 'dark'; try { t = localStorage.getItem('ui.theme') || 'dark'; } catch (e) {} document.documentElement.classList.toggle('ui-dark', t === 'dark'); }
              apply();
              window.addEventListener('storage', function (e) { if (e.key === 'ui.theme') apply(); });
              window.uiTheme = { apply: apply, set: function (t) { try { localStorage.setItem('ui.theme', t); } catch (e) {} apply(); } };
            })();
            </script>
            """;
        var inject = $"<style id=\"ui-dark\">\n{dark}</style>\n{script}\n";
        var at = html.IndexOf("</head>", StringComparison.Ordinal);
        return at < 0 ? inject + html : html.Insert(at, inject);
    }

    /// <summary>Dark versions of the color declarations in a stylesheet, each rule under html.ui-dark.</summary>
    public static string DarkOverrides(string css)
    {
        // Native controls and scrollbars in dark, and controls that would keep the browser's black text.
        var sb = new StringBuilder("html.ui-dark { color-scheme: dark; }\n" +
            // Under :where, so it weighs nothing: a page rule that gives a control its own color (the
            // picked tab's dark text on its light ground) always wins over it.
            ":where(html.ui-dark) :where(input, select, textarea, button) { color: inherit; }\n");
        css = Regex.Replace(css.Replace("/*light*/", "keep-light: 1;"), @"/\*.*?\*/", "", RegexOptions.Singleline);
        var rules = Rule().Matches(css).Select(m => (Selector: m.Groups[1].Value.Trim(), Decls: m.Groups[2].Value.Split(';')
            .Select(d => d.Trim()).Where(d => d.Contains(':')).ToList())).Where(r => !r.Selector.StartsWith('@')).ToList();
        // Rules that are already dark (a dark background, like the header and the text panel), and
        // everything inside what they style, stay as they are.
        bool IsDark(List<string> decls) =>
            decls.Any(d => Prop(d) is "background" or "background-color" && Hex().Matches(d).Any(h => Lightness(h.Value) < 0.35));
        // A dark surface is a rule with a dark background and light text (the header, the text panel);
        // a dark hover or a dark handle alone doesn't make everything under its name dark.
        bool LightText(List<string> decls) =>
            decls.Any(d => Prop(d) == "color" && Hex().Matches(d).Any(h => Lightness(h.Value) > 0.65));
        var darkRoots = rules.Where(r => IsDark(r.Decls) && LightText(r.Decls))
            .SelectMany(r => r.Selector.Split(',').Select(x => x.Trim().Split(' ', '>')[0].Split(':')[0]))
            .Where(x => x.Length > 0 && x is not ("html" or "body" or "*")).ToHashSet();
        foreach (var (rawSelector, decls) in rules)
        {
            if (decls.Any(d => d.StartsWith("keep-light")) || IsDark(decls)) continue;
            var parts = rawSelector.Split(',').Select(x => x.Trim()).Where(x => !darkRoots.Contains(x.Split(' ', '>')[0].Split(':')[0])).ToList();
            if (parts.Count == 0) continue;
            var selector = string.Join(", ", parts);
            var changed = decls.Where(d => ColorProps.Contains(Prop(d)) && Hex().IsMatch(d))
                .Select(d => Hex().Replace(d, h => Flip(h.Value, Role(Prop(d))))).ToList();
            if (changed.Count == 0) continue;
            sb.Append(Scope(selector)).Append(" { ").Append(string.Join("; ", changed)).Append("; }\n");
        }
        return sb.ToString();
    }

    static string Prop(string decl) => decl[..decl.IndexOf(':')].Trim().ToLowerInvariant();

    /// <summary>Each selector of a list under html.ui-dark (html itself becomes html.ui-dark).</summary>
    static string Scope(string selector) => string.Join(", ", selector.Split(',').Select(s =>
    {
        s = s.Trim();
        if (s == "html") return "html.ui-dark";
        if (s.StartsWith("html ")) return "html.ui-dark " + s[5..];
        return "html.ui-dark " + s;
    }));

    static (double R, double G, double B) Rgb(string hex)
    {
        var h = hex.TrimStart('#');
        if (h.Length == 3) h = string.Concat(h.Select(c => $"{c}{c}"));
        return (int.Parse(h[..2], NumberStyles.HexNumber) / 255.0, int.Parse(h[2..4], NumberStyles.HexNumber) / 255.0,
                int.Parse(h[4..], NumberStyles.HexNumber) / 255.0);
    }

    static double Lightness(string hex)
    {
        var (r, g, b) = Rgb(hex);
        return (Math.Max(r, Math.Max(g, b)) + Math.Min(r, Math.Min(g, b))) / 2;
    }

    /// <summary>What a color does in a declaration: fills a surface, draws a line, or colors text.</summary>
    public enum Use { Surface, Line, Text }

    static Use Role(string prop) => prop switch
    {
        "background" or "background-color" or "fill" => Use.Surface,
        "color" or "caret-color" or "text-decoration-color" => Use.Text,
        _ => Use.Line,
    };

    /// <summary>
    /// The color with its lightness turned over, its hue kept: surfaces go dark (paper becomes a warm
    /// near-black, a mid-tone backdrop a deep brown), text goes light, lines sit between. The rule
    /// itself is Styling.ColorMath, shared with the palette's suggest buttons.
    /// </summary>
    public static string Flip(string hex, Use use = Use.Text) =>
        Domain.Source.Styling.ColorMath.ToDark(hex, use switch { Use.Surface => "surface", Use.Line => "line", _ => "text" });
}
