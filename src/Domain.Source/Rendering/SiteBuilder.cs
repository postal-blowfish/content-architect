namespace Domain.Source.Rendering;

/// <summary>Writes the screen build: index.html plus the font files the theme names and their licenses.</summary>
public static class SiteBuilder
{
    /// <param name="mono">Draw the page in black and white (HtmlOptions.Mono).</param>
    public static string Build(SourceRepo repo, string outDir, bool mono = false)
    {
        Directory.CreateDirectory(outDir);
        var page = HtmlRenderer.RenderPage(repo, new HtmlOptions { Mono = mono });
        var pagePath = Path.Combine(outDir, "index.html");
        File.WriteAllText(pagePath, page);
        // The symbol check page: every symbol beside its word, with guides, to see that they line up.
        File.WriteAllText(Path.Combine(outDir, "symbol-check.html"), HtmlRenderer.RenderSymbolTest(repo, new HtmlOptions { Mono = mono }));

        var fontsIn = Path.Combine(repo.Root, "fonts");
        var fontsOut = Path.Combine(outDir, "fonts");
        var files = new HashSet<string>();
        foreach (var family in repo.Theme.Fonts.Values)
            foreach (var key in new[] { "regular", "italic", "bold", "bold_italic" })
                if (family.Get(key) is { Length: > 0 } file)
                {
                    files.Add(file);
                    // The license and notices that sit beside each font file travel with it.
                    var folder = Path.GetDirectoryName(file) ?? "";
                    var dir = Path.Combine(fontsIn, folder);
                    if (Directory.Exists(dir))
                        foreach (var extra in Directory.GetFiles(dir).Where(IsNotice))
                            files.Add(Path.Combine(folder, Path.GetFileName(extra)).Replace('\\', '/'));
                }
        if (File.Exists(Path.Combine(fontsIn, "FONTS.md"))) files.Add("FONTS.md");

        foreach (var rel in files)
        {
            var from = Path.GetFullPath(Path.Combine(fontsIn, rel));
            if (!from.StartsWith(Path.GetFullPath(fontsIn)) || !File.Exists(from)) continue;
            var to = Path.Combine(fontsOut, rel);
            Directory.CreateDirectory(Path.GetDirectoryName(to)!);
            if (!File.Exists(to) || File.GetLastWriteTimeUtc(to) < File.GetLastWriteTimeUtc(from))
                File.Copy(from, to, overwrite: true);
        }
        return pagePath;
    }

    static bool IsNotice(string path)
    {
        var name = Path.GetFileName(path).ToUpperInvariant();
        return name.EndsWith(".TXT") || name.EndsWith(".MD") || name.StartsWith("LICENSE") || name.StartsWith("OFL");
    }
}
