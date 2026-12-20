using System.Diagnostics;
using System.Net;
using System.Text;
using System.Text.Json;
using Domain.Source.Checking;
using Domain.Source.Rendering;
using Domain.Source.Styling;

namespace Domain.Source.Cli;

/// <summary>
/// The format editor: a local web page that edits theme.yaml presets with a live preview of the real chapter.
/// Unsaved edits live here as drafts; Save writes them into theme.yaml in place.
/// </summary>
sealed class FormatServer(string root, int port)
{
    Dictionary<string, Dictionary<string, string>> drafts = new();
    readonly object gate = new();
    static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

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
                    Send(res, Preview(), "text/html");
                    break;
                case ("GET", "/api/theme"):
                    SendJson(res, ThemeInfo());
                    break;
                case ("POST", "/api/draft"):
                {
                    var body = ReadPresets(req);
                    if (body is null) { Fail(res, 400, "Values may not hold ; { } < > quotes or backslashes."); break; }
                    lock (gate) drafts = body;
                    var repo = SourceRepo.Load(root);
                    Send(res, ThemeCss.Generate(repo.Theme.With(body)), "text/css");
                    break;
                }
                case ("POST", "/api/save"):
                {
                    var body = ReadPresets(req);
                    if (body is null) { Fail(res, 400, "Values may not hold ; { } < > quotes or backslashes."); break; }
                    SendJson(res, Save(body));
                    break;
                }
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

    string Preview()
    {
        var repo = SourceRepo.Load(root);
        Dictionary<string, Dictionary<string, string>> d;
        lock (gate) d = drafts;
        return HtmlRenderer.RenderPage(repo, new HtmlOptions { FontBase = "/fonts/", Theme = repo.Theme.With(d) });
    }

    object ThemeInfo()
    {
        var repo = SourceRepo.Load(root);
        Dictionary<string, Dictionary<string, string>> d;
        lock (gate) d = drafts;
        return new
        {
            roles = repo.Theme.Roles.Keys,
            placements = PresetKinds.Placements,
            presets = repo.Theme.Presets.Values.Select(p => new { name = p.Name, kind = p.Kind, props = p.Props }),
            drafts = d,
        };
    }

    object Save(Dictionary<string, Dictionary<string, string>> changes)
    {
        var themePath = Path.Combine(root, "theme.yaml");
        var text = File.ReadAllText(themePath);
        foreach (var (preset, props) in changes)
            text = ThemeFile.SetPresetProps(text, preset, props.Where(kv => kv.Key != "kind").ToDictionary());
        File.WriteAllText(themePath, text, new UTF8Encoding(false));
        lock (gate) drafts = new();

        var repo = SourceRepo.Load(root);
        var check = Checker.Check(repo);
        var themeProblems = check.Diagnostics.Where(x => x.File == "theme.yaml").Select(x => x.ToString()).ToList();
        string? built = null;
        if (!check.Diagnostics.HasErrors) built = SiteBuilder.Build(repo, Path.Combine(root, "out"));
        Console.WriteLine($"Saved {string.Join(", ", changes.Keys)} to theme.yaml" + (built is null ? " (build skipped: check has errors)" : $"; rebuilt {built}"));
        return new { ok = true, saved = changes.Keys, problems = themeProblems, built };
    }

    static Dictionary<string, Dictionary<string, string>>? ReadPresets(HttpListenerRequest req)
    {
        using var reader = new StreamReader(req.InputStream, Encoding.UTF8);
        var body = JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, string>>>(reader.ReadToEnd()) ?? new();
        return body.Values.SelectMany(p => p.Values).All(Theme.IsSafeValue) ? body : null;
    }

    void SendFont(HttpListenerResponse res, string relative)
    {
        var fontsDir = Path.GetFullPath(Path.Combine(root, "fonts"));
        var full = Path.GetFullPath(Path.Combine(fontsDir, Uri.UnescapeDataString(relative)));
        if (!full.StartsWith(fontsDir + Path.DirectorySeparatorChar) || !File.Exists(full) || Path.GetExtension(full) != ".ttf")
        {
            Fail(res, 404, "Not found");
            return;
        }
        res.ContentType = "font/ttf";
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
