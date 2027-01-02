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
public sealed partial class FormatServer(string startRoot, int port)
{
    ThemeDrafts drafts = new();
    readonly object gate = new();
    string root = Path.GetFullPath(startRoot);
    ThemeEditor editor = new(startRoot);

    /// <summary>The project the editor shows now; File > Open and New change it.</summary>
    public string Root => root;

    /// <summary>Raised after File > Open or New moves the editor to another project, with its folder.</summary>
    public event Action<string>? RootChanged;

    /// <summary>
    /// Set by the editor window: closes it and has a helper rebuild the editor and open it again
    /// (Matt, 2026-12-28: "Rebuild and restart" after a pull brings in a new editor). Returns why it
    /// couldn't, or null once the helper is on its way. Null when the editor runs in a browser.
    /// </summary>
    public Func<string?>? Restart { get; set; }

    /// <summary>Points the editor at another project and remembers it among the recent ones.</summary>
    public void OpenProject(string newRoot)
    {
        newRoot = Path.GetFullPath(newRoot);
        lock (gate)
        {
            root = newRoot;
            editor = new ThemeEditor(newRoot);
            drafts = new();
        }
        Recent.Add(newRoot);
        RootChanged?.Invoke(newRoot);
    }

    /// <summary>
    /// A port for the editor window: the same one every time when it's free, so the window's
    /// stored settings (panel sizes, the preview's context) carry over from one run to the next.
    /// </summary>
    public static int PreferredPort(int wanted = 47815)
    {
        try
        {
            var probe = new System.Net.Sockets.TcpListener(IPAddress.Loopback, wanted);
            probe.Start();
            probe.Stop();
            return wanted;
        }
        catch (System.Net.Sockets.SocketException) { return FreePort(); }
    }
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
            if (path == "/records" || path.StartsWith("/api/records/"))
            {
                HandleRecords(req, res, path);
                return;
            }
            switch (req.HttpMethod, path)
            {
                case ("GET", "/"):
                    Send(res, UiSettings.Into(UiTheme.WithDark(ColorPick.Into(AppPage.Html))), "text/html");
                    break;
                case ("GET", "/format"):
                    Send(res, UiSettings.Into(UiTheme.WithDark(ColorPick.Into(EditorPage.Html))), "text/html");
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
                    // A chapter's drop word is written into its text when its section opens, so
                    // markup mode shows it as {dropword:Word} (Matt, 2026-12-26).
                    if (repo.Theme.Presets.ContainsKey("dropword"))
                    {
                        var missing = HtmlRenderer.Openers(repo.Book).Where(o => o.Passage.Id == owner)
                            .Select(o => (o.Passage, o.Paragraph, Word: HtmlRenderer.OpeningWord(o.Paragraph.Inlines)))
                            .Where(o => o.Word is not null).Select(o => (o.Passage, o.Paragraph, o.Word!)).ToList();
                        if (missing.Count > 0)
                        {
                            lock (editor) DropWordWriter.WriteIn(missing);
                            repo = Repo();
                        }
                    }
                    try
                    {
                        var blocks = BlockEditor.Blocks(repo, owner);
                        var (defs, html) = HtmlRenderer.RenderFragments(repo, owner, Options());
                        SendJson(res, new { blocks, html, defs });
                    }
                    catch (BlockEditException ex) { Fail(res, 404, ex.Message); }
                    break;
                }
                case ("GET", "/colorpick.js"):
                    Send(res, ColorPick.Js, "text/javascript");
                    break;
                case ("GET", "/api/palette"):
                {
                    var theme = Repo().Theme;
                    SendJson(res, Palette.Entries(theme).Select(e => new { name = e.Name, light = e.Light, dark = e.Dark, use = e.Use, users = ThemeEditor.PaletteUsers(theme, e.Name) }));
                    break;
                }
                case ("GET", "/api/palette/loose"):
                    SendJson(res, new { count = ThemeEditor.LooseColors(Repo().Theme).Count });
                    break;
                case ("POST", "/api/palette/move"):
                    Write(res, () =>
                    {
                        var (colors, props) = editor.MoveColorsIntoPalette();
                        return colors == 0 ? "Nothing to move" : $"Moved {colors} color(s) into the palette; {props} preset propert{(props == 1 ? "y names one" : "ies name them")} now";
                    });
                    break;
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
                case ("GET", "/guide"):
                    Send(res, GuidePage.Html, "text/html");
                    break;
                case ("GET", "/api/app"):
                    SendJson(res, new { root, name = Path.GetFileName(root.TrimEnd(Path.DirectorySeparatorChar)), recent = Recent.List().Where(r => r != root), canRestart = Restart is not null });
                    break;
                case ("POST", "/api/project/new"):
                {
                    var b = Read<Dictionary<string, string?>>(req);
                    try
                    {
                        var made = Domain.Source.Projects.ProjectMaker.Create(b.GetValueOrDefault("folder") ?? "", b.GetValueOrDefault("title") ?? "", root);
                        OpenProject(made);
                        SendJson(res, new { ok = true, root = made, message = $"Made a new project in {made}" });
                    }
                    catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
                    {
                        Fail(res, 400, ex.Message);
                    }
                    break;
                }
                case ("POST", "/api/project/open"):
                {
                    var folder = (Read<Dictionary<string, string?>>(req).GetValueOrDefault("folder") ?? "").Trim().Trim('"');
                    var found = folder.Length > 0 && Directory.Exists(folder) ? Paths.FindRoot(folder) : null;
                    if (found is null) { Fail(res, 400, $"There's no Domain Source project in {folder} (it would hold theme.yaml and text/publication.yaml)."); break; }
                    OpenProject(found);
                    SendJson(res, new { ok = true, root = found, message = $"Opened {found}" });
                    break;
                }
                case ("POST", "/api/arrange"):
                    EditBlocks(res, () => Arrange(Read<Dictionary<string, string?>>(req)));
                    break;
                case ("GET", "/api/art"):
                    try { SendJson(res, Domain.Source.Projects.ArtBoxes.Describe(Repo(), req.QueryString["id"] ?? "")); }
                    catch (Domain.Source.Projects.ArtBoxException ex) { Fail(res, 404, ex.Message); }
                    break;
                case ("GET", "/api/art/file"):
                {
                    // A picture of the book's, for the preview's art boxes: only a picture, and only inside the book.
                    var rel = (req.QueryString["path"] ?? "").Replace('\\', '/');
                    var full = Path.GetFullPath(Path.Combine(root, rel));
                    if (!Formats.IsArtPath(rel) || !full.StartsWith(Path.GetFullPath(root), StringComparison.Ordinal) || !File.Exists(full)) { Fail(res, 404, "No such picture."); break; }
                    var ext = Path.GetExtension(full).ToLowerInvariant();
                    res.ContentType = ext switch { ".svg" => "image/svg+xml", ".png" => "image/png", ".webp" => "image/webp", _ => "image/jpeg" };
                    res.AddHeader("Cache-Control", "max-age=3600");
                    res.OutputStream.Write(File.ReadAllBytes(full));
                    res.Close();
                    break;
                }
                case ("POST", "/api/art/upload"):
                    Write(res, () =>
                    {
                        var b = Read<Dictionary<string, string?>>(req);
                        byte[] bytes;
                        try { bytes = Convert.FromBase64String(b.GetValueOrDefault("data") ?? ""); }
                        catch (FormatException) { throw new Domain.Source.Projects.ArtBoxException("The picture didn't arrive whole; try adding it again."); }
                        var rel = Domain.Source.Projects.ArtBoxes.Upload(root, b.GetValueOrDefault("id") ?? "", b.GetValueOrDefault("name") ?? "", bytes);
                        return $"Added {rel}";
                    });
                    break;
                case ("GET", "/api/opening-art"):
                    SendJson(res, Domain.Source.Projects.OpeningArtEditor.Slots(Repo()));
                    break;
                case ("GET", "/api/opening-art/file"):
                {
                    var repo = Repo();
                    string? file = null;
                    try { file = Domain.Source.Projects.OpeningArtEditor.FileOf(repo, req.QueryString["slot"] ?? ""); }
                    catch (InvalidOperationException ex) { Fail(res, 404, ex.Message); break; }
                    if (file is null)
                    {
                        var svg = Convert.FromBase64String(HtmlRenderer.MissingArt[(HtmlRenderer.MissingArt.IndexOf(',') + 1)..]);
                        res.ContentType = "image/svg+xml";
                        res.OutputStream.Write(svg);
                        res.Close();
                        break;
                    }
                    var ext = Path.GetExtension(file).ToLowerInvariant();
                    res.ContentType = ext switch { ".svg" => "image/svg+xml", ".png" => "image/png", ".webp" => "image/webp", _ => "image/jpeg" };
                    res.AddHeader("Cache-Control", "no-store");
                    res.OutputStream.Write(File.ReadAllBytes(Path.Combine(root, file)));
                    res.Close();
                    break;
                }
                case ("POST", "/api/opening-art"):
                    Write(res, () =>
                    {
                        var b = Read<Dictionary<string, string?>>(req);
                        byte[] bytes;
                        try { bytes = Convert.FromBase64String(b.GetValueOrDefault("data") ?? ""); }
                        catch (FormatException) { throw new Domain.Source.Projects.OpeningArtException("The picture didn't arrive whole; try adding it again."); }
                        var rel = Domain.Source.Projects.OpeningArtEditor.Save(root, b.GetValueOrDefault("slot") ?? "", b.GetValueOrDefault("name") ?? "", bytes);
                        return $"Added {rel}";
                    });
                    break;
                case ("POST", "/api/opening-art/remove"):
                    Write(res, () =>
                    {
                        var slot = Read<Dictionary<string, string?>>(req).GetValueOrDefault("slot") ?? "";
                        return Domain.Source.Projects.OpeningArtEditor.Remove(root, slot) ? "Took the picture away; that opening draws the missing-art picture." : "That slot had no picture.";
                    });
                    break;
                case ("POST", "/api/find"):
                    try
                    {
                        var hits = Domain.Source.Projects.Finder.Find(Repo(), Read<FindRequest>(req).Query());
                        SendJson(res, new { hits, count = hits.Count });
                    }
                    catch (InvalidOperationException ex) { Fail(res, 400, ex.Message); }
                    break;
                case ("POST", "/api/replace"):
                    Write(res, () =>
                    {
                        var b = Read<FindRequest>(req);
                        var done = Domain.Source.Projects.Finder.Replace(root, b.Query(), b.With ?? "", b.Only);
                        return done.Replaced == 0 ? "Nothing to replace." :
                            $"Replaced {done.Replaced} in {done.Files.Count} file{(done.Files.Count == 1 ? "" : "s")}.";
                    });
                    break;
                case ("POST", "/api/import/scan"):
                    try
                    {
                        var from = Read<Dictionary<string, string?>>(req).GetValueOrDefault("from") ?? "";
                        SendJson(res, Domain.Source.Projects.Importer.Scan(from, root));
                    }
                    catch (InvalidOperationException ex) { Fail(res, 400, ex.Message); }
                    break;
                case ("POST", "/api/import"):
                {
                    List<string> lines = [];
                    Write(res, () =>
                    {
                        var b = Read<ImportRequest>(req);
                        lines = Domain.Source.Projects.Importer.Import(b.From ?? "", root,
                            new Domain.Source.Projects.ImportChoice(b.Presets, b.Symbols, b.Types, b.Aliases, b.Replace));
                        return string.Join(" ", lines);
                    }, () => lines);
                    break;
                }
                case ("POST", "/api/check"):
                    SendJson(res, Tidy(fix: (Read<Dictionary<string, string?>>(req).GetValueOrDefault("fix") ?? "") == "true"));
                    break;
                case ("POST", "/api/build"):
                {
                    var repo = Repo();
                    var check = Checker.Check(repo);
                    var problems = check.Diagnostics.Where(x => x.Severity != Severity.Info).Select(x => x.ToString()).ToList();
                    if (check.Diagnostics.HasErrors) { SendJson(res, new { ok = false, message = "The check found errors, so nothing was built. Fix them first.", problems }); break; }
                    var outDir = Path.Combine(root, "out");
                    var page = SiteBuilder.Build(repo, outDir);
                    var bundle = BundleWriter.Write(repo, outDir);
                    SendJson(res, new { ok = true, message = $"Built {Paths.Rel(root, page)} and {Paths.Rel(root, bundle)}", problems });
                    break;
                }
                case ("POST", "/api/open-built"):
                {
                    var page = Path.Combine(root, "out", "index.html");
                    if (!File.Exists(page)) { Fail(res, 400, "Nothing is built yet; use Build first."); break; }
                    try { Process.Start(new ProcessStartInfo(page) { UseShellExecute = true }); SendJson(res, new { ok = true, message = "Opened the built page in your browser." }); }
                    catch (Exception ex) { Fail(res, 400, $"Couldn't open it ({ex.Message}). It's at {page}."); }
                    break;
                }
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
                case ("GET", "/api/git"):
                {
                    // Pull and push (Matt, 2026-12-27): where the book, the rules and the editor stand.
                    var fetch = req.QueryString["fetch"] == "1";
                    var repos = Domain.Source.Projects.GitSync.Repos(root, Domain.Source.Projects.GitSync.EditorFolder(AppContext.BaseDirectory));
                    SendJson(res, repos.Select(r => Domain.Source.Projects.GitSync.State(r.Role, r.Label, r.Folder, fetch)).ToList());
                    break;
                }
                case ("POST", "/api/git/commit-all"):
                {
                    // Commit everything (Matt, 2026-12-28): each repository with the message typed for it, by role.
                    var messages = Read<Dictionary<string, string?>>(req);
                    var repos = Domain.Source.Projects.GitSync.Repos(root, Domain.Source.Projects.GitSync.EditorFolder(AppContext.BaseDirectory))
                        .Where(r => r.Role != "editor")
                        .Select(r => (r.Label, r.Folder, messages.GetValueOrDefault(r.Role)));
                    var result = Domain.Source.Projects.GitSync.CommitAll(repos);
                    SendJson(res, new { ok = result.Ok, message = result.Message, output = result.Output });
                    break;
                }
                case ("POST", "/api/git"):
                {
                    var b = Read<Dictionary<string, string?>>(req);
                    var repo = Domain.Source.Projects.GitSync.Repos(root, Domain.Source.Projects.GitSync.EditorFolder(AppContext.BaseDirectory))
                        .FirstOrDefault(r => r.Role == b.GetValueOrDefault("role"));
                    if (repo.Folder is null) { Fail(res, 400, "There's no such repository in this project."); break; }
                    var before = Domain.Source.Projects.GitSync.Head(repo.Folder);
                    var result = b.GetValueOrDefault("action") switch
                    {
                        "pull" => Domain.Source.Projects.GitSync.Pull(repo.Folder),
                        "push" => Domain.Source.Projects.GitSync.Push(repo.Folder),
                        "commit" => Domain.Source.Projects.GitSync.Commit(repo.Folder, b.GetValueOrDefault("message") ?? ""),
                        _ => new Domain.Source.Projects.GitResult(false, "Pull, push or commit.", ""),
                    };
                    // Whether a pull brought commits in: the book's and the rules' are drawn again in
                    // place; the editor's offer to rebuild and restart.
                    var updated = b.GetValueOrDefault("action") == "pull" && result.Ok && Domain.Source.Projects.GitSync.Head(repo.Folder) != before;
                    SendJson(res, new { ok = result.Ok, message = $"{repo.Label}: {result.Message}", output = result.Output, updated });
                    break;
                }
                case ("POST", "/api/editor/restart"):
                {
                    if (Restart is null) { Fail(res, 400, "The editor rebuilds itself only in its own window. Close it and run tools\\install-editor-shortcut.ps1 again."); break; }
                    var why = Restart();
                    if (why is not null) { Fail(res, 400, why); break; }
                    SendJson(res, new { ok = true, message = "Closing to rebuild the editor; it opens again when the build is done." });
                    break;
                }
                case ("POST", "/api/ui-settings"):
                {
                    // The pages' own settings, copied into the user's settings folder (UiSettings).
                    var b = Read<Dictionary<string, string?>>(req);
                    SendJson(res, new { ok = UiSettings.Set(b.GetValueOrDefault("key") ?? "", b.GetValueOrDefault("value")) });
                    break;
                }
                case ("GET", "/api/changed"):
                    Send(res, ProjectOutline.LastChange(root).ToString(), "text/plain");
                    break;
                case ("GET", "/preview"):
                {
                    var o = Options();
                    Send(res, HtmlRenderer.RenderPage(Repo(), new HtmlOptions { FontBase = o.FontBase, Theme = o.Theme, Scheme = o.Scheme, Context = req.QueryString["context"], Covers = req.QueryString["view"] == "covers", ArtBase = "/api/art/file?path=" }), "text/html");
                    break;
                }
                case ("GET", "/api/display"):
                {
                    var theme = Repo().Theme;
                    SendJson(res, new
                    {
                        contexts = Display.Contexts(theme).Select(c => new { name = c.Name, label = c.Label, width = c.Width, height = c.Height }),
                        schemes = Display.Schemes(theme).Keys.Prepend("light"),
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
                case ("POST", "/api/palette/add"):
                    Write(res, () =>
                    {
                        var b = Read<Dictionary<string, string?>>(req);
                        editor.AddPaletteColor(b.GetValueOrDefault("name") ?? "", b.GetValueOrDefault("light") ?? "", b.GetValueOrDefault("dark") ?? "");
                        return $"Added {b.GetValueOrDefault("name")?.Trim()} to the palette";
                    });
                    break;
                case ("POST", "/api/palette/set"):
                    Write(res, () =>
                    {
                        var b = Read<Dictionary<string, string?>>(req);
                        var name = b.GetValueOrDefault("name") ?? "";
                        editor.SetPaletteColor(name, b.GetValueOrDefault("light"), b.GetValueOrDefault("dark"));
                        return $"Saved {name}";
                    });
                    break;
                case ("POST", "/api/palette/rename"):
                    Write(res, () =>
                    {
                        var b = Read<Dictionary<string, string?>>(req);
                        string from = b.GetValueOrDefault("from") ?? "", to = b.GetValueOrDefault("to") ?? "";
                        var changed = editor.RenamePaletteColor(from, to);
                        return $"Renamed {from} to {to.Trim()}" + (changed > 0 ? $" and updated {changed} preset propert{(changed == 1 ? "y" : "ies")}" : "");
                    });
                    break;
                case ("POST", "/api/palette/delete"):
                    Write(res, () =>
                    {
                        var name = Read<Dictionary<string, string?>>(req).GetValueOrDefault("name") ?? "";
                        editor.DeletePaletteColor(name);
                        return $"Took {name} out of the palette";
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

    sealed class FindRequest
    {
        public string? Text { get; set; }
        public string? With { get; set; }
        public bool MatchCase { get; set; }
        public bool Words { get; set; }
        public string? Scope { get; set; }
        /// <summary>Replace only these hits; leave it out to replace every one.</summary>
        public List<Domain.Source.Projects.FindHitRef>? Only { get; set; }
        public Domain.Source.Projects.FindQuery Query() =>
            new(Text ?? "", MatchCase, Words, Scope is { Length: > 0 } sc ? sc : Domain.Source.Projects.FindScopes.All);
    }

    sealed class ImportRequest
    {
        public string? From { get; set; }
        public List<string>? Presets { get; set; }
        public List<string>? Symbols { get; set; }
        public List<string>? Types { get; set; }
        public bool Aliases { get; set; }
        public bool Replace { get; set; }
    }

    /// <summary>The Arrange menu's actions.</summary>
    (string Message, List<string> Ids) Arrange(Dictionary<string, string?> b)
    {
        string Get(string k) => b.GetValueOrDefault(k) ?? "";
        string? Opt(string k) => b.GetValueOrDefault(k) is { Length: > 0 } v ? v : null;
        int Delta() => Get("delta") == "-1" ? -1 : 1;
        switch (Get("action"))
        {
            case "new-chapter":
                var ch = Domain.Source.Projects.Organizer.NewChapter(root, Get("title"), Opt("after"));
                return ($"Added the chapter {Get("title").Trim()}", [ch]);
            case "new-part":
                var bp = Domain.Source.Projects.Organizer.NewPart(root, Get("title"), Opt("after"));
                return ($"Added the part {Get("title").Trim()}", [bp]);
            case "new-section":
                var sec = Domain.Source.Projects.Organizer.NewSection(root, Get("chapter"), Get("name"), Opt("after"));
                return ($"Added the section {Get("name").Trim()}", [sec]);
            case "new-sidebar":
                var sb = Domain.Source.Projects.Organizer.NewSidebar(root, Get("section"), Get("name"), Opt("preset") ?? "sidebar");
                return ("Added a sidebar", [sb]);
            case "add-matter":
            {
                var added = Domain.Source.Projects.MatterMaker.AddStandard(root);
                return (added.Count == 0 ? "The project already has the standard covers, front matter and back matter" : "Added " + string.Join("; ", added), []);
            }
            case "add-openers":
            {
                var given = Domain.Source.Projects.ChapterOpeners.AddMissing(root);
                return (given.Count == 0 ? "Every chapter has an opener already" : $"Gave {given.Count} chapter{(given.Count == 1 ? "" : "s")} an opener: {string.Join("; ", given)}", []);
            }
            case "move-chapter":
                Domain.Source.Projects.Organizer.MoveChapter(root, Get("id"), Delta());
                return (Delta() < 0 ? "Moved the chapter up" : "Moved the chapter down", [Get("id")]);
            case "move-section":
                Domain.Source.Projects.Organizer.MoveSection(root, Get("id"), Delta());
                return (Delta() < 0 ? "Moved the section up" : "Moved the section down", [Get("id")]);
            case "section-to-chapter":
                Domain.Source.Projects.Organizer.MoveSectionToChapter(root, Get("id"), Get("chapter"));
                return ("Moved the section to another chapter", [Get("id")]);
            case "group-sections":
            {
                var ids = Get("ids").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
                Domain.Source.Projects.SectionGroups.Set(root, ids, Opt("name"));
                return (Opt("name") is { } gn ? $"Grouped {ids.Count} section{(ids.Count == 1 ? "" : "s")} as {gn.Trim()}" : $"Took {ids.Count} section{(ids.Count == 1 ? "" : "s")} out of their group", ids);
            }
            case "rename-group":
                Domain.Source.Projects.SectionGroups.Rename(root, Get("chapter"), Get("from"), Get("to"));
                return ($"Renamed the group {Get("from")} to {Get("to").Trim()}", []);
            case "duplicate-sections":
            {
                var ids = Get("ids").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
                var made = Domain.Source.Projects.SectionGroups.Duplicate(root, ids);
                return ($"Copied {made.Count} section{(made.Count == 1 ? "" : "s")}", made);
            }
            case "merge-section":
                Domain.Source.Projects.Organizer.MergeIntoPrevious(root, Get("id"));
                return ("Joined the section to the one before it", []);
            case "delete-chapter":
                Domain.Source.Projects.Organizer.DeleteEmptyChapter(root, Get("id"));
                return ("Deleted the empty chapter", []);
        }
        throw new Domain.Source.Projects.ProjectException($"There's no arranging action {Get("action")}.");
    }

    /// <summary>The check, and with <paramref name="fix"/> the same tidying `domainsrc check` does: IDs added, new blocks placed, aliases written out.</summary>
    object Tidy(bool fix)
    {
        var repo = Repo();
        var result = Checker.Check(repo);
        var done = new List<string>();
        if (fix)
        {
            lock (editor)
            {
                if (result.MissingIds.Count > 0) done.Add($"Added {IdWriter.AddMissing(repo, result.MissingIds)} missing ID(s).");
                if (result.Unplaced.Count > 0) done.Add($"Placed {SectionFiles.PlaceUnlisted(SourceRepo.Load(root))} block(s) that were in no section.");
                if (result.AliasUses.Count > 0) done.Add($"Wrote {Aliases.ExpandInFiles(SourceRepo.Load(root))} alias(es) out in full.");
                var openers = Checker.Check(SourceRepo.Load(root)).MissingDropWords;
                if (openers.Count > 0) done.Add($"Wrote {DropWordWriter.WriteIn(openers)} chapter opening(s) as {{dropword:...}}.");
            }
            result = Checker.Check(Repo());
        }
        var d = result.Diagnostics;
        return new
        {
            errors = d.Count(x => x.Severity == Severity.Error),
            warnings = d.Count(x => x.Severity == Severity.Warning),
            problems = d.Where(x => x.Severity != Severity.Info).Select(x => x.ToString()),
            tidy = new { ids = result.MissingIds.Count, unplaced = result.Unplaced.Count, aliases = result.AliasUses.Sum(u => u.Uses), dropwords = result.MissingDropWords.Count },
            done,
        };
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
            folders = Directory.Exists(Symbols.Dir(root))
                ? Directory.GetDirectories(Symbols.Dir(root)).Select(d => Path.GetFileName(d)).Order().ToList()
                : new List<string>(),
            styles = repo.Theme.Presets.Values.Where(p => p.Kind == PresetKinds.Inline && p.Name is not ("dropword" or "dropcap")).Select(p => p.Name),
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
