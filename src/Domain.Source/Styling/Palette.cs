using System.Text.RegularExpressions;

namespace Domain.Source.Styling;

/// <param name="Use">What the color mostly does where the presets use it: surface, line or text.
/// The editor's suggest button turns light into dark (and back) by it, the way the dark window does.</param>
public sealed record PaletteEntry(string Name, string Light, string Dark, string Use);

/// <summary>
/// The theme's palette (Matt, 2026-12-26: "i'd rather pick colors in a specific place for the
/// presets, and then assign colors from a menu"). Each color is named once in theme.yaml's
/// palette: with its light and its dark value; a preset (or a format override) names it instead of
/// writing a color, optionally at an opacity: <c>background: parchment</c>, <c>background:
/// parchment 85%</c>. The page draws each name as a CSS variable that the dark reading theme
/// changes, so a named color goes dark everywhere it's used, overrides included.
/// </summary>
public static partial class Palette
{
    [GeneratedRegex(@"^(?<name>[a-z][a-z0-9-]*)(?:\s+(?<pct>\d{1,3})%)?$")]
    private static partial Regex Ref();
    [GeneratedRegex(@"^#(?:[0-9a-fA-F]{3}|[0-9a-fA-F]{6}|[0-9a-fA-F]{8})$")]
    public static partial Regex HexColor();
    [GeneratedRegex(@"^[a-z][a-z0-9-]*$")]
    public static partial Regex NameShape();

    /// <summary>Preset keys that hold a color, and what the color does there.</summary>
    public static readonly IReadOnlyDictionary<string, string> ColorKeys = new Dictionary<string, string>
    {
        ["background"] = "surface", ["color"] = "text", ["border_color"] = "line",
        ["drop_shadow"] = "line", ["inner_shadow"] = "line", ["text_shadow"] = "line", ["text_outline"] = "line",
    };

    public static IEnumerable<PaletteEntry> Entries(Theme theme) => theme.Palette.Select(kv =>
        new PaletteEntry(kv.Key, kv.Value.GetValueOrDefault("light") ?? "", kv.Value.GetValueOrDefault("dark") ?? "", UseOf(theme, kv.Key)));

    /// <summary>Surface, line or text: how the presets mostly use a palette color (surface when none do yet).</summary>
    public static string UseOf(Theme theme, string name)
    {
        var uses = theme.Presets.Values.SelectMany(p => p.Props)
            .Where(kv => ColorKeys.ContainsKey(kv.Key) && Names(kv.Value).Contains(name))
            .Select(kv => ColorKeys[kv.Key]).ToList();
        return uses.Count == 0 ? "surface" : uses.GroupBy(u => u).OrderByDescending(g => g.Count()).First().Key;
    }

    /// <summary>The palette names a value mentions (a color, or a shadow's color at its end).</summary>
    public static IEnumerable<string> Names(string value)
    {
        var parts = value.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < parts.Length; i++)
            if (NameShape().IsMatch(parts[i]) && parts[i] is not ("transparent" or "currentcolor" or "inset" or "none"))
                yield return parts[i];
    }

    public static string Var(string name) => $"var(--pal-{name})";

    /// <summary>
    /// A value as CSS: a palette name becomes its variable (with an opacity, a mix with
    /// transparent); a shadow's color at its end is read the same way; anything else is left as is.
    /// </summary>
    public static string Css(Theme theme, string value)
    {
        var v = value.Trim();
        if (One(theme, v) is { } css) return css;
        // A shadow: "2px 2px 0px parchment 40%" or "1px 1px 0px #00000033".
        var m = Regex.Match(v, @"^(?<lengths>(?:-?[\d.]+[a-z%]*\s+){1,3}-?[\d.]+[a-z%]*)\s+(?<color>.+)$");
        if (m.Success && One(theme, m.Groups["color"].Value) is { } color) return m.Groups["lengths"].Value + " " + color;
        return v;
    }

    static string? One(Theme theme, string v)
    {
        var m = Ref().Match(v.Trim());
        if (!m.Success || !theme.Palette.ContainsKey(m.Groups["name"].Value)) return null;
        var name = m.Groups["name"].Value;
        if (!m.Groups["pct"].Success) return Var(name);
        var pct = Math.Clamp(int.Parse(m.Groups["pct"].Value), 0, 100);
        return pct == 100 ? Var(name) : $"color-mix(in srgb, {Var(name)} {pct}%, transparent)";
    }

    /// <summary>Whether a value is a palette name (with or without an opacity) the theme has.</summary>
    public static bool IsRef(Theme theme, string value) => One(theme, value) is not null;

    /// <summary>The variables for :root, at their light values.</summary>
    public static string RootDeclarations(Theme theme) => string.Concat(Entries(theme)
        .Where(e => HexColor().IsMatch(e.Light) && NameShape().IsMatch(e.Name))
        .Select(e => $"  --pal-{e.Name}: {e.Light};\n"));

    /// <summary>The variables at their dark values, for the dark reading theme.</summary>
    public static string DarkDeclarations(Theme theme) => string.Join("; ", Entries(theme)
        .Where(e => HexColor().IsMatch(e.Dark) && NameShape().IsMatch(e.Name))
        .Select(e => $"--pal-{e.Name}: {e.Dark}"));

    /// <summary>
    /// Each palette color's light value and the dark one that replaces it, so a color written out
    /// (in the page's own styles, or a preset that doesn't name the palette) goes dark the same way.
    /// </summary>
    public static Dictionary<string, string> Swaps(Theme theme)
    {
        var map = new Dictionary<string, string>();
        foreach (var e in Entries(theme))
            if (HexColor().IsMatch(e.Light) && e.Light.Length <= 7 && HexColor().IsMatch(e.Dark))
                map.TryAdd(e.Light.ToLowerInvariant(), e.Dark);
        return map;
    }

    /// <summary>Problems with the palette, as (message, is error) pairs, for check.</summary>
    public static IEnumerable<(string Message, bool Error)> Problems(Theme theme)
    {
        foreach (var (name, props) in theme.Palette)
        {
            if (!NameShape().IsMatch(name))
                yield return ($"Palette {name}: a name is lowercase letters, digits and hyphens, starting with a letter.", true);
            if (name is "transparent" or "inherit" or "initial" or "none" or "currentcolor")
                yield return ($"Palette {name}: that name means something else in CSS; pick another.", true);
            foreach (var key in new[] { "light", "dark" })
                if (!HexColor().IsMatch(props.GetValueOrDefault(key) ?? ""))
                    yield return ($"Palette {name}: {key} is a color like \"#f4edda\".", true);
            foreach (var key in props.Keys.Where(k => k is not ("light" or "dark")))
                yield return ($"Palette {name}: {key} isn't a palette setting (light, dark).", false);
        }
        foreach (var p in theme.Presets.Values)
            foreach (var (key, value) in p.Props.Where(kv => ColorKeys.ContainsKey(kv.Key)))
                foreach (var n in Names(value).Where(n => !theme.Palette.ContainsKey(n) && !IsCssColorName(n)))
                    yield return ($"Preset {p.Name}.{key}: {n} isn't in the palette.", true);
    }

    /// <summary>CSS's own color words a preset may still write (red, white...); anything else that reads as a name must be in the palette.</summary>
    static bool IsCssColorName(string n) => n is "black" or "white" or "red" or "green" or "blue" or "gray" or "grey" or "silver"
        or "maroon" or "purple" or "olive" or "navy" or "teal" or "aqua" or "fuchsia" or "lime" or "yellow" or "orange" or "brown";
}
