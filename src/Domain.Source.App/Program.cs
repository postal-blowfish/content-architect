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
            .SetResizable(true);
        RememberPlace(window);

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
        // Rebuild and restart (Matt, 2026-12-28): a running editor can't build over its own files, so a
        // helper (the shortcut script, which builds it the same way) waits for this window to close,
        // builds the editor, and opens it again on the same project.
        server.Restart = () =>
        {
            var why = StartRebuild(server.Root);
            if (why is null)
                _ = Task.Run(async () =>
                {
                    await Task.Delay(500);   // the page hears back before the window goes
                    try { window.Invoke(() => window.Close()); } catch (Exception) { Environment.Exit(0); }
                });
            return why;
        };
        var url = server.Start();
        window.SetTitle(Title(root)).Load(new Uri(url));
        window.WaitForClose();
        server.Stop();
    }

    /// <summary>
    /// Opens the window where it was last left, at its size, maximized if it was (Matt, 2026-12-27),
    /// and keeps track of it to save when it closes. The place it keeps is its size when not
    /// maximized, so un-maximizing goes back to it. A place no longer on any screen is centered.
    /// </summary>
    static void RememberPlace(PhotinoWindow window)
    {
        var saved = WindowMemory.Load();
        var normal = saved ?? new WindowMemory(0, 0, 1440, 900, false);
        bool maximized = saved?.Maximized ?? false;
        if (saved is null) window.Center();
        else window.SetLocation(new System.Drawing.Point(saved.Left, saved.Top)).SetSize(saved.Width, saved.Height);
        // Maximized as the window is made (a setting Photino takes before it starts)...
        if (maximized) window.SetMaximized(true);
        window.RegisterWindowCreatedHandler((_, _) =>
        {
            try
            {
                if (saved is not null && !saved.OnScreen(window.Monitors.Select(m => m.WorkArea))) window.Center();
            }
            catch (Exception) { /* the window opens where the system puts it */ }
            // ...and again once it's on screen: on Windows, showing the window the first time can put it
            // back to its normal size (Matt, 2026-12-28: it didn't come back maximized). Asking again
            // when it's already maximized does nothing.
            if (maximized)
                _ = Task.Run(async () =>
                {
                    foreach (var wait in new[] { 300, 1000 })
                    {
                        await Task.Delay(wait);
                        try { window.Invoke(() => { if (!window.Maximized) window.SetMaximized(true); }); }
                        catch (Exception) { return; }
                    }
                });
        });
        // Only the normal place is kept: not while maximized, and not while minimized, when Windows
        // parks the window far off screen at a tiny size (kept, that made the whole memory unreadable,
        // maximized and all).
        bool Normal() { try { return !window.Maximized && !window.Minimized; } catch (Exception) { return false; } }
        window.RegisterLocationChangedHandler((_, at) => { if (Normal() && at.X > -30000 && at.Y > -30000) normal = normal with { Left = at.X, Top = at.Y }; });
        window.RegisterSizeChangedHandler((_, size) => { if (Normal() && size.Width >= 400 && size.Height >= 300) normal = normal with { Width = size.Width, Height = size.Height }; });
        window.RegisterMaximizedHandler((_, _) => maximized = true);
        window.RegisterRestoredHandler((_, _) => maximized = false);
        window.RegisterWindowClosingHandler((_, _) =>
        {
            try { maximized = window.Maximized; } catch (Exception) { }
            (normal with { Maximized = maximized }).Save();
            return false;   // close as usual
        });
    }

    /// <summary>
    /// Starts tools\install-editor-shortcut.ps1 in a window of its own, to wait for this editor to
    /// close, rebuild it and open it again on <paramref name="root"/>. Returns why it couldn't, or null.
    /// </summary>
    static string? StartRebuild(string root)
    {
        if (!OperatingSystem.IsWindows()) return "Rebuild and restart works on Windows; rebuild the editor by hand here.";
        var repo = Domain.Source.Projects.GitSync.EditorFolder(AppContext.BaseDirectory);
        var script = repo is null ? null : Path.Combine(repo, "tools", "install-editor-shortcut.ps1");
        if (script is null || !File.Exists(script))
            return "The editor's repository (with tools\\install-editor-shortcut.ps1) wasn't found above the running editor, so it can't rebuild itself.";
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("powershell.exe")
            {
                Arguments = $"-NoProfile -ExecutionPolicy Bypass -File \"{script}\" -Restart -WaitFor {Environment.ProcessId} -Open \"{root.TrimEnd('\\')}\"",
                UseShellExecute = true,
                WorkingDirectory = repo!,
            });
            return null;
        }
        catch (Exception e)
        {
            return "The rebuild couldn't start: " + e.Message;
        }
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
