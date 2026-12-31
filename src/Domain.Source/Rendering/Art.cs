using System.Globalization;
using System.Text;
using Domain.Source.Styling;

namespace Domain.Source.Rendering;

/// <summary>
/// Art boxes (Matt, 2026-12-31): "define a bounding box, up to the entire page (even beyond
/// margins); bring in an image; scale the image and drag it within the window, but the image always
/// gets cropped at the boundary of the box; optional overlay text". Any box can be one: a section (in
/// a chapter, or a box on a laid-out page), a sidebar, or a laid-out page as a whole (the inside
/// cover, the front cover). Its picture is the box's <c>art</c> format property, a file in the book;
/// <c>art_zoom</c>, <c>art_x</c> and <c>art_y</c> say how the picture sits in the box, and
/// <c>bleed</c> which edges run past the page's margins in print. The box's own text is drawn over
/// the picture, kept to its top, middle or bottom by <c>vertical_align</c> and aligned by the usual
/// Align setting. A box's <c>height</c> is a share of the printed page's text area (in print) and
/// of a page of that shape (on screen).
/// </summary>
public static class Art
{
    /// <summary>What each art setting is when the box doesn't say.</summary>
    public static string? Default(string key) => key switch
    {
        "art_zoom" => "100%",
        "art_x" or "art_y" => "50%",
        "bleed" => "none",
        _ => null,
    };

    /// <summary>The box's picture (a path in the book), or null when it isn't an art box.</summary>
    public static string? Of(IReadOnlyDictionary<string, string> format) =>
        format.TryGetValue("art", out var v) && Formats.IsArtPath(v) ? v.Trim().Replace('\\', '/') : null;

    /// <summary>What an art box adds to its element: classes, style and attributes, and the picture layer that goes first inside it.</summary>
    public sealed record Box(string Class, string Style, string Attrs, string Layer);

    /// <param name="src">The picture's address in the page, or null when the file isn't there yet.</param>
    /// <param name="flowing">A box in the text (a section of a chapter, a sidebar), not a box on a laid-out page, whose page sets its size.</param>
    public static Box? Describe(IReadOnlyDictionary<string, string> format, string? src, bool flowing, (double W, double H) body)
    {
        if (Of(format) is not { } file) return null;
        string Pct(string key, double min, double max) =>
            (Formats.Percent(format.GetValueOrDefault(key), min, max) ?? Formats.Percent(Default(key), min, max)!.Value).ToString("0.###", CultureInfo.InvariantCulture);
        var style = new List<string>
        {
            $"--art-x: {Pct("art_x", 0, 100)}%",
            $"--art-y: {Pct("art_y", 0, 100)}%",
            $"--art-zoom: {(double.Parse(Pct("art_zoom", 10, 1000), CultureInfo.InvariantCulture) / 100).ToString("0.####", CultureInfo.InvariantCulture)}",
        };
        var attrs = new StringBuilder();
        if (flowing)
        {
            var share = Share(format.GetValueOrDefault("height")?.Trim());
            if (share is { } f)
            {
                // In print the page's script knows the page (--page-body-h); on screen the box keeps the shape it has on the page.
                style.Add($"--art-h: {f.ToString("0.####", CultureInfo.InvariantCulture)}");
                style.Add($"aspect-ratio: {body.W.ToString("0.#", CultureInfo.InvariantCulture)} / {(body.H * f).ToString("0.#", CultureInfo.InvariantCulture)}");
                attrs.Append(" data-art-h");
            }
            style.Add("justify-content: " + (format.GetValueOrDefault("vertical_align")?.Trim() switch
            {
                "middle" => "center",
                "bottom" => "flex-end",
                _ => "flex-start",
            }));
        }
        if (format.GetValueOrDefault("bleed")?.Trim() is { } bleed && bleed != "none" && Formats.Bleeds.Contains(bleed))
            attrs.Append($" data-bleed=\"{bleed}\"");
        var name = Html(file);
        var layer = src is null
            ? $"<div class=\"art-layer missing\" title=\"No picture yet: add {name}\"><div class=\"art-missing\"><b>Art goes here</b><small>{name}</small></div></div>\n"
            : $"<div class=\"art-layer\" aria-hidden=\"true\"><img src=\"{Html(src)}\" alt=\"\" draggable=\"false\"></div>\n";
        return new Box(" artbox" + (flowing ? " artbox-flow" : ""), string.Join("; ", style), attrs.ToString(), layer);
    }

    /// <summary>A box's height as a share of the page: fill is the whole page, auto (or nothing) is as tall as its text.</summary>
    static double? Share(string? height) => height switch
    {
        "fill" => 1,
        { } h when h.EndsWith('%') && Formats.IsBoxHeight(h) => double.Parse(h[..^1], CultureInfo.InvariantCulture) / 100,
        _ => null,
    };

    static string Html(string s) => System.Net.WebUtility.HtmlEncode(s);

    public const string Css = """
        /* Art boxes (Matt, 2026-12-31): the picture fills the box and is cut off at its edge; the box's text sits over it. */
        .artbox { position: relative; display: flex; flex-direction: column; }
        .artbox > :not(.art-layer) { position: relative; z-index: 1; }
        .artbox-flow { margin: 1rem 0; padding: 1.2rem; box-sizing: border-box; }
        .artbox-flow > :first-child + * { margin-top: 0; }
        .artbox-flow > :last-child { margin-bottom: 0; }
        .art-layer { position: absolute; inset: 0; overflow: hidden; z-index: 0; border-radius: inherit; }
        .art-layer img { position: absolute; inset: 0; width: 100%; height: 100%; max-width: none; object-fit: cover;
                         object-position: var(--art-x, 50%) var(--art-y, 50%);
                         transform: scale(var(--art-zoom, 1)); transform-origin: var(--art-x, 50%) var(--art-y, 50%); user-select: none; }
        .art-layer.missing { background: repeating-linear-gradient(135deg, #efe6cf 0 14px, #e8dec3 14px 28px); outline: 2px dashed #b9a571; outline-offset: -2px;
                             display: flex; align-items: center; justify-content: center; }
        .art-missing { display: flex; flex-direction: column; align-items: center; gap: 0.2rem; padding: 0.4rem 0.8rem; text-align: center;
                       font-family: var(--role-table-font); color: #7a6a48; background: rgba(252, 249, 241, .8); border-radius: 4px; }
        .art-missing b { font-size: 0.95rem; letter-spacing: 0.08em; text-transform: uppercase; }
        .art-missing small { font-size: 0.75rem; overflow-wrap: anywhere; }
        .matter-page.artbox > .region { z-index: 1; }
        /* On a printed page a box's height is a share of the page's text area. */
        html.print-layout .artbox-flow[data-art-h] { aspect-ratio: auto !important; height: calc(var(--page-body-h, 9in) * var(--art-h)); }
        html.print-layout .band.bleeds { overflow: visible; }
        """;
}
