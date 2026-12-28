using System.Text.Json;

namespace Domain.Source.Server;

/// <summary>
/// The editor's own settings, kept between runs (Matt, 2026-12-27: "it would be nice if it could
/// remember that and other ui settings"): the panels' sizes, the preview's context and view, the
/// tree's folds, the dark window and the rest the pages keep in the browser's storage. The storage
/// belongs to the editor's address, which changes when its usual port is taken, so each page also
/// copies what it saves into a file in the user's settings folder, and a page that opens with its
/// storage empty takes the saved values back. The window's place, size and maximized state are
/// kept beside them (<see cref="WindowMemory"/>).
/// </summary>
public static class UiSettings
{
    static readonly object gate = new();

    /// <summary>The settings folder the editor keeps its files in (recent projects, last project, these).</summary>
    public static string Folder { get; set; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DomainSource");

    static string FilePath => Path.Combine(Folder, "ui-settings.json");

    /// <summary>Only the pages' own settings are kept: the keys they write.</summary>
    public static bool IsSetting(string key) =>
        key.Length is > 0 and <= 200 && (key.StartsWith("domain-source") || key.StartsWith("records") || key.StartsWith("ui."));

    public static Dictionary<string, string> Load()
    {
        lock (gate)
        {
            try
            {
                return File.Exists(FilePath)
                    ? JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(FilePath)) ?? new()
                    : new();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { return new(); }
        }
    }

    /// <summary>Keeps one setting (a null value takes it away). Returns whether it was kept.</summary>
    public static bool Set(string key, string? value)
    {
        if (!IsSetting(key) || value is { Length: > 100_000 }) return false;
        lock (gate)
        {
            var all = Load();
            if (value is null) all.Remove(key);
            else all[key] = value;
            try
            {
                Directory.CreateDirectory(Folder);
                File.WriteAllText(FilePath, JsonSerializer.Serialize(all, new JsonSerializerOptions { WriteIndented = true }));
                return true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return false; }
        }
    }

    /// <summary>
    /// A page with its saved settings put back into the browser's storage before anything reads it,
    /// and every later save copied to the file. It goes first in the page's head.
    /// </summary>
    public static string Into(string html)
    {
        var saved = JsonSerializer.Serialize(Load()).Replace("<", "\\u003c");
        var script = $$"""
            <script>
            (function () {
              var saved = {{saved}};
              try { Object.keys(saved).forEach(function (k) { if (localStorage.getItem(k) === null) localStorage.setItem(k, saved[k]); }); } catch (e) { }
              var set = Storage.prototype.setItem, timers = {};
              Storage.prototype.setItem = function (k, v) {
                set.call(this, k, v);
                var self = this;
                try { if (self !== window.localStorage) return; } catch (e) { return; }
                clearTimeout(timers[k]);
                timers[k] = setTimeout(function () {
                  fetch('/api/ui-settings', { method: 'POST', headers: { 'Content-Type': 'application/json', 'X-Domain-Editor': '1' }, body: JSON.stringify({ key: k, value: String(v) }) }).catch(function () { });
                }, 400);
              };
            })();
            </script>
            """;
        var head = html.IndexOf("<head>", StringComparison.Ordinal);
        return head < 0 ? script + html : html.Insert(head + "<head>".Length, "\n" + script);
    }
}

/// <summary>
/// The editor window's place on the screen (Matt, 2026-12-27: "i usually run this thing maximized"):
/// its position and size as last left, and whether it was maximized. The window puts itself back
/// that way when it opens, as long as the place is still on one of the screens.
/// </summary>
public sealed record WindowMemory(int Left, int Top, int Width, int Height, bool Maximized)
{
    static string FilePath => Path.Combine(UiSettings.Folder, "window.json");

    public static WindowMemory? Load()
    {
        try
        {
            if (!File.Exists(FilePath)) return null;
            var w = JsonSerializer.Deserialize<WindowMemory>(File.ReadAllText(FilePath));
            if (w is null) return null;
            // A place that can't be right (a minimized window's) gives way to the usual size; whether it was maximized still counts.
            return w is { Width: >= 400 and <= 20000, Height: >= 300 and <= 20000, Left: > -30000, Top: > -30000 } ? w : w with { Left = 0, Top = 0, Width = 1440, Height = 900 };
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { return null; }
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(UiSettings.Folder);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { /* only a convenience for next time */ }
    }

    /// <summary>Whether enough of the window (its top strip, where it's dragged from) shows on one of the screens' work areas.</summary>
    public bool OnScreen(IEnumerable<System.Drawing.Rectangle> workAreas)
    {
        var strip = new System.Drawing.Rectangle(Left, Top, Width, 40);
        return workAreas.Any(a =>
        {
            var hit = System.Drawing.Rectangle.Intersect(a, strip);
            return hit.Width >= Math.Min(200, Width) && hit.Height >= 20;
        });
    }
}
