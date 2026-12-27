using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace Domain.Source.Data;

/// <summary>One SVG symbol from symbols/, ready to draw: its viewBox and its drawing.</summary>
public sealed class SvgSymbol
{
    /// <summary>The file's path under symbols/, like "body.svg" or "outcomes/messy.svg".</summary>
    public required string Name { get; init; }
    /// <summary>The path without .svg, folders joined by dashes, used for page IDs: "body", "outcomes-messy".</summary>
    public required string Slug { get; init; }
    public required string ViewBox { get; init; }
    /// <summary>Width over height, from the viewBox, so a symbol keeps its shape at any size.</summary>
    public required double Aspect { get; init; }
    /// <summary>
    /// The drawing elements (paths, shapes, defs), with their internal IDs prefixed so several
    /// symbols can share one page. Metadata is left in the file and not copied into pages.
    /// </summary>
    public required string Inner { get; init; }
    /// <summary>The whole file as written, for the bundle.</summary>
    public required string Source { get; init; }
}

/// <summary>
/// Reads symbol files from the symbols/ folder. A symbol draws in whatever text color it sits in
/// (fill="currentColor"), so its color comes from the record that uses it, never from the file.
/// </summary>
public static class Symbols
{
    public const string Folder = "symbols";

    /// <summary>The symbols folder: in the project's ruleset folder (its own folder when it names none).</summary>
    public static string Dir(string root) => Path.Combine(Paths.Ruleset(root), Folder);

    /// <summary>The full path of a symbol file, or null if the name reaches outside symbols/.</summary>
    public static string? PathOf(string root, string name)
    {
        var dir = Path.GetFullPath(Dir(root));
        var full = Path.GetFullPath(Path.Combine(dir, name));
        return full.StartsWith(dir + Path.DirectorySeparatorChar, StringComparison.Ordinal) ? full : null;
    }

    /// <summary>
    /// The page ID stem for a symbol file: its path under symbols/ without .svg, with folders
    /// joined by dashes, so attributes/physique.svg and a top-level physique.svg can't clash.
    /// </summary>
    public static string SlugOf(string name)
    {
        var path = name.Replace('\\', '/');
        path = path.EndsWith(".svg", StringComparison.OrdinalIgnoreCase) ? path[..^4] : path;
        return path.Replace('/', '-').ToLowerInvariant();
    }

    /// <summary>Every .svg file in symbols/ and its subfolders, as paths under symbols/ ("outcomes/messy.svg"), sorted.</summary>
    public static IReadOnlyList<string> AllFiles(string root)
    {
        var dir = Dir(root);
        if (!Directory.Exists(dir)) return [];
        return Directory.EnumerateFiles(dir, "*.svg", SearchOption.AllDirectories)
                        .Select(f => Path.GetRelativePath(dir, f).Replace('\\', '/'))
                        .OrderBy(f => f, StringComparer.Ordinal)
                        .ToList();
    }

    /// <summary>Loads a symbol, or explains why it can't be drawn.</summary>
    public static SvgSymbol? TryLoad(string root, string name, out string? problem)
    {
        problem = null;
        if (!name.EndsWith(".svg", StringComparison.OrdinalIgnoreCase))
        {
            problem = $"{name} isn't an .svg file";
            return null;
        }
        var path = PathOf(root, name);
        if (path is null)
        {
            problem = $"{name} should be a file inside {Folder}/";
            return null;
        }
        if (!File.Exists(path))
        {
            problem = $"{Folder}/{name} doesn't exist";
            return null;
        }
        string source;
        XElement svg;
        try
        {
            source = File.ReadAllText(path);
            svg = XElement.Parse(source);
        }
        catch (XmlException ex)
        {
            problem = $"{Folder}/{name} isn't readable SVG ({ex.Message})";
            return null;
        }
        XNamespace ns = "http://www.w3.org/2000/svg";
        if (svg.Name != ns + "svg")
        {
            problem = $"{Folder}/{name} isn't an SVG drawing";
            return null;
        }
        // Symbols are drawn inside the page, so a file can't bring scripts, embedded HTML or outside links.
        foreach (var x in svg.DescendantsAndSelf())
        {
            if (x.Name.LocalName is "script" or "foreignObject" or "iframe" or "image" ||
                x.Attributes().Any(a => a.Name.LocalName.StartsWith("on", StringComparison.OrdinalIgnoreCase) ||
                                        (a.Name.LocalName == "href" && !a.Value.StartsWith('#'))))
            {
                problem = $"{Folder}/{name} holds a script, an image or a link, which a symbol can't";
                return null;
            }
        }
        var viewBox = (string?)svg.Attribute("viewBox");
        var parts = viewBox?.Split([' ', ','], StringSplitOptions.RemoveEmptyEntries)
                           .Select(p => double.TryParse(p, System.Globalization.NumberStyles.Float,
                                                        System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : double.NaN)
                           .ToArray();
        if (parts is not { Length: 4 } || parts.Any(double.IsNaN) || parts[2] <= 0 || parts[3] <= 0)
        {
            problem = $"{Folder}/{name} needs a viewBox (four numbers) so it can be sized";
            return null;
        }

        var slug = SlugOf(name);
        var prefix = $"symbol-{slug}-";
        var inner = new StringBuilder();
        foreach (var el in svg.Elements().Where(e => e.Name.LocalName != "metadata"))
        {
            var copy = new XElement(el);
            foreach (var x in copy.DescendantsAndSelf())
            {
                foreach (var a in x.Attributes().ToList())
                {
                    if (a.Name.LocalName == "id") a.Value = prefix + a.Value;
                    else if (a.Value.Contains("url(#")) a.Value = a.Value.Replace("url(#", "url(#" + prefix);
                    else if (a.Name.LocalName == "href" && a.Value.StartsWith('#')) a.Value = "#" + prefix + a.Value[1..];
                }
                // Drop the svg namespace from each element so it reads as plain inline SVG in HTML.
                x.Name = x.Name.LocalName;
                foreach (var a in x.Attributes().Where(a => a.IsNamespaceDeclaration).ToList()) a.Remove();
            }
            inner.Append(copy.ToString(SaveOptions.DisableFormatting));
        }
        // Paint set on the file's own <svg> (fill="none" stroke="currentColor" on the outcome symbols)
        // applies to everything in it, so it moves onto a group round the drawing; without it the
        // outcomes' rings would draw as filled discs.
        var paint = svg.Attributes()
            .Where(a => !a.IsNamespaceDeclaration && a.Name.Namespace == XNamespace.None &&
                        a.Name.LocalName is not ("viewBox" or "width" or "height" or "x" or "y" or "id" or "version" or "preserveAspectRatio" or "style" or "class"))
            .Select(a => $" {a.Name.LocalName}=\"{System.Security.SecurityElement.Escape(a.Value)}\"")
            .ToList();
        var drawing = paint.Count == 0 ? inner.ToString() : $"<g{string.Concat(paint)}>{inner}</g>";

        return new SvgSymbol
        {
            Name = name,
            Slug = slug,
            ViewBox = string.Join(' ', parts.Select(p => p.ToString(System.Globalization.CultureInfo.InvariantCulture))),
            Aspect = parts[2] / parts[3],
            Inner = drawing,
            Source = source,
        };
    }
}
