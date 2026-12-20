using System.Diagnostics;
using System.Net;
using System.Text;
using System.Text.Json;
using Domain.Source.Checking;
using Domain.Source.Rendering;
using Domain.Source.Styling;

namespace Domain.Source.Cli;

/// <summary>
/// The format editor: a local web page that defines the theme (presets, roles, fonts) with a live
/// preview of the real chapter. Property edits are drafts until Save; creating, renaming and deleting
/// presets and fonts write theme.yaml at once (a rename also updates the text that uses the preset).
/// </summary>
sealed class FormatServer(string root, int port)
{
    ThemeDrafts drafts = new();
    readonly object gate = new();
    readonly ThemeEditor editor = new(root);
    static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, PropertyNameCaseInsensitive = true };

    public async Task RunAsync(bool openBrowser)
    {
        var url = $"http://localhost:{port}/";
        using var listener = new HttpListener();
        listener.Prefixes.Add(url);
        listener.Start();
        Console.WriteLine($"Format editor running at {url}  (Ctrl+C to stop)");
        if (openBrowser)
        {
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
            catch { /* no browser available: the URL is printed above */ }
        }

        while (listener.IsListening)
        {
            var ctx = await listener.GetContextAsync();
            _ = Task.Run(() => Handle(ctx));
        }
    }

    void Handle(HttpListenerContext ctx)
    {
        var req = ctx.Request;
        var res = ctx.Response;
        try
        {
            var path = req.Url!.AbsolutePath;
            // Writes need a custom header: a browser can't send one cross-site without a CORS
            // preflight, which this server never approves, so other web pages can't post here.
            if (req.HttpMethod == "POST" && req.Headers["X-Domain-Editor"] != "1")
            {
                Fail(res, 403, "Missing editor header.");
                return;
            }
            switch (req.HttpMethod, path)
            {
                case ("GET", "/"):
                    Send(res, EditorPage.Html, "text/html");
                    break;
                case ("GET", "/preview"):
                    Send(res, HtmlRenderer.RenderPage(Repo(), Options()), "text/html");
                    break;
                case ("GET", "/sample"):
                    Send(res, HtmlRenderer.RenderSample(Repo(), req.QueryString["preset"] ?? "", Options()), "text/html");
                    break;
                case ("GET", "/api/theme"):
                    SendJson(res, ThemeInfo());
                    break;
                case ("POST", "/api/draft"):
                {
                    var body = Read<ThemeDrafts>(req);
                    var bad = body.All().SelectMany(x => x.Props.Values).FirstOrDefault(v => v is not null && !Theme.IsSafeValue(v));
                    if (bad is not null) { Fail(res, 400, "Values may not hold ; { } < > quotes or backslashes."); break; }
                    lock (gate) drafts = body;
                    Send(res, ThemeCss.Generate(Repo().Theme.With(body), "/fonts/"), "text/css");
                    break;
                }
                case ("POST", "/api/save"):
                    Write(res, () =>
                    {
                        var body = Read<ThemeDrafts>(req);
                        editor.Save(body);
                        lock (gate) drafts = new();
                        return $"Saved {string.Join(", ", body.All().Where(x => x.Props.Count > 0).Select(x => x.Item).Distinct())}";
                    });
                    break;
                case ("POST", "/api/preset/create"):
                    Write(res, () =>
                    {
                        var b = Read<Dictionary<string, string?>>(req);
                        editor.CreatePreset(b.GetValueOrDefault("name") ?? "", b.GetValueOrDefault("kind") ?? "", b.GetValueOrDefault("copyFrom"));
                        return $"Created preset {b["name"]}";
                    });
                    break;
                case ("POST", "/api/preset/rename"):
                    Write(res, () =>
                    {
                        var b = Read<Dictionary<string, string?>>(req);
                        string from = b.GetValueOrDefault("from") ?? "", to = b.GetValueOrDefault("to") ?? "";
                        var changed = editor.RenamePreset(from, to);
                        lock (gate)
                            if (drafts.Presets.Remove(from, out var d)) drafts.Presets[to] = d;
                        return $"Renamed preset {from} to {to}" + (changed > 0 ? $" and updated {changed} place(s) in the text" : "");
                    });
                    break;
                case ("POST", "/api/preset/delete"):
                    Write(res, () =>
                    {
                        var name = Read<Dictionary<string, string?>>(req).GetValueOrDefault("name") ?? "";
                        editor.DeletePreset(name);
                        lock (gate) drafts.Presets.Remove(name);
                        return $"Deleted preset {name}";
                    });
                    break;
                case ("POST", "/api/font/create"):
                    Write(res, () =>
                    {
                        var b = Read<Dictionary<string, string?>>(req);
                        var name = b.GetValueOrDefault("name") ?? "";
                        editor.CreateFont(name, b.Where(kv => kv.Key != "name" && kv.Value is not null).ToDictionary(kv => kv.Key, kv => kv.Value!));
                        return $"Added font family {name.Trim()}";
                    });
                    break;
                case ("POST", "/api/font/delete"):
                    Write(res, () =>
                    {
                        var name = Read<Dictionary<string, string?>>(req).GetValueOrDefault("name") ?? "";
                        editor.DeleteFont(name);
                        lock (gate) drafts.Fonts.Remove(name);
                        return $"Deleted font family {name}";
                    });
                    break;
                case ("GET", _) when path.StartsWith("/fonts/"):
                    SendFont(res, path["/fonts/".Length..]);
                    break;
                default:
                    Fail(res, 404, "Not found");
                    break;
            }
        }
        catch (Exception ex)
        {
            try { Fail(res, 500, ex.Message); } catch { /* client went away */ }
        }
    }

    SourceRepo Repo() => SourceRepo.Load(root);

    HtmlOptions Options()
    {
        ThemeDrafts d;
        lock (gate) d = drafts;
        var repo = Repo();
        return new HtmlOptions { FontBase = "/fonts/", Theme = repo.Theme.With(d) };
    }

    /// <summary>Runs a change to the files, then rechecks and rebuilds, and reports the outcome.</summary>
    void Write(HttpListenerResponse res, Func<string> change)
    {
        string message;
        try
        {
            lock (editor) message = change();
        }
        catch (Exception ex) when (ex is ThemeEditException or InvalidOperationException or JsonException)
        {
            Fail(res, 400, ex.Message);
            return;
        }
        var repo = Repo();
        var check = Checker.Check(repo);
        var problems = check.Diagnostics.Where(x => x.Severity != Severity.Info).Select(x => x.ToString()).ToList();
        string? built = null;
        if (!check.Diagnostics.HasErrors) built = SiteBuilder.Build(repo, Path.Combine(root, "out"));
        Console.WriteLine(message + (built is null ? " (build skipped: check has errors)" : "; rebuilt out/index.html"));
        SendJson(res, new { ok = true, message, problems, built = built is not null });
    }

    object ThemeInfo()
    {
        var repo = Repo();
        var theme = repo.Theme;
        var counts = PresetUsage.CountAll(repo);
        ThemeDrafts d;
        lock (gate) d = drafts;
        return new
        {
            fonts = theme.Fonts.Values.Select(f => new { name = f.Name, props = f.Props, usedBy = ThemeEditor.FontUsers(theme, f.Name) }),
            roles = theme.Roles.Values.Select(r => new { name = r.Name, props = r.Props }),
            presets = theme.Presets.Values.Select(p => new
            {
                name = p.Name,
                kind = p.Kind,
                props = p.Props,
                uses = counts.GetValueOrDefault(p.Name),
                usedAt = PresetUsage.Find(repo, p.Name).Take(12).Select(u => u.ToString()),
                builtIn = Theme.BuiltInPresets.GetValueOrDefault(p.Name),
            }),
            catalog = new { presets = StyleCatalog.Preset, roles = StyleCatalog.Role, fonts = StyleCatalog.Font },
            kinds = PresetKinds.Creatable,
            fontFiles = editor.FontFiles(),
            drafts = d,
        };
    }

    static T Read<T>(HttpListenerRequest req) where T : new()
    {
        using var reader = new StreamReader(req.InputStream, Encoding.UTF8);
        var text = reader.ReadToEnd();
        return text.Length == 0 ? new T() : JsonSerializer.Deserialize<T>(text, Json) ?? new T();
    }

    void SendFont(HttpListenerResponse res, string relative)
    {
        var fontsDir = Path.GetFullPath(Path.Combine(root, "fonts"));
        var full = Path.GetFullPath(Path.Combine(fontsDir, Uri.UnescapeDataString(relative)));
        var ext = Path.GetExtension(full).ToLowerInvariant();
        if (!full.StartsWith(fontsDir + Path.DirectorySeparatorChar) || !File.Exists(full) || !StyleCatalog.FontExtensions.Contains(ext))
        {
            Fail(res, 404, "Not found");
            return;
        }
        res.ContentType = ext switch { ".otf" => "font/otf", ".woff" => "font/woff", ".woff2" => "font/woff2", _ => "font/ttf" };
        var bytes = File.ReadAllBytes(full);
        res.ContentLength64 = bytes.Length;
        res.OutputStream.Write(bytes);
        res.Close();
    }

    static void Send(HttpListenerResponse res, string text, string type)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        res.ContentType = type + "; charset=utf-8";
        res.Headers["Cache-Control"] = "no-store";
        res.ContentLength64 = bytes.Length;
        res.OutputStream.Write(bytes);
        res.Close();
    }

    static void SendJson(HttpListenerResponse res, object value) =>
        Send(res, JsonSerializer.Serialize(value, Json), "application/json");

    static void Fail(HttpListenerResponse res, int status, string message)
    {
        res.StatusCode = status;
        Send(res, message, "text/plain");
    }
}
