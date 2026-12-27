using System.Text;

namespace Domain.Source.Styling;

/// <summary>One property the properties panel can change on a publication, chapter, section or sidebar.</summary>
/// <param name="Type">text, role, number, color, or choice (with <paramref name="Choices"/>).</param>
/// <param name="PassesDown">
/// Whether what's inside takes it (the text's font, size, color, alignment) or it stays on the box
/// it's set on (background, border, padding, columns), as in CSS.
/// </param>
/// <param name="PageBox">Only for a box on a laid-out page (a section of the title page, the cover or the spine): offered there and nowhere else.</param>
/// <param name="Opening">How a chapter opens: offered on the publication and its chapters only.</param>
public sealed record FormatProp(string Key, string Label, string Type, bool PassesDown, string[]? Choices = null, bool PageBox = false, bool Opening = false);

/// <summary>
/// How a chapter opens (Matt, 2026-12-26): with nothing special, its first word as a drop word, its
/// first letter as a drop cap, or the letter drawn as art. The word itself is always the text
/// (written {dropword:Word}); the setting only says how it's drawn, so one switch on the
/// publication changes every chapter. Small screens (phones, the helper app) can have a plainer
/// opening of their own, as type roles have print and screen sizes.
/// </summary>
public static class Openings
{
    public const string None = "none";
    public const string DropWord = "drop-word";
    public const string DropCap = "drop-cap";
    public const string Image = "image";
    public static readonly string[] All = [None, DropWord, DropCap, Image];
    /// <summary>A chapter that says nothing opens with a drop word, as the book always has.</summary>
    public const string Default = DropWord;
    /// <summary>The page width at and below which the small-screen opening is drawn: where the page already narrows for phones.</summary>
    public const int SmallWidth = 700;

    /// <summary>A chapter's opening, and its opening on small screens, from its own format and then the publication's.</summary>
    public static (string Wide, string Small) Of(IReadOnlyDictionary<string, string> chapter, IReadOnlyDictionary<string, string> publication)
    {
        string? Get(string key) =>
            chapter.TryGetValue(key, out var c) && All.Contains(c) ? c : publication.TryGetValue(key, out var p) && All.Contains(p) ? p : null;
        var wide = Get("opening") ?? Default;
        return (wide, Get("opening_small") ?? wide);
    }
}

/// <summary>
/// Formatting overrides (Milestone 3, P6). Each level of the publication (the publication, a
/// chapter, a section, a sidebar) can hold a <c>format:</c> map in its file with only the
/// properties it changes; the rest come from the level above it, a preset, or the theme. The keys
/// are the theme's own preset keys, so a sidebar's preset and its overrides read the same way.
/// </summary>
public static class Formats
{
    public static readonly FormatProp[] All =
    [
        new("role", "Font role", "role", true),
        new("size", "Size", "text", true),
        new("font_style", "Slant", "choice", true, ["normal", "italic"]),
        new("text_align", "Align", "choice", true, ["left", "center", "right", "justify"]),
        new("hyphens", "Hyphens", "choice", true, ["auto", "manual", "none"]),
        new("line_height", "Line height", "text", true),
        new("color", "Text color", "color", true),
        new("background", "Background", "color", false),
        new("border_width", "Border", "text", false),
        new("border_color", "Border color", "color", false),
        new("border_radius", "Corners", "text", false),
        new("padding", "Padding", "text", false),
        new("columns", "Columns", "number", false),
        new("drop_shadow", "Drop shadow", "text", false),
        new("inner_shadow", "Inner shadow", "text", false),
        // A box on a laid-out page (Matt, 2026-12-26: the title in "2/3 the page as a bounding box"):
        // how much of the page's height it takes, and where its text sits in it.
        new("height", "Height", "text", false, PageBox: true),
        new("vertical_align", "Vertical align", "choice", false, ["top", "middle", "bottom"], PageBox: true),
        // How a chapter opens, and how it opens on a phone or in the helper app.
        new("opening", "Chapter opening", "choice", true, Openings.All, Opening: true),
        new("opening_small", "Opening on small screens", "choice", true, Openings.All, Opening: true),
    ];

    /// <summary>
    /// A page box's height: auto (as tall as its text), fill (an even share of what the other boxes
    /// leave), or a share of the page like 67%.
    /// </summary>
    public static bool IsBoxHeight(string value) =>
        value is "auto" or "fill" || (value.EndsWith('%') && double.TryParse(value[..^1], System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out var pct) && pct is > 0 and <= 100);

    public static FormatProp? Find(string key) => All.FirstOrDefault(p => p.Key == key);

    /// <summary>The <c>format:</c> map of a file's fields, as strings.</summary>
    public static Dictionary<string, string> Of(Dictionary<string, object?>? fields) =>
        (fields is not null && fields.TryGetValue("format", out var v) && v is Dictionary<string, object?> m ? m : new())
            .Where(kv => kv.Value is not null and not Dictionary<string, object?> and not List<object?>)
            .ToDictionary(kv => kv.Key, kv => kv.Value!.ToString()!);

    /// <summary>Why a value can't be set, or null when it can.</summary>
    public static string? Problem(Theme theme, string key, string value)
    {
        if (Find(key) is not { } prop) return $"{key} isn't a format property (they are {string.Join(", ", All.Select(p => p.Key))}).";
        if (value.Trim().Length == 0) return $"{prop.Label} needs a value; use reset to take it away.";
        if (!Theme.IsSafeValue(value)) return $"{prop.Label} can't hold ; {{ }} < > quotes or backslashes.";
        if (prop.Type == "role" && !theme.Roles.ContainsKey(value))
            return $"There's no font role {value} (the roles are {string.Join(", ", theme.Roles.Keys)}).";
        if (key == "height" && !IsBoxHeight(value.Trim()))
            return "Height is auto (as tall as its text), fill (a share of what's left), or a share of the page like 67%.";
        if (prop.Type == "number" && !(int.TryParse(value, out var n) && n is >= 1 and <= 6))
            return $"{prop.Label} is a whole number from 1 to 6.";
        if (prop.Choices is { } choices && !choices.Contains(value))
            return $"{prop.Label} is one of {string.Join(", ", choices)}.";
        return null;
    }

    /// <summary>The CSS for a set of overrides, for an element's style attribute. Values that can't be set are left out (check reports them).</summary>
    public static string Css(Theme theme, IReadOnlyDictionary<string, string> format)
    {
        if (format.Count == 0) return "";
        var decl = new List<string>();
        string? Ok(string key) => format.TryGetValue(key, out var v) && Problem(theme, key, v) is null ? v : null;
        if (Ok("role") is { } role)
        {
            decl.Add($"font-family: var(--role-{role}-font)");
            decl.Add($"font-weight: var(--role-{role}-weight)");
            if (theme.Roles[role].Get("screen") is not null) decl.Add($"font-size: var(--role-{role}-size)");
        }
        void Map(string key, string property) { if (Ok(key) is { } v) decl.Add($"{property}: {Palette.Css(theme, v)}"); }
        Map("size", "font-size");
        Map("font_style", "font-style");
        Map("text_align", "text-align");
        if (Rendering.ThemeCss.Hyphens(Ok("text_align"), Ok("hyphens")) is { } hy) decl.Add(hy);
        Map("line_height", "line-height");
        Map("color", "color");
        Map("background", "background");
        Map("padding", "padding");
        Map("border_radius", "border-radius");
        if (Ok("border_width") is { } bw) decl.Add($"border: {bw} solid {Palette.Css(theme, Ok("border_color") ?? "currentColor")}");
        else if (Ok("border_color") is { } bc) decl.Add($"border-color: {Palette.Css(theme, bc)}");
        if (Rendering.ThemeCss.Shadows(theme, Ok("drop_shadow"), Ok("inner_shadow")) is { } shadow) decl.Add($"box-shadow: {shadow}");
        if (Ok("columns") is { } cols) { decl.Add($"column-count: {cols}"); decl.Add("column-gap: 1.6rem"); }
        return string.Join("; ", decl);
    }
}
