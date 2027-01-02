using System.Text.RegularExpressions;

namespace Domain.Source.Styling;

/// <summary>A type role (title, headline, header, body, table) and its font settings.</summary>
public sealed class Role
{
    public required string Name { get; init; }
    public Dictionary<string, string> Props { get; init; } = new();
    public string Font => Props.GetValueOrDefault("font", "serif");
    public string? Get(string key) => Props.GetValueOrDefault(key);
}

/// <summary>A named style preset text can use: [callout], ::: sidebar, the drop word and so on.</summary>
public sealed class Preset
{
    public required string Name { get; init; }
    public Dictionary<string, string> Props { get; init; } = new();
    public string Kind => Props.GetValueOrDefault("kind", "");
    public string? Get(string key) => Props.GetValueOrDefault(key);
    public string Placement => Props.GetValueOrDefault("placement", "inline");
}

/// <summary>A font family: which files under fonts/ draw it, and the generic family to fall back on.</summary>
public sealed class FontFamily
{
    public required string Name { get; init; }
    public Dictionary<string, string> Props { get; init; } = new();
    public string? Get(string key) => Props.GetValueOrDefault(key);
    public string Fallback => Props.GetValueOrDefault("fallback", "serif");
}

public static class PresetKinds
{
    public const string Container = "container";
    public const string Paragraph = "paragraph";
    public const string Table = "table";
    public const string Inline = "inline";
    public static readonly string[] All = [Container, Paragraph, Table, Inline];
    /// <summary>Kinds a writer can create; inline presets are only drawn by the renderer's built-ins.</summary>
    public static readonly string[] Creatable = [Container, Paragraph, Table];
    public static readonly string[] Placements = ["margin", "inline", "chapter-end"];
}

/// <summary>
/// Unsaved edits from the format editor, by section, item and property.
/// A null value removes the property.
/// </summary>
public sealed class ThemeDrafts
{
    public Dictionary<string, Dictionary<string, string?>> Presets { get; set; } = new();
    public Dictionary<string, Dictionary<string, string?>> Roles { get; set; } = new();
    public Dictionary<string, Dictionary<string, string?>> Fonts { get; set; } = new();

    public bool IsEmpty => Presets.Values.Concat(Roles.Values).Concat(Fonts.Values).All(d => d.Count == 0);

    public IEnumerable<(string Section, string Item, Dictionary<string, string?> Props)> All() =>
        Presets.Select(kv => ("presets", kv.Key, kv.Value))
            .Concat(Roles.Select(kv => ("roles", kv.Key, kv.Value)))
            .Concat(Fonts.Select(kv => ("fonts", kv.Key, kv.Value)));
}

/// <summary>theme.yaml: fonts map families to files, roles map to fonts, presets hold the named styles.</summary>
public sealed partial class Theme
{
    public Dictionary<string, FontFamily> Fonts { get; } = new();
    public Dictionary<string, Role> Roles { get; } = new();
    public Dictionary<string, Preset> Presets { get; } = new();
    /// <summary>
    /// Where the publication is read (Milestone 3, P10): a hardcover page, a tablet, a phone, the
    /// helper app. Each has a width in CSS pixels and the rules the page follows there.
    /// </summary>
    public Dictionary<string, Dictionary<string, string>> Contexts { get; } = new();
    /// <summary>
    /// Reading themes beyond the light one the theme describes: each swaps the theme's colors
    /// for others. "dark" is drawn when the reader's device asks for dark.
    /// </summary>
    public Dictionary<string, Dictionary<string, string>> Schemes { get; } = new();
    /// <summary>The named colors presets can use, each with its light and dark value (see <see cref="Styling.Palette"/>).</summary>
    public Dictionary<string, Dictionary<string, string>> Palette { get; } = new();

    /// <summary>The five roles SPEC.md defines. Their names are fixed; their settings are not.</summary>
    public static readonly string[] RoleNames = ["title", "headline", "header", "body", "table"];

    /// <summary>Presets the renderer looks up by name, so they can be restyled but not renamed or deleted.</summary>
    public static readonly IReadOnlyDictionary<string, string> BuiltInPresets = new Dictionary<string, string>
    {
        ["dropword"] = "The renderer draws each chapter's opening word with it, when the chapter opens with a drop word.",
        ["dropcap"] = "The renderer draws a chapter's first letter with it, when the chapter opens with a drop cap.",
        ["domain"] = "The renderer draws references to records with a symbol or glyph (BODY, MIND, EGO) with it.",
        ["cell"] = "Tables hold ::: cell blocks, so the name is part of the table markup.",
        ["contents-part"] = "The renderer draws each book part's line of the table of contents with it.",
        ["contents-chapter"] = "The renderer draws each chapter's line of the table of contents with it.",
        ["contents-section"] = "The renderer draws each section's line of the table of contents with it.",
        ["cover"] = "The renderer draws the front cover in it: its colors, font and padding.",
        ["spine"] = "The renderer draws the spine in it: its colors and font, and its width is the spine's thickness.",
    };

    [GeneratedRegex(@"^[a-z][a-z0-9-]*$")]
    public static partial Regex PresetName();
    [GeneratedRegex(@"^[A-Za-z0-9][A-Za-z0-9 ]*[A-Za-z0-9]$|^[A-Za-z0-9]$")]
    public static partial Regex FontName();

    public static Theme Load(string path, string displayPath, DiagnosticBag diags)
    {
        var theme = new Theme();
        var map = Yaml.TryLoadFile(path, displayPath, diags);
        if (map is null) return theme;
        foreach (var (name, value) in map.Map("fonts") ?? new())
            theme.Fonts[name] = new FontFamily { Name = name, Props = Flatten(value) };
        foreach (var (name, value) in map.Map("roles") ?? new())
            theme.Roles[name] = new Role { Name = name, Props = Flatten(value) };
        foreach (var (name, value) in map.Map("presets") ?? new())
            theme.Presets[name] = new Preset { Name = name, Props = Flatten(value) };
        foreach (var (name, value) in map.Map("contexts") ?? new())
            theme.Contexts[name] = Flatten(value);
        foreach (var (name, value) in map.Map("schemes") ?? new())
            theme.Schemes[name] = Flatten(value);
        foreach (var (name, value) in map.Map("palette") ?? new())
            theme.Palette[name] = Flatten(value);
        return theme;
    }

    static Dictionary<string, string> Flatten(object? value) =>
        (value as Dictionary<string, object?> ?? new())
            .ToDictionary(kv => kv.Key, kv => kv.Value?.ToString() ?? "");

    /// <summary>A copy of this theme with unsaved edits applied (for live previews).</summary>
    public Theme With(ThemeDrafts drafts)
    {
        var copy = new Theme();
        foreach (var (k, f) in Fonts) copy.Fonts[k] = new FontFamily { Name = k, Props = Apply(f.Props, drafts.Fonts.GetValueOrDefault(k)) };
        foreach (var (k, r) in Roles) copy.Roles[k] = new Role { Name = k, Props = Apply(r.Props, drafts.Roles.GetValueOrDefault(k)) };
        foreach (var (k, p) in Presets) copy.Presets[k] = new Preset { Name = k, Props = Apply(p.Props, drafts.Presets.GetValueOrDefault(k)) };
        foreach (var (k, c) in Contexts) copy.Contexts[k] = c;
        foreach (var (k, c) in Schemes) copy.Schemes[k] = c;
        foreach (var (k, c) in Palette) copy.Palette[k] = c;
        return copy;
    }

    static Dictionary<string, string> Apply(Dictionary<string, string> props, Dictionary<string, string?>? edits)
    {
        var result = new Dictionary<string, string>(props);
        if (edits is null) return result;
        foreach (var (key, value) in edits)
        {
            if (value is null) result.Remove(key);
            else result[key] = value;
        }
        return result;
    }

    /// <summary>Characters a property value may not hold, so a value can never break out of its CSS declaration.</summary>
    public static bool IsSafeValue(string value) => value.IndexOfAny([';', '{', '}', '<', '>', '\n', '\r', '"', '\\', '\'']) < 0;
}
