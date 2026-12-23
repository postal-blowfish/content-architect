using System.Diagnostics;
using System.Net;
using System.Text;
using System.Text.Json;
using Domain.Source.Checking;
using Domain.Source.Data;
using Domain.Source.Prose;
using Domain.Source.Rendering;
using Domain.Source.Styling;

namespace Domain.Source.Server;

/// <summary>
/// The editor's local web server: the editor (project tree, text, preview, properties) at /, and
/// the format editor at /format. The domainsrc tool opens it in a browser; the editor window
/// (Domain.Source.App) shows it in its own window. The format editor: a local web page that defines the theme (presets, roles, fonts) with a live
/// preview of the real chapter. Property edits are drafts until Save; creating, renaming and deleting
/// presets and fonts write theme.yaml at once (a rename also updates the text that uses the preset).
/// </summary>
public sealed class FormatServer(string root, int port)
{
    ThemeDrafts drafts = new();
    readonly object gate = new();
    readonly ThemeEditor editor = new(root);
    static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, PropertyNameCaseInsensitive = true };

    HttpListener? listener;

    /// <summary>The server's address once started, like http://localhost:5170/.</summary>
    public string Url => $"http://localhost:{port}/";

    /// <summary>A free port on this computer, for the editor window, which needs no fixed one.</summary>
    public static int FreePort()
    {
        var probe = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        var free = ((IPEndPoint)probe.LocalEndpoint).Port;
        probe.Stop();
        return free;
    }

    /// <summary>Starts answering requests in the background and returns the address.</summary>
    public string Start()
    {
        listener = new HttpListener();
        listener.Prefixes.Add(Url);
        listener.Start();
        _ = Task.Run(async () =>
        {
            while (listener.IsListening)
            {
                HttpListenerContext ctx;
                try { ctx = await listener.GetContextAsync(); }
                catch (Exception) when (!listener.IsListening) { break; }
                _ = Task.Run(() => Handle(ctx));
            }
        });
        return Url;
    }

    public void Stop() => listener?.Close();

    /// <summary>Serves until stopped (Ctrl+C), optionally opening a page in the browser.</summary>
    /// <param name="page">The page to open: "" for the editor, "format" for the format editor on its own.</param>
    public async Task RunAsync(bool openBrowser, string page = "")
    {
        var url = Start() + page;
        Console.WriteLine($"{(page == "format" ? "Format editor" : "Domain Source editor")} running at {url}  (Ctrl+C to stop)");
        if (openBrowser)
        {
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
            catch { /* no browser available: the URL is printed above */ }
        }
        await Task.Delay(Timeout.Infinite);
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
                    Send(res, AppPage.Html, "text/html");
                    break;
                case ("GET", "/format"):
                    Send(res, EditorPage.Html, "text/html");
                    break;
                case ("GET", "/api/project"):
                    SendJson(res, ProjectOutline.Of(Repo()));
                    break;
                case ("GET", "/api/markup"):
                    if (ProjectOutline.Markup(Repo(), req.QueryString["id"] ?? "") is { } markup) Send(res, markup, "text/plain");
                    else Fail(res, 404, "Nothing has that ID.");
                    break;
                case ("GET", "/api/blocks"):
                {
                    var repo = Repo();
                    var owner = req.QueryString["owner"] ?? "";
                    try
                    {
                        var blocks = BlockEditor.Blocks(repo, owner);
                        var (defs, html) = HtmlRenderer.RenderFragments(repo, owner, Options());
                        SendJson(res, new { blocks, html, defs });
                    }
                    catch (BlockEditException ex) { Fail(res, 404, ex.Message); }
                    break;
                }
                case ("GET", "/fonts.css"):
                    Send(res, ThemeCss.FontFaces(Options().Theme ?? Repo().Theme, "/fonts/"), "text/css");
                    break;
                case ("GET", "/page.css"):
                    Send(res, HtmlRenderer.PageCss(Repo(), Options()), "text/css");
                    break;
                case ("GET", "/api/addresses"):
                    SendJson(res, BlockEditor.Addresses(Repo()).Select(a => new { address = a.Address, name = a.Name, kind = a.Kind }));
                    break;
                case ("GET", "/api/props"):
                    if (Properties.Describe(Repo(), req.QueryString["id"] ?? "") is { } props) SendJson(res, props);
                    else Fail(res, 404, "Nothing has that ID.");
                    break;
                case ("POST", "/api/props"):
                    Write(res, () =>
                    {
                        var b = Read<Dictionary<string, string?>>(req);
                        return Properties.Set(root, b.GetValueOrDefault("id") ?? "", b.GetValueOrDefault("key") ?? "", b.GetValueOrDefault("value"));
                    });
                    break;
                case ("POST", "/api/section/new"):
                    EditBlocks(res, () =>
                    {
                        var b = Read<Dictionary<string, List<string>>>(req);
                        var id = SectionMaker.Create(root, b.GetValueOrDefault("ids") ?? []);
                        return ($"Made a new section, {id}", [id]);
                    });
                    break;
                case ("POST", "/api/block/save"):
                    EditBlocks(res, () =>
                    {
                        var b = Read<Dictionary<string, string?>>(req);
                        var id = b.GetValueOrDefault("id") ?? "";
                        var ids = BlockEditor.Save(root, id, b.GetValueOrDefault("markup") ?? "");
                        return (ids.Count == 0 ? $"Deleted {id}" : ids.Count == 1 ? $"Saved {id}" : $"Saved {id} as {ids.Count} blocks", ids);
                    });
                    break;
                case ("POST", "/api/block/add"):
                    EditBlocks(res, () =>
                    {
                        var b = Read<Dictionary<string, string?>>(req);
                        var ids = BlockEditor.Add(root, b.GetValueOrDefault("owner") ?? "", b.GetValueOrDefault("after"), b.GetValueOrDefault("markup") ?? "");
                        return ($"Added {string.Join(", ", ids)}", ids);
                    });
                    break;
                case ("POST", "/api/block/delete"):
                    EditBlocks(res, () =>
                    {
                        var id = Read<Dictionary<string, string?>>(req).GetValueOrDefault("id") ?? "";
                        BlockEditor.Delete(root, id);
                        return ($"Deleted {id}", []);
                    });
                    break;
                case ("POST", "/api/block/duplicate"):
                    EditBlocks(res, () =>
                    {
                        var b = Read<Dictionary<string, string?>>(req);
                        var ids = BlockEditor.Duplicate(root, b.GetValueOrDefault("id") ?? "", b.GetValueOrDefault("owner"), b.GetValueOrDefault("after"));
                        return ($"Copied {b.GetValueOrDefault("id")} as {string.Join(", ", ids)}", ids);
                    });
                    break;
                case ("POST", "/api/block/move"):
                    EditBlocks(res, () =>
                    {
                        var b = Read<Dictionary<string, string?>>(req);
                        var id = b.GetValueOrDefault("id") ?? "";
                        BlockEditor.Move(root, id, b.GetValueOrDefault("owner") ?? "", b.GetValueOrDefault("after"));
                        return ($"Moved {id}", [id]);
                    });
                    break;
                case ("GET", "/api/changed"):
                    Send(res, ProjectOutline.LastChange(root).ToString(), "text/plain");
                    break;
                case ("GET", "/preview"):
                {
                    var o = Options();
                    Send(res, HtmlRenderer.RenderPage(Repo(), new HtmlOptions { FontBase = o.FontBase, Theme = o.Theme, Scheme = o.Scheme, Context = req.QueryString["context"] }), "text/html");
                    break;
                }
                case ("GET", "/api/display"):
                {
                    var theme = Repo().Theme;
                    SendJson(res, new
                    {
                        contexts = Display.Contexts(theme).Select(c => new { name = c.Name, label = c.Label, width = c.Width, height = c.Height }),
                        schemes = theme.Schemes.Keys.Prepend("light"),
                    });
                    break;
                }
                case ("GET", "/sample"):
                    Send(res, HtmlRenderer.RenderSample(Repo(), req.QueryString["preset"] ?? "", Options()), "text/html");
                    break;
                case ("GET", "/api/theme"):
                    SendJson(res, ThemeInfo());
                    break;
                case ("GET", "/symbol-check"):
                    Send(res, HtmlRenderer.RenderSymbolTest(Repo(), Options()), "text/html");
                    break;
                case ("GET", "/symbols"):
                    Send(res, HtmlRenderer.RenderSymbolSample(Repo(), Options()), "text/html");
                    break;
                case ("GET", "/api/glossary"):
                    SendJson(res, GlossaryInfo());
                    break;
                case ("POST", "/api/symbol/save"):
                    Write(res, () =>
                    {
                        var edit = Read<SymbolEdit>(req);
                        var file = SymbolEditor.Save(root, edit);
                        return (edit.IsNew ? $"Created {edit.Id.Trim()} in " : $"Saved {edit.Id.Trim()} to ") + file;
                    });
                    break;
                case ("POST", "/api/symbol/upload"):
                    Write(res, () =>
                    {
                        var b = Read<Dictionary<string, string?>>(req);
                        var name = SymbolEditor.AddSymbolFile(root, b.GetValueOrDefault("folder"), b.GetValueOrDefault("fileName") ?? "", b.GetValueOrDefault("svg") ?? "");
                        return $"Added symbols/{name}";
                    });
                    break;
                case ("POST", "/api/alias/set"):
                    Write(res, () =>
                    {
                        var b = Read<Dictionary<string, string?>>(req);
                        string name = (b.GetValueOrDefault("name") ?? "").Trim(), target = (b.GetValueOrDefault("target") ?? "").Trim();
                        var repo = Repo();
                        var index = new SourceIndex(repo);
                        if (!Aliases.NameShape().IsMatch(name))
                            throw new SymbolEditException("An alias is lowercase letters, digits and hyphens, with no dot, like crit.");
                        if (index.Targets.ContainsKey(name))
                            throw new SymbolEditException($"{name} is already an address, so it can't be an alias too.");
                        if (!index.Targets.ContainsKey(target))
                            throw new SymbolEditException($"There's nothing at {target} for {name} to stand for.");
                        Aliases.Set(root, name, target);
                        return $"@[{name}] now stands for @[{target}]";
                    });
                    break;
                case ("POST", "/api/alias/remove"):
                    Write(res, () =>
                    {
                        var name = (Read<Dictionary<string, string?>>(req).GetValueOrDefault("name") ?? "").Trim();
                        if (!Aliases.Remove(root, name)) throw new SymbolEditException($"There's no alias {name}.");
                        return $"Removed the alias {name}";
                    });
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
                        // Only what was saved leaves the drafts, so a save from the preset panel
                        // keeps the Format tab's unsaved edits.
                        lock (gate)
                            foreach (var (section, item, props) in body.All())
                            {
                                var bag = section == "presets" ? drafts.Presets : section == "roles" ? drafts.Roles : drafts.Fonts;
                                if (bag.TryGetValue(item, out var pending))
                                {
                                    foreach (var key in props.Keys) pending.Remove(key);
                                    if (pending.Count == 0) bag.Remove(item);
                                }
                            }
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
        // The editor's previews start in the light theme whatever the computer's setting; the
        // preview's switch shows the others.
        return new HtmlOptions { FontBase = "/fonts/", Theme = repo.Theme.With(d), Scheme = "light" };
    }

    /// <summary>Runs a change to the files, then rechecks and rebuilds, and reports the outcome.</summary>
    void Write(HttpListenerResponse res, Func<string> change, Func<List<string>>? ids = null)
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
        SendJson(res, new { ok = true, message, problems, built = built is not null, ids = ids?.Invoke() ?? [] });
    }

    /// <summary>A change from the text panel: runs it, rechecks, rebuilds out/, and answers with the IDs it made.</summary>
    void EditBlocks(HttpListenerResponse res, Func<(string Message, List<string> Ids)> change)
    {
        List<string> ids = [];
        Write(res, () =>
        {
            var (message, made) = change();
            ids = made;
            return message;
        }, () => ids);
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

    /// <summary>Everything the Glossary tab shows: every symbol, the types a new one can be, icons, styles and aliases.</summary>
    object GlossaryInfo()
    {
        var repo = Repo();
        var data = repo.Data;
        var keys = SymbolEditor.Fields.Select(f => f.Key).ToArray();
        return new
        {
            entries = data.Records.Values.Where(r => r.Has("symbol") || r.Has("glyph"))
                .OrderBy(r => r.Schema.Label, StringComparer.Ordinal).ThenBy(r => r.Id, StringComparer.Ordinal)
                .Select(r => new
                {
                    id = r.Id,
                    type = r.Schema.Type,
                    group = r.Schema.Label,
                    file = r.File,
                    values = keys.ToDictionary(k => k, k => r.Get(k)),
                    fields = keys.Where(k => r.Schema.Fields.Any(f => f.Name == k)),
                    required = r.Schema.Fields.Where(f => f.Required).Select(f => f.Name),
                    // Attributes have no color of their own: they draw in their domain's.
                    colorFrom = r.Schema.Fields.Any(f => f.Name == "color") ? null : r.Get("domain"),
                }),
            types = SymbolEditor.CreatableTypes(data).Select(s => new
            {
                type = s.Type, label = s.Label, prefix = s.Prefix,
                fields = keys.Where(k => s.Fields.Any(f => f.Name == k)),
                required = s.Fields.Where(f => f.Required).Select(f => f.Name),
            }),
            symbolFiles = Symbols.AllFiles(root),
            folders = Directory.Exists(Path.Combine(root, Symbols.Folder))
                ? Directory.GetDirectories(Path.Combine(root, Symbols.Folder)).Select(d => Path.GetFileName(d)).Order().ToList()
                : new List<string>(),
            styles = repo.Theme.Presets.Values.Where(p => p.Kind == PresetKinds.Inline && p.Name != "dropword").Select(p => p.Name),
            aliases = data.Aliases.Select(a => new { name = a.Key, target = a.Value }),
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
