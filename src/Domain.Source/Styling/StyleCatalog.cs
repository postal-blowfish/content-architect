namespace Domain.Source.Styling;

/// <summary>One property a theme entry can carry, with what the editor needs to offer it.</summary>
/// <param name="Type">color, length, text, number, select, role, font, file.</param>
/// <param name="Kinds">Preset kinds the property applies to; null for all.</param>
public sealed record PropertySpec(
    string Key, string Type, string Help, string Default,
    string[]? Options = null, string[]? Kinds = null, string[]? Roles = null, bool Required = false);

/// <summary>
/// The properties the renderer understands, per section. The checker warns about any other key,
/// and the format editor offers these when adding a property.
/// </summary>
public static class StyleCatalog
{
    static readonly string[] Containers = [PresetKinds.Container];
    static readonly string[] Boxes = [PresetKinds.Container, PresetKinds.Paragraph, PresetKinds.Table];

    public static readonly PropertySpec[] Preset =
    [
        new("role", "role", "Type role: gives the font, size and weight unless overridden below.", "body"),
        new("font", "font", "Use this font family instead of the role's.", "Source Serif 4"),
        new("placement", "select", "margin: beside the text; inline: in the text; chapter-end: after the chapter's last passage.", "inline", PresetKinds.Placements, Containers),
        new("width", "length", "Width of a margin box beside the text on a wide screen. On a box in the text, its width: it sits centered unless box side says otherwise, and fit-content shrinks it to its widest line. On the spine, its thickness.", "15rem", Kinds: Containers),
        new("print_width", "length", "Width of a margin box on a printed page, where it flows in its column: a share of the column like 88%, or a length. Small screens draw it full width.", "88%", Kinds: Containers),
        new("box_side", "select", "Which side of its column a box narrower than the column keeps to.", "right", ["left", "center", "right"], Boxes),
        new("margin", "length", "Space outside the border (one value, or top/bottom then left/right).", "1.2rem 0", Kinds: Boxes),
        new("span", "select", "On a printed page with columns: all runs the box across every column, as for a wide table or art; none keeps it in its column.", "all", ["none", "all"], Boxes),
        new("size", "length", "Font size, overriding the role's (1.2em, 0.9rem...).", "1em"),
        new("font_weight", "select", "Weight: 400 regular, 700 bold.", "400", ["300", "400", "500", "600", "700", "800", "900"]),
        new("font_style", "select", "Italic or upright.", "italic", ["normal", "italic"]),
        new("font_variant", "select", "Small capitals.", "small-caps", ["normal", "small-caps"]),
        new("text_transform", "select", "Change letter case.", "uppercase", ["none", "uppercase", "lowercase", "capitalize"]),
        new("letter_spacing", "length", "Space between letters (0.04em...).", "0.04em"),
        new("line_height", "number", "Line height as a multiple of the font size.", "1.5"),
        new("text_align", "select", "Alignment. justify lines up both edges by widening the gaps between words, and turns on hyphens so the gaps stay even.", "left", ["left", "center", "right", "justify"]),
        new("hyphens", "select", "Break long words at line ends with a hyphen. auto: wherever the dictionary allows (justified text does this by itself); manual: only at soft hyphens typed in; none: never.", "auto", ["auto", "manual", "none"]),
        new("color", "color", "Text color.", "#2b2418"),
        new("background", "color", "Background color (or transparent).", "#f4edda", Kinds: Boxes),
        new("border_width", "length", "Border thickness; 0px for none.", "1px", Kinds: Boxes),
        new("border_color", "color", "Border color.", "#bfa877", Kinds: Boxes),
        new("border_radius", "length", "Corner rounding.", "6px", Kinds: Boxes),
        new("padding", "length", "Space inside the border (one value, or top/bottom then left/right).", "0.8rem 1rem", Kinds: Boxes),
        new("drop_shadow", "shadow", "A shadow under the box: across, down, blur, color (2px 2px 0px #0000001f). Blur 0 keeps it sharp.", "2px 2px 0px #0000001f", Kinds: Boxes),
        new("inner_shadow", "shadow", "A shadow inside the edge, for an embossed look: across, down, blur, color.", "1px 1px 0px #00000026", Kinds: Boxes),
        // On the letters themselves (Matt, 2026-12-31), for text that sits over art.
        new("text_shadow", "shadow", "A shadow behind the letters, for text over art: across, down, blur, color (2px 2px 0px #000000b3). Blur 0 keeps it sharp.", "2px 2px 0px #000000b3"),
        new("text_outline", "outline", "An outline round the letters, for text over art: its width, then its color (1px #000000). It's drawn behind the letters, so they keep their shape.", "1px #000000"),
    ];

    public static readonly PropertySpec[] Role =
    [
        new("font", "font", "The font family for this role.", "Source Serif 4", Required: true),
        new("weight", "select", "Default weight.", "400", ["300", "400", "500", "600", "700", "800", "900"]),
        new("screen", "length", "Size on screen.", "1rem", Roles: ["headline", "header", "body", "table"]),
        new("print", "length", "Size in print.", "10pt", Roles: ["headline", "header", "body", "table"]),
        new("target_width", "number", "Share of the text width the title is fitted to (0.67 = two thirds).", "0.67", Roles: ["title"]),
    ];

    public static readonly string[] Fallbacks = ["serif", "sans-serif", "monospace", "cursive", "fantasy", "system-ui"];
    public static readonly string[] FontExtensions = [".ttf", ".otf", ".woff", ".woff2"];

    public static readonly PropertySpec[] Font =
    [
        new("regular", "file", "The upright font file (under fonts/).", "", Required: true),
        new("italic", "file", "The italic file, if the family has one.", ""),
        new("bold", "file", "A separate bold file (static families only).", ""),
        new("bold_italic", "file", "A separate bold italic file (static families only).", ""),
        new("weights", "text", "Weights the files cover: a range like 400 900 for variable fonts, or 400 for a static one.", "400"),
        new("fallback", "select", "Generic family used until the font loads, or if it can't.", "serif", Fallbacks, Required: true),
    ];

    public static PropertySpec[] For(string section) => section switch
    {
        "presets" => Preset,
        "roles" => Role,
        "fonts" => Font,
        _ => throw new ArgumentException($"No section {section}."),
    };

    /// <summary>Starting properties for a new preset of a kind.</summary>
    public static Dictionary<string, string> DefaultsFor(string kind) => kind switch
    {
        PresetKinds.Container => new()
        {
            ["kind"] = kind, ["placement"] = "inline", ["role"] = "body",
            ["background"] = "#f4edda", ["color"] = "#2b2418",
            ["border_width"] = "1px", ["border_color"] = "#bfa877", ["border_radius"] = "6px", ["padding"] = "0.8rem 1rem",
        },
        PresetKinds.Paragraph => new()
        {
            ["kind"] = kind, ["role"] = "body", ["text_align"] = "left", ["color"] = "#2b2418",
            ["background"] = "transparent", ["border_width"] = "0px", ["border_color"] = "#bfa877",
            ["border_radius"] = "0px", ["padding"] = "0px",
        },
        PresetKinds.Table => new()
        {
            ["kind"] = kind, ["role"] = "table", ["color"] = "#2b2418", ["background"] = "transparent",
            ["border_width"] = "1px", ["border_color"] = "#bfa877", ["border_radius"] = "6px", ["padding"] = "0px",
        },
        _ => throw new ArgumentException($"New presets can be {string.Join(", ", PresetKinds.Creatable)}."),
    };
}
