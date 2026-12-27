using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Domain.Source.Styling;

namespace Domain.Source.Rendering;

/// <summary>
/// Contexts and reading themes (Milestone 3, P10), from theme.yaml's contexts: and schemes:.
/// A context is a place the publication is read, with its width and rules; the editor's preview
/// sizes itself to one. A reading theme (scheme) swaps the page's colors: the page carries each
/// one as CSS, drawn by a class on the page, and "dark" also when the reader's device asks for
/// dark, so every viewer draws the same dark version.
/// </summary>
public static partial class Display
{
    /// <param name="Settings">The context's own settings as written, for the print page's settings (margins, header, footer, page numbers).</param>
    public sealed record ContextInfo(string Name, string Label, int Width, int? Height, double Scale, string Sidebars, IReadOnlyDictionary<string, string> Settings)
    {
        /// <summary>A printed page: a context with a page height. Its preview is drawn as real pages (<see cref="PrintLayout"/>).</summary>
        public bool IsPrint => Height is not null;
        /// <summary>A print page setting, or its default (<see cref="PrintLayout.Defaults"/>).</summary>
        public string Print(string key) =>
            Settings.TryGetValue(key, out var v) && v.Trim().Length > 0 && PrintLayout.Problem(key, v.Trim()) is null ? v.Trim() : PrintLayout.Defaults[key];
    }

    public static readonly string[] SidebarRules = ["page", "inline"];

    public static ContextInfo? Context(Theme theme, string name)
    {
        if (!theme.Contexts.TryGetValue(name, out var c)) return null;
        int.TryParse(c.GetValueOrDefault("width"), out var width);
        int? height = int.TryParse(c.GetValueOrDefault("height"), out var h) ? h : null;
        var scale = double.TryParse(c.GetValueOrDefault("font_scale"), NumberStyles.Float, CultureInfo.InvariantCulture, out var f) ? f : 1;
        return new ContextInfo(name, c.GetValueOrDefault("label") ?? name, width, height, scale, c.GetValueOrDefault("sidebars") ?? "page", c);
    }

    /// <summary>
    /// The print version (Matt, 2026-12-27: margins "global to the print version"): the first context
    /// with a page height, which is the hardcover page. Null when the theme has none.
    /// </summary>
    public static ContextInfo? PrintContext(Theme theme) => Contexts(theme).FirstOrDefault(c => c.IsPrint);

    public static IEnumerable<ContextInfo> Contexts(Theme theme) => theme.Contexts.Keys.Select(k => Context(theme, k)!);

    /// <summary>Problems with the contexts and schemes, as (message, is error) pairs, for check.</summary>
    public static IEnumerable<(string Message, bool Error)> Problems(Theme theme)
    {
        foreach (var (name, c) in theme.Contexts)
        {
            if (!int.TryParse(c.GetValueOrDefault("width"), out var w) || w is < 200 or > 3000)
                yield return ($"Context {name}: width is a whole number of pixels from 200 to 3000.", true);
            if (c.TryGetValue("height", out var h) && !(int.TryParse(h, out var hv) && hv is >= 200 and <= 4000))
                yield return ($"Context {name}: height is a whole number of pixels from 200 to 4000.", true);
            if (c.TryGetValue("font_scale", out var f) && !(double.TryParse(f, NumberStyles.Float, CultureInfo.InvariantCulture, out var fv) && fv is >= 0.5 and <= 2))
                yield return ($"Context {name}: font_scale is a number from 0.5 to 2.", true);
            if (c.TryGetValue("sidebars", out var sb) && !SidebarRules.Contains(sb))
                yield return ($"Context {name}: sidebars is page (as the page's width decides) or inline.", true);
            foreach (var (key, value) in c.Where(kv => PrintLayout.Defaults.ContainsKey(kv.Key)))
            {
                if (!c.ContainsKey("height"))
                    yield return ($"Context {name}: {key} is a print page setting, for a context with a height (a printed page).", false);
                else if (PrintLayout.Problem(key, value.Trim()) is { } problem)
                    yield return ($"Context {name}: {problem}", true);
            }
            foreach (var key in c.Keys.Where(k => k is not ("label" or "width" or "height" or "font_scale" or "sidebars") && !PrintLayout.Defaults.ContainsKey(k)))
                yield return ($"Context {name}: {key} isn't a context setting (label, width, height, font_scale, sidebars, {string.Join(", ", PrintLayout.Defaults.Keys)}).", false);
        }
        foreach (var (message, error) in Palette.Problems(theme)) yield return (message, error);
        foreach (var (name, swaps) in theme.Schemes)
        {
            if (name == "light") yield return ("Scheme light: the theme's own colors are the light theme; list only the others.", false);
            foreach (var (from, to) in swaps)
            {
                if (!HexColor().IsMatch(from)) yield return ($"Scheme {name}: {from} isn't a color like \"#f4edda\".", true);
                if (!Theme.IsSafeValue(to) || to.Trim().Length == 0) yield return ($"Scheme {name}: {from} can't become {to}.", true);
            }
        }
    }

    [GeneratedRegex("^#(?:[0-9a-fA-F]{3}|[0-9a-fA-F]{6})$")]
    private static partial Regex HexColor();

    /// <summary>The CSS that puts the page in a context: its type scale and sidebar rule.</summary>
    public static string ContextCss(Theme theme, string? name)
    {
        if (name is null || Context(theme, name) is not { } c) return "";
        var css = new StringBuilder();
        if (Math.Abs(c.Scale - 1) > 0.001) css.AppendLine($"html {{ font-size: {(c.Scale * 100).ToString("0.##", CultureInfo.InvariantCulture)}%; }}");
        if (c.Sidebars == "inline")
            css.AppendLine(".placement-margin { float: none !important; width: auto !important; margin: 1.2rem 0 !important; }");
        return css.ToString();
    }

    // ---- reading themes ----

    /// <summary>
    /// The reading themes beyond light, each with the colors it swaps: theme.yaml's schemes:, and
    /// dark with the palette's dark values too (the scheme's own entries win), as SchemesCss draws
    /// them. The palette alone makes a dark theme, so a theme whose colors all moved into the
    /// palette still has one.
    /// </summary>
    public static Dictionary<string, Dictionary<string, string>> Schemes(Theme theme)
    {
        var all = new Dictionary<string, Dictionary<string, string>>();
        foreach (var (name, swaps) in theme.Schemes)
        {
            var copy = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var (from, to) in swaps) copy.TryAdd(from, to);
            all[name] = copy;
        }
        if (theme.Palette.Count > 0)
        {
            if (!all.TryGetValue("dark", out var dark)) all["dark"] = dark = new(StringComparer.OrdinalIgnoreCase);
            foreach (var (light, to) in Palette.Swaps(theme)) dark.TryAdd(light, to);
        }
        return all;
    }

    sealed record Rule(string Selector, List<string> Declarations);

    /// <summary>
    /// The CSS for every scheme: each rule of <paramref name="css"/> that uses a color the scheme
    /// swaps, with the swapped colors, under html.scheme-NAME; and the dark one again for devices
    /// set to dark, unless the page is held to light with html.scheme-light.
    /// </summary>
    public static string SchemesCss(Theme theme, string css)
    {
        var sb = new StringBuilder();
        // The palette's dark values are the dark scheme too: its colors join the swap list (the
        // scheme's own entries win), and its variables take their dark values.
        var schemes = theme.Schemes.ToDictionary(kv => kv.Key, kv => kv.Value);
        if (theme.Palette.Count > 0) schemes.TryAdd("dark", new());
        foreach (var (name, swaps) in schemes)
        {
            var map = swaps.Where(kv => HexColor().IsMatch(kv.Key) && Theme.IsSafeValue(kv.Value) && kv.Value.Trim().Length > 0)
                           .ToDictionary(kv => kv.Key.ToLowerInvariant(), kv => kv.Value.Trim());
            var vars = "";
            if (name == "dark")
            {
                foreach (var (light, dark) in Palette.Swaps(theme)) map.TryAdd(light, dark);
                vars = Palette.DarkDeclarations(theme);
            }
            if ((map.Count == 0 && vars.Length == 0) || !SafeName().IsMatch(name)) continue;
            sb.Append(Swapped(css, map, $"html.scheme-{name}"));
            if (vars.Length > 0) sb.Append($"html.scheme-{name} {{ {vars}; }}\n");
            if (name == "dark")
            {
                sb.Append("@media (prefers-color-scheme: dark) {\n").Append(Swapped(css, map, "html:not(.scheme-light)"));
                if (vars.Length > 0) sb.Append($"html:not(.scheme-light) {{ {vars}; }}\n");
                sb.Append("}\n");
            }
        }
        return sb.ToString();
    }

    [GeneratedRegex("^[a-z][a-z0-9-]*$")]
    private static partial Regex SafeName();
    [GeneratedRegex("#[0-9a-fA-F]{8}\\b|#[0-9a-fA-F]{6}\\b|#[0-9a-fA-F]{3}\\b")]
    private static partial Regex AnyHex();

    /// <summary>A color's swap: #rrggbbaa (a color at an opacity) swaps its #rrggbb and keeps the opacity.</summary>
    static string? Swap(Dictionary<string, string> map, string hex)
    {
        var h = hex.ToLowerInvariant();
        if (map.TryGetValue(h, out var to)) return to;
        if (h.Length == 9 && map.TryGetValue(h[..7], out var baseTo))
            return Regex.IsMatch(baseTo, "^#[0-9a-fA-F]{6}$") ? baseTo + h[7..] : null;
        return null;
    }

    static string Swapped(string css, Dictionary<string, string> map, string scope)
    {
        var sb = new StringBuilder();
        foreach (var (media, rules) in Parse(css))
        {
            var body = new StringBuilder();
            foreach (var rule in rules)
            {
                var decls = rule.Declarations
                    .Where(d => AnyHex().Matches(d).Any(m => Swap(map, m.Value) is not null))
                    .Select(d => AnyHex().Replace(d, m => Swap(map, m.Value) ?? m.Value))
                    .ToList();
                if (decls.Count == 0) continue;
                var selectors = rule.Selector.Split(',').Select(x => Scope(x.Trim(), scope));
                body.Append(string.Join(", ", selectors)).Append(" { ").Append(string.Join("; ", decls)).Append("; }\n");
            }
            if (body.Length == 0) continue;
            if (media is null) sb.Append(body);
            else sb.Append(media).Append(" {\n").Append(body).Append("}\n");
        }
        return sb.ToString();
    }

    static string Scope(string selector, string scope) =>
        selector.StartsWith("html") ? scope + selector[4..]
        : selector.StartsWith(":root") ? scope + selector[5..]
        : scope + " " + selector;

    /// <summary>A plain reading of the CSS this tool writes: rules, and rules inside one level of @media. Comments and @font-face are skipped.</summary>
    static List<(string? Media, List<Rule> Rules)> Parse(string css)
    {
        css = Regex.Replace(css, @"/\*.*?\*/", "", RegexOptions.Singleline);
        var result = new List<(string?, List<Rule>)>();
        int i = 0;
        List<Rule> Block(string text)
        {
            var rules = new List<Rule>();
            int j = 0;
            while (j < text.Length)
            {
                int open = text.IndexOf('{', j);
                if (open < 0) break;
                int close = text.IndexOf('}', open);
                if (close < 0) break;
                var sel = text[j..open].Trim();
                var decls = text[(open + 1)..close].Split(';').Select(x => x.Trim()).Where(x => x.Length > 0).ToList();
                if (sel.Length > 0 && !sel.StartsWith('@')) rules.Add(new Rule(sel, decls));
                j = close + 1;
            }
            return rules;
        }
        var top = new StringBuilder();
        while (i < css.Length)
        {
            int at = css.IndexOf('@', i);
            if (at < 0) { top.Append(css[i..]); break; }
            top.Append(css[i..at]);
            int open = css.IndexOf('{', at);
            if (open < 0) break;
            // Find the matching close brace.
            int depth = 0, k = open;
            for (; k < css.Length; k++)
            {
                if (css[k] == '{') depth++;
                else if (css[k] == '}' && --depth == 0) break;
            }
            var head = css[at..open].Trim();
            if (head.StartsWith("@media")) result.Add((head, Block(css[(open + 1)..Math.Min(k, css.Length)])));
            i = k + 1;
        }
        result.Insert(0, (null, Block(top.ToString())));
        return result;
    }
}
