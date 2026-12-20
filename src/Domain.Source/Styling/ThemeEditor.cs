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
