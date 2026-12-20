namespace Domain.Source.Rendering;

/// <summary>Writes the screen build: index.html plus the fonts and their licenses.</summary>
public static class SiteBuilder
{
    public static string Build(SourceRepo repo, string outDir)
    {
        Directory.CreateDirectory(outDir);
        var page = HtmlRenderer.RenderPage(repo);
        var pagePath = Path.Combine(outDir, "index.html");
        File.WriteAllText(pagePath, page);

        var fontsIn = Path.Combine(repo.Root, "fonts");
        var fontsOut = Path.Combine(outDir, "fonts");
        foreach (var rel in PageAssets.FontFiles
                     .Concat(["FONTS.md", "Cinzel/OFL.txt", "SourceSerif4/OFL.txt", "SourceSans3/OFL.txt"]))
        {
            var from = Path.Combine(fontsIn, rel);
            if (!File.Exists(from)) continue;
            var to = Path.Combine(fontsOut, rel);
            Directory.CreateDirectory(Path.GetDirectoryName(to)!);
            if (!File.Exists(to) || File.GetLastWriteTimeUtc(to) < File.GetLastWriteTimeUtc(from))
                File.Copy(from, to, overwrite: true);
        }
        return pagePath;
    }
}
