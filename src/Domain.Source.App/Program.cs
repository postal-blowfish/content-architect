using System.Net;
using System.Text.Json;
using Domain.Source;
using Domain.Source.Server;
using Photino.NET;

namespace Domain.Source.App;

/// <summary>
/// The Domain Source editor window (Milestone 3, slice 3). It starts the editor's server on a free
/// port of this computer only, and shows the editor in its own window; closing the window stops
/// both. The files stay the only storage.
/// </summary>
static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        var root = FindRoot(args);
        var window = new PhotinoWindow()
            .SetTitle("Domain Source")
            .SetUseOsDefaultSize(false)
            .SetSize(1440, 900)
            .SetResizable(true)
            .Center();

        if (root is null)
        {
            window.LoadRawString(NoRootPage());
            window.WaitForClose();
            return;
        }

        RememberRoot(root);
        Recent.Add(root);
        // The same port each time (when it's free), so the page's stored settings carry over.
        var server = new FormatServer(root, FormatServer.PreferredPort());
        server.RootChanged += newRoot =>
        {
            RememberRoot(newRoot);
            try { window.Invoke(() => window.SetTitle(Title(newRoot))); } catch (Exception) { /* the title is only a label */ }
        };
        // File > New and Open ask the window for a folder picker; the page sends {"type":"pick-folder","id":n}.
        window.RegisterWebMessageReceivedHandler((_, message) =>
        {
            try
            {
                using var doc = JsonDocument.Parse(message);
                if (doc.RootElement.GetProperty("type").GetString() != "pick-folder") return;
                var id = doc.RootElement.GetProperty("id").GetInt32();
                var title = doc.RootElement.TryGetProperty("title", out var t) ? t.GetString() ?? "Pick a folder" : "Pick a folder";
                var picked = window.ShowOpenFolder(title, server.Root, false);
                var path = picked is { Length: > 0 } ? picked[0] : null;
                window.SendWebMessage(JsonSerializer.Serialize(new { type = "folder", id, path }));
            }
            catch (Exception) { /* a message the window doesn't understand is ignored */ }
        });
        var url = server.Start();
        window.SetTitle(Title(root)).Load(new Uri(url));
        window.WaitForClose();
        server.Stop();
    }

    static string Title(string root) => $"Domain Source: {Path.GetFileName(root.TrimEnd(Path.DirectorySeparatorChar))}";

    /// <summary>
    /// Where the Domain Source files are: --root DIR, else the folder the window was started in (or
    /// one above it), else the folder the program sits in, else the folder used last time.
    /// </summary>
    static string? FindRoot(string[] args)
    {
        var at = Array.IndexOf(args, "--root");
        if (at >= 0 && at + 1 < args.Length && Paths.FindRoot(args[at + 1]) is { } given) return given;
        return Paths.FindRoot(Directory.GetCurrentDirectory())
            ?? Paths.FindRoot(AppContext.BaseDirectory)
            ?? (File.Exists(LastRootFile) && File.ReadAllText(LastRootFile).Trim() is { Length: > 0 } last ? Paths.FindRoot(last) : null);
    }

    static string LastRootFile =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DomainSource", "last-root.txt");

    static void RememberRoot(string root)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(LastRootFile)!);
            File.WriteAllText(LastRootFile, root);
        }
        catch (IOException) { /* only a convenience for next time */ }
        catch (UnauthorizedAccessException) { }
    }

    static string NoRootPage() => $"""
        <!DOCTYPE html><html><head><meta charset="utf-8"><title>Domain Source</title></head>
        <body style="font: 15px/1.5 system-ui, sans-serif; max-width: 36rem; margin: 4rem auto; color: #221c12">
        <h1 style="font-size: 1.3rem">Domain Source couldn't find your files</h1>
        <p>It looks for the folder that holds <code>theme.yaml</code> and <code>text/publication.yaml</code>
        (a book, like domain-core-codex, with its ruleset folder beside it). Start it with <code>--root</code>
        and that folder, for example in the shortcut's Target, or run tools\install-editor-shortcut.ps1 again:</p>
        <pre style="background: #f4edda; padding: 0.6rem 0.8rem">DomainSource.exe --root "F:\path\to\domain-core-codex"</pre>
        <p>It remembers the folder after that. It looked in {WebUtility.HtmlEncode(Directory.GetCurrentDirectory())}.</p>
        </body></html>
        """;
}
