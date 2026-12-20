using System.Text;
using Domain.Source.Styling;

namespace Domain.Source.Rendering;

/// <summary>
/// Turns theme.yaml into CSS for screen: one rule per role and one per preset (.preset-name).
/// Every value comes from the theme, so a preset edit reaches every element that uses it.
/// </summary>
public static class ThemeCss
{
    public static string FontStack(string font) =>
        font.Contains("Sans", StringComparison.OrdinalIgnoreCase) ? $"'{font}', system-ui, sans-serif" : $"'{font}', Georgia, serif";

    public static string Generate(Theme theme)
    {
        var css = new StringBuilder();
        css.AppendLine(":root {");
        foreach (var role in theme.Roles.Values)
        {
            css.AppendLine($"  --role-{role.Name}-font: {FontStack(role.Font)};");
            css.AppendLine($"  --role-{role.Name}-weight: {Safe(role.Get("weight") ?? "400")};");
            if (role.Get("screen") is { } size) css.AppendLine($"  --role-{role.Name}-size: {Safe(size)};");
        }
        if (theme.Roles.TryGetValue("title", out var title) && title.Get("target_width") is { } tw)
            css.AppendLine($"  --title-target: {Safe(tw)};");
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
        void Map(string key, string property)
        {
            if (p.Get(key) is { Length: > 0 } v) decl.Add($"{property}: {Safe(v)}");
        }
        Map("size", "font-size");
        Map("font_weight", "font-weight");
        Map("font_style", "font-style");
        Map("letter_spacing", "letter-spacing");
        Map("text_align", "text-align");
        Map("color", "color");
        Map("background", "background");
        Map("padding", "padding");
        Map("border_radius", "border-radius");
        if (p.Get("border_width") is { } bw)
            decl.Add($"border: {Safe(bw)} solid {Safe(p.Get("border_color") ?? "currentColor")}");

        switch (p.Kind)
        {
            case PresetKinds.Table:
                decl.Add("display: grid");
                decl.Add("grid-template-columns: repeat(var(--cols, 1), minmax(0, 1fr))");
                decl.Add("overflow: hidden");
                decl.Add("margin: 1.2rem 0");
                break;
            case PresetKinds.Container when p.Placement == "margin":
                var width = Safe(p.Get("width") ?? "15rem");
                css.AppendLine($"@media (min-width: 1100px) {{ {sel} {{ float: right; clear: right; width: {width}; margin: 0.3rem calc(-1 * ({width} + 2.5rem)) 1rem 1rem; box-sizing: border-box; }} }}");
                css.AppendLine($"@media (max-width: 1099.98px) {{ {sel} {{ margin: 1.2rem 0; }} }}");
                break;
            case PresetKinds.Container when p.Placement == "chapter-end":
                decl.Add("margin: 2.5rem 0 0.5rem");
                break;
            case PresetKinds.Container:
                decl.Add("margin: 1.2rem 0");
                break;
            case PresetKinds.Paragraph:
                decl.Add("margin: 1rem 0");
                decl.Add("text-indent: 0");
                break;
        }

        css.Insert(0, $"{sel} {{ {string.Join("; ", decl)}; }}\n");
        return css.ToString();
    }

    /// <summary>Drops a value that could break out of its declaration (the checker reports it).</summary>
    static string Safe(string value) => Theme.IsSafeValue(value) ? value : "initial";
}
