using System.Text;
using Domain.Source.Styling;

namespace Domain.Source.Rendering;

/// <summary>
/// Turns theme.yaml into CSS for screen: @font-face rules from the fonts section, one rule per role,
/// and one per preset (.preset-name). Every value comes from the theme, so an edit there reaches
/// every element that uses it, and no font is named in code.
/// </summary>
public static class ThemeCss
{
    public static string FontStack(Theme theme, string family)
    {
        var fallback = theme.Fonts.TryGetValue(family, out var f) ? f.Fallback
            : family.Contains("Sans", StringComparison.OrdinalIgnoreCase) ? "sans-serif" : "serif";
        return $"'{Safe(family)}', {Safe(fallback)}";
    }

    /// <param name="fontBase">Where the page finds the fonts/ folder ("fonts/" in a build, "/fonts/" in the editor).</param>
    public static string Generate(Theme theme, string fontBase = "fonts/")
    {
        var css = new StringBuilder();
        css.Append(FontFaces(theme, fontBase));

        css.AppendLine(":root {");
        foreach (var role in theme.Roles.Values)
        {
            css.AppendLine($"  --role-{role.Name}-font: {FontStack(theme, role.Font)};");
            css.AppendLine($"  --role-{role.Name}-weight: {Safe(role.Get("weight") ?? "400")};");
            if (role.Get("screen") is { } size) css.AppendLine($"  --role-{role.Name}-size: {Safe(size)};");
        }
        // A front or back matter page keeps the printed page's shape: the hardcover context's.
        if (Display.Context(theme, "hardcover") is { Width: > 0, Height: { } ph } hc)
            css.AppendLine($"  --page-aspect: {hc.Width} / {ph};");
        if (theme.Roles.TryGetValue("title", out var title) && title.Get("target_width") is { } tw)
            css.AppendLine($"  --title-target: {Safe(tw)};");
        css.Append(Palette.RootDeclarations(theme));
        css.AppendLine("}");

        foreach (var role in theme.Roles.Values)
        {
            var sel = role.Name switch
            {
                "title" => ".title",
                "body" => ".page",
                _ => "." + role.Name,
            };
            css.Append($"{sel} {{ font-family: var(--role-{role.Name}-font); font-weight: var(--role-{role.Name}-weight);");
            if (role.Get("screen") is not null) css.Append($" font-size: var(--role-{role.Name}-size);");
            css.AppendLine(" }");
        }

        foreach (var p in theme.Presets.Values)
            css.Append(PresetRule(theme, p));
        return css.ToString();
    }

    /// <summary>@font-face rules for every family in the theme's fonts section.</summary>
    public static string FontFaces(Theme theme, string fontBase)
    {
        var css = new StringBuilder();
        foreach (var family in theme.Fonts.Values)
        {
            var weights = family.Get("weights") ?? "400";
            void Face(string? file, string style, string weight)
            {
                if (string.IsNullOrWhiteSpace(file) || !Theme.IsSafeValue(file)) return;
                var url = fontBase + string.Join('/', file.Split('/').Select(Uri.EscapeDataString));
                var format = Path.GetExtension(file).ToLowerInvariant() switch
                {
                    ".otf" => "opentype",
                    ".woff" => "woff",
                    ".woff2" => "woff2",
                    _ => "truetype",
                };
                css.AppendLine($"@font-face {{ font-family: '{Safe(family.Name)}'; src: url('{url}') format('{format}'); " +
                               $"font-weight: {Safe(weight)}; font-style: {style}; font-display: swap; }}");
            }
            Face(family.Get("regular"), "normal", weights);
            Face(family.Get("italic"), "italic", weights);
            Face(family.Get("bold"), "normal", "700");
            Face(family.Get("bold_italic"), "italic", "700");
        }
        return css.ToString();
    }

    static string PresetRule(Theme theme, Preset p)
    {
        var css = new StringBuilder();
        var sel = ".preset-" + p.Name;
        var decl = new List<string>();

        if (p.Get("role") is { } role && theme.Roles.TryGetValue(role, out var r))
        {
            decl.Add($"font-family: var(--role-{r.Name}-font)");
            if (p.Kind != PresetKinds.Inline && r.Get("screen") is not null) decl.Add($"font-size: var(--role-{r.Name}-size)");
            decl.Add($"font-weight: var(--role-{r.Name}-weight)");
        }
        if (p.Get("font") is { Length: > 0 } font) decl.Add($"font-family: {FontStack(theme, font)}");

        void Map(string key, string property)
        {
            if (p.Get(key) is { Length: > 0 } v) decl.Add($"{property}: {Safe(Palette.Css(theme, v))}");
        }
        Map("size", "font-size");
        Map("font_weight", "font-weight");
        Map("font_style", "font-style");
        Map("font_variant", "font-variant");
        Map("text_transform", "text-transform");
        Map("letter_spacing", "letter-spacing");
        Map("line_height", "line-height");
        Map("text_align", "text-align");
        if (Hyphens(p.Get("text_align"), p.Get("hyphens")) is { } hy) decl.Add(hy);
        Map("color", "color");
        Map("background", "background");
        Map("padding", "padding");
        Map("border_radius", "border-radius");
        if (p.Get("border_width") is { } bw)
            decl.Add($"border: {Safe(bw)} solid {Safe(Palette.Css(theme, p.Get("border_color") ?? "currentColor"))}");
        if (Shadows(theme, p.Get("drop_shadow"), p.Get("inner_shadow")) is { } shadow) decl.Add($"box-shadow: {shadow}");
        decl.AddRange(TextEffects(theme, p.Get("text_shadow"), p.Get("text_outline")));

        // A box's margin, with the side it keeps to (Matt, 2026-12-27): its margin property, or the
        // kind's usual one, with the other side's margin set to auto.
        string Margin(string usual, string? side = null) => Safe(Formats.BoxMargin(p.Get("margin"), p.Get("box_side") is { Length: > 0 } s ? s : side, usual));
        switch (p.Kind)
        {
            case PresetKinds.Table:
                decl.Add("display: grid");
                decl.Add("grid-template-columns: repeat(var(--cols, 1), minmax(0, 1fr))");
                decl.Add("overflow: hidden");
                decl.Add($"margin: {Margin("1.2rem 0")}");
                if (p.Get("width") is { Length: > 0 } tableWidth) { decl.Add($"width: {Safe(tableWidth)}"); decl.Add("max-width: 100%"); }
                break;
            case PresetKinds.Container when p.Placement == "margin":
                var width = Safe(p.Get("width") ?? "15rem");
                css.AppendLine($"@media (min-width: 1100px) {{ {sel} {{ float: right; clear: right; width: {width}; margin: 0.3rem calc(-1 * ({width} + 2.5rem)) 1rem 1rem; box-sizing: border-box; }} }}");
                css.AppendLine($"@media (max-width: 1099.98px) {{ {sel} {{ margin: 1.2rem 0; }} }}");
                // On a printed page a margin box flows in its column (Matt, 2026-12-27), as narrow
                // screens draw it, at its width in print, against the side it keeps to. A sidebar's
                // own settings come in as --print-width and --box-margin.
                css.AppendLine($"html.print-layout {sel} {{ float: none; clear: none; width: var(--print-width, {Safe(p.Get("print_width") is { Length: > 0 } pw ? pw : "auto")}); max-width: 100%; " +
                               $"margin: var(--box-margin, {Margin("1.2rem 0")}); }}");
                break;
            case PresetKinds.Container when p.Placement == "chapter-end":
                decl.Add($"margin: {Margin("2.5rem 0 0.5rem")}");
                break;
            case PresetKinds.Container when p.Get("width") is { Length: > 0 } boxWidth:
                // An inline box with a width of its own sits centered unless it keeps to a side (Matt's
                // systeminfo box: "centered on the page and sized to fit", fit-content as its width).
                decl.Add($"width: {Safe(boxWidth)}");
                decl.Add("max-width: 100%");
                decl.Add($"margin: {Margin("1.2rem 0", "center")}");
                break;
            case PresetKinds.Container:
                decl.Add($"margin: {Margin("1.2rem 0")}");
                break;
            case PresetKinds.Paragraph:
                decl.Add($"margin: {Margin("1rem 0")}");
                decl.Add("text-indent: 0");
                break;
        }
        // In print a box keeps whole in its column, unless it's a table that runs across the columns.
        if (p.Kind is PresetKinds.Container or PresetKinds.Table) decl.Add("break-inside: avoid");

        css.Insert(0, $"{sel} {{ {string.Join("; ", decl)}; }}\n");
        return css.ToString();
    }

    /// <summary>
    /// The box-shadow for a drop shadow and an inner one (Matt, 2026-12-26: "an internal shadow (for
    /// like an embossed effect) and a drop shadow"); each is "across down blur color", and a palette
    /// color may stand for the color. Null when neither is set.
    /// </summary>
    public static string? Shadows(Theme theme, string? drop, string? inner)
    {
        var parts = new List<string>();
        if (drop is { Length: > 0 } d && d.Trim() != "none") parts.Add(Safe(Palette.Css(theme, d)));
        if (inner is { Length: > 0 } i && i.Trim() != "none") parts.Add("inset " + Safe(Palette.Css(theme, i)));
        return parts.Count == 0 ? null : string.Join(", ", parts);
    }

    /// <summary>
    /// A shadow and an outline on the letters themselves (Matt, 2026-12-31: "outlines or shadows on
    /// the text itself", for text over art). The shadow is "across down blur color"; the outline is
    /// "width color", drawn behind the letters (so they keep their shape), at twice its width so the
    /// width given is what shows round them. A palette color may stand for either color; none takes
    /// one away from text that would inherit it. Both pass down to the text inside, as color does.
    /// </summary>
    public static List<string> TextEffects(Theme theme, string? shadow, string? outline)
    {
        var decl = new List<string>();
        if (shadow is { Length: > 0 } s && Formats.IsTextShadow(s.Trim()))
            decl.Add($"text-shadow: {(s.Trim() == "none" ? "none" : Safe(Palette.Css(theme, s.Trim())))}");
        if (outline is { Length: > 0 } o && Formats.IsTextOutline(o.Trim()))
        {
            if (o.Trim() == "none") decl.Add("-webkit-text-stroke: 0 transparent");
            else
            {
                var parts = o.Trim().Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
                decl.Add($"-webkit-text-stroke: calc({parts[0]} * 2) {Safe(Palette.Css(theme, parts[1].Trim()))}");
                decl.Add("paint-order: stroke fill");
            }
        }
        return decl;
    }

    /// <summary>
    /// Hyphenation: justified text turns it on by itself, so a narrow column doesn't open wide gaps
    /// between words (Matt, 2026-12-26); a hyphens setting of its own (auto, manual, none) wins.
    /// The page is marked as English, which is what the browser's hyphenation goes by.
    /// </summary>
    public static string? Hyphens(string? align, string? hyphens)
    {
        var value = hyphens is { Length: > 0 } h ? h.Trim() : align?.Trim() == "justify" ? "auto" : null;
        if (value is not ("auto" or "manual" or "none")) return null;
        return $"-webkit-hyphens: {value}; hyphens: {value}";
    }

    /// <summary>Drops a value that could break out of its declaration (the checker reports it).</summary>
    static string Safe(string value) => Theme.IsSafeValue(value) ? value : "initial";
}
