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

public static class PresetKinds
{
    public const string Container = "container";
    public const string Paragraph = "paragraph";
    public const string Table = "table";
    public const string Inline = "inline";
    public static readonly string[] All = [Container, Paragraph, Table, Inline];
    public static readonly string[] Placements = ["margin", "inline", "chapter-end"];
}

/// <summary>theme.yaml: roles map to fonts, presets hold the named styles.</summary>
public sealed class Theme
{
    public Dictionary<string, Role> Roles { get; } = new();
    public Dictionary<string, Preset> Presets { get; } = new();

    public static Theme Load(string path, string displayPath, DiagnosticBag diags)
    {
        var theme = new Theme();
        var map = Yaml.TryLoadFile(path, displayPath, diags);
        if (map is null) return theme;
        foreach (var (name, value) in map.Map("roles") ?? new())
            theme.Roles[name] = new Role { Name = name, Props = Flatten(value) };
        foreach (var (name, value) in map.Map("presets") ?? new())
            theme.Presets[name] = new Preset { Name = name, Props = Flatten(value) };
        return theme;
    }

    static Dictionary<string, string> Flatten(object? value) =>
        (value as Dictionary<string, object?> ?? new())
            .ToDictionary(kv => kv.Key, kv => kv.Value?.ToString() ?? "");

    /// <summary>A copy of this theme with some presets' properties replaced (for live previews).</summary>
    public Theme With(IReadOnlyDictionary<string, Dictionary<string, string>> overrides)
    {
        var copy = new Theme();
        foreach (var (k, r) in Roles) copy.Roles[k] = r;
        foreach (var (k, p) in Presets)
        {
            var props = new Dictionary<string, string>(p.Props);
            if (overrides.TryGetValue(k, out var o))
                foreach (var (key, val) in o) props[key] = val;
            copy.Presets[k] = new Preset { Name = k, Props = props };
        }
        return copy;
    }

    /// <summary>Characters a property value may not hold, so a value can never break out of its CSS declaration.</summary>
    public static bool IsSafeValue(string value) => value.IndexOfAny([';', '{', '}', '<', '>', '\n', '\r', '"', '\\']) < 0;
}
