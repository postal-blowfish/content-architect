using System.Text;

namespace Domain.Source.Styling;

/// <summary>A change the editor refused, with a message for the writer.</summary>
public sealed class ThemeEditException(string message) : Exception(message);

/// <summary>
/// The format editor's operations on theme.yaml (and, for a preset rename, the passages that use it).
/// Each one validates first and then edits the files in place.
/// </summary>
public sealed class ThemeEditor(string root)
{
    public string ThemePath => Path.Combine(root, "theme.yaml");

    SourceRepo Load() => SourceRepo.Load(root);
    string Read() => File.ReadAllText(ThemePath);
    void Write(string text) => File.WriteAllText(ThemePath, text, new UTF8Encoding(false));

    // ---- Presets ------------------------------------------------------------------------

    public void CreatePreset(string name, string kind, string? copyFrom = null)
    {
        var theme = Load().Theme;
        CheckNewPresetName(theme, name);
        Dictionary<string, string> props;
        if (!string.IsNullOrEmpty(copyFrom))
        {
            if (!theme.Presets.TryGetValue(copyFrom, out var source))
                throw new ThemeEditException($"There's no preset named {copyFrom} to copy.");
            props = new Dictionary<string, string>(source.Props);
            if (props.GetValueOrDefault("kind") == PresetKinds.Inline)
                throw new ThemeEditException($"{copyFrom} is an inline preset the renderer draws itself; copy a container, paragraph or table preset.");
        }
        else
        {
            if (!PresetKinds.Creatable.Contains(kind))
                throw new ThemeEditException($"A new preset's kind must be {string.Join(", ", PresetKinds.Creatable)}.");
            props = StyleCatalog.DefaultsFor(kind);
        }
        // kind first, so the file reads the same way as the existing presets.
        var ordered = new Dictionary<string, string> { ["kind"] = props["kind"] };
        foreach (var (k, v) in props) ordered.TryAdd(k, v);
        Write(ThemeFile.AddItem(Read(), "presets", name, ordered));
    }

    /// <summary>Renames a preset and every place the text names it. Returns how many text places changed.</summary>
    public int RenamePreset(string from, string to)
    {
        var repo = Load();
        if (!repo.Theme.Presets.ContainsKey(from)) throw new ThemeEditException($"There's no preset named {from}.");
        if (Theme.BuiltInPresets.TryGetValue(from, out var why)) throw new ThemeEditException($"{from} can't be renamed: {why}");
        CheckNewPresetName(repo.Theme, to);
        Write(ThemeFile.RenameItem(Read(), "presets", from, to));
        return PresetUsage.RenameInText(repo, from, to);
    }

    public void DeletePreset(string name)
    {
        var theme = Load().Theme;
        if (!theme.Presets.ContainsKey(name)) throw new ThemeEditException($"There's no preset named {name}.");
        if (Theme.BuiltInPresets.TryGetValue(name, out var why)) throw new ThemeEditException($"{name} can't be deleted: {why}");
        Write(ThemeFile.RemoveItem(Read(), "presets", name));
    }

    static void CheckNewPresetName(Theme theme, string name)
    {
        if (!Theme.PresetName().IsMatch(name))
            throw new ThemeEditException("A preset name is lowercase letters, digits and hyphens, starting with a letter (like margin-note).");
        if (theme.Presets.ContainsKey(name))
            throw new ThemeEditException($"There's already a preset named {name}.");
        if (Theme.BuiltInPresets.ContainsKey(name))
            throw new ThemeEditException($"{name} is a built-in name.");
    }

    // ---- Fonts --------------------------------------------------------------------------

    public void CreateFont(string name, IReadOnlyDictionary<string, string> props)
    {
        var theme = Load().Theme;
        name = name.Trim();
        if (!Theme.FontName().IsMatch(name))
            throw new ThemeEditException("A font family name is letters, digits and spaces (like Source Serif 4).");
        if (theme.Fonts.ContainsKey(name)) throw new ThemeEditException($"There's already a font family named {name}.");
        var clean = props.Where(kv => !string.IsNullOrWhiteSpace(kv.Value)).ToDictionary(kv => kv.Key, kv => kv.Value.Trim());
        if (!clean.ContainsKey("regular")) throw new ThemeEditException("A font family needs at least its regular file.");
        clean.TryAdd("fallback", "serif");
        ValidateFontProps(clean);
        Write(ThemeFile.AddItem(Read(), "fonts", name, clean));
    }

    public void DeleteFont(string name)
    {
        var theme = Load().Theme;
        if (!theme.Fonts.ContainsKey(name)) throw new ThemeEditException($"There's no font family named {name}.");
        var users = FontUsers(theme, name);
        if (users.Count > 0)
            throw new ThemeEditException($"{name} is still used by {string.Join(", ", users)}. Give those another font first.");
        Write(ThemeFile.RemoveItem(Read(), "fonts", name));
    }

    /// <summary>The roles and presets that name a font family.</summary>
    public static List<string> FontUsers(Theme theme, string family) =>
        theme.Roles.Values.Where(r => r.Get("font") == family).Select(r => $"role {r.Name}")
            .Concat(theme.Presets.Values.Where(p => p.Get("font") == family).Select(p => $"preset {p.Name}"))
            .ToList();

    /// <summary>Font files under fonts/ the editor can offer, as paths relative to fonts/.</summary>
    public IEnumerable<string> FontFiles()
    {
        var dir = Path.Combine(root, "fonts");
        if (!Directory.Exists(dir)) return [];
        return Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories)
            .Where(f => StyleCatalog.FontExtensions.Contains(Path.GetExtension(f).ToLowerInvariant()))
            .Select(f => Path.GetRelativePath(dir, f).Replace('\\', '/'))
            .Order();
    }

    void ValidateFontProps(IReadOnlyDictionary<string, string> props)
    {
        var files = FontFiles().ToHashSet();
        foreach (var key in new[] { "regular", "italic", "bold", "bold_italic" })
            if (props.TryGetValue(key, out var file) && !files.Contains(file))
                throw new ThemeEditException($"{key}: {file} isn't a font file under fonts/.");
        if (props.TryGetValue("fallback", out var fb) && !StyleCatalog.Fallbacks.Contains(fb))
            throw new ThemeEditException($"fallback must be one of {string.Join(", ", StyleCatalog.Fallbacks)}.");
    }

    // ---- The palette ----------------------------------------------------------------------

    /// <summary>Adds a named color with its light and dark values.</summary>
    public void AddPaletteColor(string name, string light, string dark)
    {
        var theme = Load().Theme;
        name = name.Trim();
        if (!Palette.NameShape().IsMatch(name) || name is "transparent" or "inherit" or "initial" or "none" or "currentcolor")
            throw new ThemeEditException("A palette name is lowercase letters, digits and hyphens, starting with a letter (like parchment or ink-soft).");
        if (theme.Palette.ContainsKey(name)) throw new ThemeEditException($"The palette already has a color named {name}.");
        CheckColor(name, "light", light);
        CheckColor(name, "dark", dark);
        Write(ThemeFile.AddItem(Read(), "palette", name, new Dictionary<string, string> { ["light"] = light.Trim(), ["dark"] = dark.Trim() }));
    }

    /// <summary>Changes a named color's light or dark value (a null leaves it as it is).</summary>
    public void SetPaletteColor(string name, string? light, string? dark)
    {
        var theme = Load().Theme;
        if (!theme.Palette.ContainsKey(name)) throw new ThemeEditException($"The palette has no color named {name}.");
        var props = new Dictionary<string, string?>();
        if (light is not null) { CheckColor(name, "light", light); props["light"] = light.Trim(); }
        if (dark is not null) { CheckColor(name, "dark", dark); props["dark"] = dark.Trim(); }
        if (props.Count > 0) Write(ThemeFile.SetProps(Read(), "palette", name, props));
    }

    /// <summary>Renames a named color and every preset that uses it. Returns how many preset properties changed.</summary>
    public int RenamePaletteColor(string from, string to)
    {
        var repo = Load();
        var theme = repo.Theme;
        to = to.Trim();
        if (!theme.Palette.ContainsKey(from)) throw new ThemeEditException($"The palette has no color named {from}.");
        if (!Palette.NameShape().IsMatch(to) || to is "transparent" or "inherit" or "initial" or "none" or "currentcolor")
            throw new ThemeEditException("A palette name is lowercase letters, digits and hyphens, starting with a letter.");
        if (theme.Palette.ContainsKey(to)) throw new ThemeEditException($"The palette already has a color named {to}.");
        if (FormatUsers(repo, from) is { Count: > 0 } formats)
            throw new ThemeEditException($"{from} is set in the format of {string.Join(", ", formats)}; change those first, then rename it.");
        var text = ThemeFile.RenameItem(Read(), "palette", from, to);
        int changed = 0;
        foreach (var p in theme.Presets.Values)
        {
            var edits = new Dictionary<string, string?>();
            foreach (var (k, v) in p.Props.Where(kv => Palette.ColorKeys.ContainsKey(kv.Key)))
            {
                var parts = v.Split(' ');
                if (!parts.Contains(from)) continue;
                edits[k] = string.Join(' ', parts.Select(x => x == from ? to : x));
            }
            if (edits.Count == 0) continue;
            text = ThemeFile.SetProps(text, "presets", p.Name, edits);
            changed += edits.Count;
        }
        Write(text);
        return changed;
    }

    /// <summary>Takes a named color out of the palette, once nothing uses it.</summary>
    public void DeletePaletteColor(string name)
    {
        var repo = Load();
        if (!repo.Theme.Palette.ContainsKey(name)) throw new ThemeEditException($"The palette has no color named {name}.");
        var users = PaletteUsers(repo.Theme, name).Concat(FormatUsers(repo, name)).ToList();
        if (users.Count > 0) throw new ThemeEditException($"{name} is still used by {string.Join(", ", users)}. Give those another color first.");
        Write(ThemeFile.RemoveItem(Read(), "palette", name));
    }

    /// <summary>The presets that use a palette color, as "preset sidebar".</summary>
    public static List<string> PaletteUsers(Theme theme, string name) =>
        theme.Presets.Values.Where(p => p.Props.Any(kv => Palette.ColorKeys.ContainsKey(kv.Key) && Palette.Names(kv.Value).Contains(name)))
            .Select(p => $"preset {p.Name}").ToList();

    /// <summary>The chapters, sections and sidebars whose own format uses a palette color.</summary>
    static List<string> FormatUsers(SourceRepo repo, string name)
    {
        var found = new List<string>();
        bool Uses(Dictionary<string, string> f) => f.Values.Any(v => Palette.Names(v).Contains(name));
        if (Uses(repo.Book.Format)) found.Add("the publication");
        foreach (var c in repo.Book.Chapters)
        {
            if (Uses(c.Format)) found.Add(c.Title);
            found.AddRange(c.Passages.Where(p => Uses(p.Format)).Select(p => p.Name));
            found.AddRange(c.Sidebars.Where(s => Uses(s.Format)).Select(s => s.Name));
        }
        return found;
    }

    /// <summary>The colors presets write out by hand, and the dark scheme's swaps: what <see cref="MoveColorsIntoPalette"/> would move.</summary>
    public static List<string> LooseColors(Theme theme)
    {
        var found = new List<string>();
        void Add(string hex)
        {
            var h = hex.Trim().ToLowerInvariant();
            if (h.Length == 9) h = h[..7];
            if (Palette.HexColor().IsMatch(h) && h.Length == 7 && !found.Contains(h) && !theme.Palette.Values.Any(p => string.Equals(p.GetValueOrDefault("light"), h, StringComparison.OrdinalIgnoreCase)))
                found.Add(h);
        }
        foreach (var from in theme.Schemes.GetValueOrDefault("dark")?.Keys ?? Enumerable.Empty<string>()) Add(from);
        foreach (var p in theme.Presets.Values)
            foreach (var (k, v) in p.Props.Where(kv => Palette.ColorKeys.ContainsKey(kv.Key) && Palette.HexColor().IsMatch(kv.Value.Trim())))
                Add(v);
        return found;
    }

    /// <summary>
    /// Moves the theme's colors into the palette (Matt, 2026-12-26: "move the current color scheme
    /// into presets"): each color the dark scheme swaps, and each color a preset writes out, becomes
    /// a named palette color with its light value and its dark one (the scheme's, or one suggested
    /// the way the dark window would), and every preset that wrote it names it instead. A color at
    /// an opacity (#f4edda99) becomes the name at that opacity (parchment 60%). The moved swaps leave
    /// the scheme. Returns how many colors moved and how many preset properties now name them.
    /// </summary>
    public (int Colors, int Properties) MoveColorsIntoPalette()
    {
        var theme = Load().Theme;
        var text = Read();
        var comments = ThemeFile.PropComments(text, "schemes", "dark");
        var swaps = theme.Schemes.GetValueOrDefault("dark") ?? new();
        var names = new Dictionary<string, string>();   // light hex -> palette name
        foreach (var (name, p) in theme.Palette)
            if (p.GetValueOrDefault("light") is { } l && Palette.HexColor().IsMatch(l)) names.TryAdd(l.ToLowerInvariant(), name);

        string Free(string wanted)
        {
            wanted = System.Text.RegularExpressions.Regex.Replace(wanted.ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-');
            if (wanted.Length == 0 || !char.IsLetter(wanted[0])) wanted = "color-" + wanted;
            var name = wanted;
            for (int n = 2; theme.Palette.ContainsKey(name) || names.ContainsValue(name) || name is "transparent" or "none"; n++) name = $"{wanted}-{n}";
            return name;
        }
        // "dark text in presets and the tooltip" -> dark-text; "sidebar and roll button" -> sidebar.
        static string FromComment(string c)
        {
            var words = c.Split(' ', StringSplitOptions.RemoveEmptyEntries).TakeWhile(w => w is not ("in" or "and" or "for" or "of" or "on")).Take(2);
            return string.Join("-", words);
        }
        string? FirstUser(string hex, out string use)
        {
            use = "surface";
            foreach (var p in theme.Presets.Values)
                foreach (var (k, v) in p.Props)
                    if (Palette.ColorKeys.TryGetValue(k, out var u) && v.Trim().ToLowerInvariant().StartsWith(hex))
                    { use = u; return $"{p.Name}-{(u == "surface" ? "fill" : u)}"; }
            return null;
        }

        int moved = 0;
        foreach (var hex in LooseColors(theme))
        {
            var key = swaps.Keys.FirstOrDefault(k => string.Equals(k, hex, StringComparison.OrdinalIgnoreCase));
            var user = FirstUser(hex, out var use);
            var name = Free(key is not null && comments.TryGetValue(key, out var c) && FromComment(c).Length > 0 ? FromComment(c) : user ?? "color");
            var dark = key is not null && Palette.HexColor().IsMatch(swaps[key].Trim()) ? swaps[key].Trim() : ColorMath.ToDark(hex, use);
            text = ThemeFile.AddItem(text, "palette", name, new Dictionary<string, string> { ["light"] = hex, ["dark"] = dark });
            names[hex] = name;
            if (key is not null) text = ThemeFile.RemoveQuotedProp(text, "schemes", "dark", key);
            moved++;
        }

        int props = 0;
        foreach (var p in theme.Presets.Values)
        {
            var edits = new Dictionary<string, string?>();
            foreach (var (k, v) in p.Props.Where(kv => Palette.ColorKeys.ContainsKey(kv.Key)))
            {
                var h = v.Trim().ToLowerInvariant();
                if (!Palette.HexColor().IsMatch(h) || h.Length < 7 || !names.TryGetValue(h[..7], out var name)) continue;
                var pct = h.Length == 9 ? (int)Math.Round(Convert.ToInt32(h[7..], 16) / 255.0 * 100) : 100;
                edits[k] = pct < 100 ? $"{name} {pct}%" : name;
            }
            if (edits.Count == 0) continue;
            text = ThemeFile.SetProps(text, "presets", p.Name, edits);
            props += edits.Count;
        }
        // A dark scheme with nothing left to swap goes; the palette carries the dark colors now.
        if (swaps.Count > 0 && swaps.Keys.All(k => names.ContainsKey(k.ToLowerInvariant())))
            text = ThemeFile.RemoveItem(text, "schemes", "dark");
        if (theme.Palette.Count == 0 && moved > 0)
            text = text.Replace("\npalette:", "\n" + PaletteComment + "palette:");
        Write(text);
        return (moved, props);
    }

    const string PaletteComment =
        "# The palette: every color the presets use, named once, with its light value and its dark one.\n" +
        "# A preset names a color (background: parchment) or names it at an opacity (background: parchment 85%).\n" +
        "# The dark reading theme uses each color's dark value. Edit them in the Write tab's Palette panel.\n";

    static void CheckColor(string name, string which, string value)
    {
        if (!Palette.HexColor().IsMatch(value.Trim()))
            throw new ThemeEditException($"{name}'s {which} color is a color like #f4edda (or #f4edda80 with an opacity).");
    }

    // ---- Property edits -----------------------------------------------------------------

    /// <summary>Writes unsaved property edits into theme.yaml, line by line.</summary>
    public void Save(ThemeDrafts drafts)
    {
        var theme = Load().Theme;
        var text = Read();
        foreach (var (section, item, props) in drafts.All())
        {
            if (props.Count == 0) continue;
            bool exists = section switch
            {
                "presets" => theme.Presets.ContainsKey(item),
                "roles" => theme.Roles.ContainsKey(item),
                _ => theme.Fonts.ContainsKey(item),
            };
            if (!exists) throw new ThemeEditException($"There's no {section} entry named {item}; it may have been renamed or deleted.");
            if (props.ContainsKey("kind")) throw new ThemeEditException("A preset's kind can't be changed; create a new preset instead.");
            foreach (var spec in StyleCatalog.For(section).Where(s => s.Required))
                if (props.TryGetValue(spec.Key, out var v) && string.IsNullOrWhiteSpace(v))
                    throw new ThemeEditException($"{item}.{spec.Key} can't be empty or removed.");
            foreach (var (k, v) in props)
                if (v is not null && !Theme.IsSafeValue(v))
                    throw new ThemeEditException($"{item}.{k} holds a character a style can't take (; {{ }} < > quotes or backslashes).");
            if (section == "fonts")
                ValidateFontProps(props.Where(kv => kv.Value is not null).ToDictionary(kv => kv.Key, kv => kv.Value!));
            text = ThemeFile.SetProps(text, section, item, props);
        }
        Write(text);
    }
}
