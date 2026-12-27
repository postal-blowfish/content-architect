using System.Text.RegularExpressions;
using Domain.Source.Checking;
using Domain.Source.Rendering;
using Domain.Source.Styling;

namespace Domain.Source.Tests;

/// <summary>Defining the theme from the format editor: presets, roles and fonts, saved in place.</summary>
public class ThemeEditingTests
{
    const string Yaml = """
        # header comment
        roles:
          body:
            font: Serif   # the body font
            screen: 1rem

        # presets comment
        presets:
          sidebar:
            kind: container
            background: "#f4edda"   # paper
          callout:
            kind: paragraph
        """;

    /// <summary>The comment text of each line that has one (values like "#f4edda" aren't comments).</summary>
    static string[] CommentLines(string s) =>
        s.Split('\n').Select(l => Regex.Match(l, @"(?:^|\s)(#\s.*|#$)").Groups[1].Value.TrimEnd()).Where(c => c.Length > 0).ToArray();

    [Fact]
    public void Add_rename_remove_items_and_properties_keep_comments()
    {
        var y = ThemeFile.AddItem(Yaml, "presets", "margin-note", new Dictionary<string, string> { ["kind"] = "container", ["color"] = "#123456" });
        y = ThemeFile.RenameItem(y, "presets", "sidebar", "aside");
        y = ThemeFile.SetProps(y, "presets", "aside", new Dictionary<string, string?> { ["background"] = "#ffffff", ["width"] = "12rem" });
        y = ThemeFile.SetProps(y, "roles", "body", new Dictionary<string, string?> { ["screen"] = null, ["font"] = "Sans" });
        y = ThemeFile.RemoveItem(y, "presets", "callout");
        y = ThemeFile.AddItem(y, "fonts", "Sans", new Dictionary<string, string> { ["regular"] = "Sans/Sans.ttf" });

        Assert.Equal(CommentLines(Yaml), CommentLines(y));
        var map = Domain.Source.Yaml.LoadMap(y);
        var presets = map.Map("presets")!;
        Assert.Equal(["aside", "margin-note"], presets.Keys);
        Assert.Equal("#ffffff", presets.Map("aside")!.Str("background"));
        Assert.Equal("12rem", presets.Map("aside")!.Str("width"));
        Assert.Equal("#123456", presets.Map("margin-note")!.Str("color"));
        Assert.Equal("Sans", map.Map("roles")!.Map("body")!.Str("font"));
        Assert.False(map.Map("roles")!.Map("body")!.ContainsKey("screen"));
        Assert.Equal("Sans/Sans.ttf", map.Map("fonts")!.Map("Sans")!.Str("regular"));
        Assert.Contains("    font: Sans   # the body font", y);
        Assert.Contains("    background: \"#ffffff\"   # paper", y);
    }

    [Fact]
    public void New_preset_is_written_and_can_be_drawn_before_text_uses_it()
    {
        var root = TestRepo.Copy();
        new ThemeEditor(root).CreatePreset("flavor", PresetKinds.Container, copyFrom: "sidebar");
        var repo = SourceRepo.Load(root);
        Assert.Equal("margin", repo.Theme.Presets["flavor"].Get("placement"));
        Assert.Contains("# kind says where a preset may be used", File.ReadAllText(Path.Combine(root, "theme.yaml")));
        Assert.Contains("class=\"box preset-flavor placement-margin\"", HtmlRenderer.RenderSample(repo, "flavor"));
        Assert.DoesNotContain(Checker.Check(repo).Diagnostics, TestRepo.IsNew);

        Assert.Throws<ThemeEditException>(() => new ThemeEditor(root).CreatePreset("flavor", PresetKinds.Container));
        Assert.Throws<ThemeEditException>(() => new ThemeEditor(root).CreatePreset("Bad Name", PresetKinds.Container));
    }

    [Fact]
    public void Renaming_a_preset_updates_the_text_that_uses_it()
    {
        var root = TestRepo.Copy();
        var changed = new ThemeEditor(root).RenamePreset("sidebar", "margin-note");
        Assert.Equal(6, changed);   // 5 in the bs3 chapters, 1 in the Marshall chapter
        var repo = SourceRepo.Load(root);
        Assert.DoesNotContain(Checker.Check(repo).Diagnostics, TestRepo.IsNew);
        Assert.Equal(6, Regex.Matches(HtmlRenderer.RenderPage(repo), "class=\"box preset-margin-note ").Count);
        // Sidebars name their preset in their sidebar file.
        Assert.Contains("preset: margin-note\n", File.ReadAllText(Path.Combine(root, "text", "ch02-essence", "sidebars", "tides-sidebar.sidebar")));

        new ThemeEditor(root).RenamePreset("callout", "key-rule");
        Assert.Contains("[key-rule] Roll a d12", File.ReadAllText(Path.Combine(root, "text", "ch02-essence", "paragraphs.txt")));
        Assert.Throws<ThemeEditException>(() => new ThemeEditor(root).RenamePreset("dropword", "opener"));
    }

    [Fact]
    public void Deleting_a_used_preset_leaves_check_errors_where_text_used_it()
    {
        var root = TestRepo.Copy();
        Assert.Equal(2, PresetUsage.Find(SourceRepo.Load(root), "callout").Count());   // bs3 and the Marshall chapter
        new ThemeEditor(root).DeletePreset("callout");
        var diags = Checker.Check(SourceRepo.Load(root)).Diagnostics;
        var errors = diags.Where(d => d.Severity == Severity.Error).ToList();
        Assert.Equal(2, errors.Count);
        Assert.All(errors, e => Assert.Contains("[callout]", e.Message));
        Assert.Throws<ThemeEditException>(() => new ThemeEditor(root).DeletePreset("cell"));
    }

    [Fact]
    public void Fonts_are_defined_in_the_theme_and_swappable_without_code()
    {
        var root = TestRepo.Copy();
        var editor = new ThemeEditor(root);
        // A "new" family that reuses a file already in fonts/ (one the theme names, with a plain
        // file name), standing in for one dropped in later.
        var file = SourceRepo.Load(root).Theme.Fonts.Values.Select(f => f.Get("regular")).OfType<string>()
            .First(f => Regex.IsMatch(f, @"^[A-Za-z0-9_-]+/[A-Za-z0-9_.-]+\.(ttf|otf|woff2?)$"));
        var folder = file[..file.IndexOf('/')];
        editor.CreateFont("Display Face", new Dictionary<string, string>
        {
            ["regular"] = file, ["weights"] = "400 900", ["fallback"] = "serif",
        });
        editor.Save(new ThemeDrafts
        {
            Roles = { ["body"] = new() { ["font"] = "Display Face", ["screen"] = "1.3rem" } },
            Presets = { ["sidebar"] = new() { ["font"] = "Source Serif 4", ["font_style"] = null } },
        });

        var repo = SourceRepo.Load(root);
        Assert.DoesNotContain(Checker.Check(repo).Diagnostics, TestRepo.IsNew);
        var css = ThemeCss.Generate(repo.Theme);
        Assert.Contains($"@font-face {{ font-family: 'Display Face'; src: url('fonts/{file}')", css);
        Assert.Contains("--role-body-font: 'Display Face', serif;", css);
        Assert.Contains("--role-body-size: 1.3rem;", css);
        Assert.Matches(@"\.preset-sidebar \{[^}]*font-family: 'Source Serif 4', serif", css);
        Assert.DoesNotMatch(@"\.preset-sidebar \{[^}]*font-style", css);

        Assert.Throws<ThemeEditException>(() => editor.DeleteFont("Display Face"));      // role body uses it
        Assert.Throws<ThemeEditException>(() => editor.CreateFont("Ghost", new Dictionary<string, string> { ["regular"] = "nope.ttf" }));

        var outDir = Path.Combine(root, "out");
        SiteBuilder.Build(repo, outDir);
        Assert.True(File.Exists(Path.Combine(outDir, "fonts", file)));
        Assert.True(File.Exists(Path.Combine(outDir, "fonts", folder, "OFL.txt")));
    }

    [Fact]
    public void Font_file_names_are_escaped_in_font_face_urls()
    {
        var css = ThemeCss.Generate(SourceRepo.Load(TestRepo.SampleRoot).Theme, "/fonts/");
        Assert.Contains("url('/fonts/SourceSerif4/SourceSerif4-VariableFont_opsz%2Cwght.ttf')", css);
    }

    [Fact]
    public void Check_reports_theme_mistakes()
    {
        var root = TestRepo.Copy();
        var path = Path.Combine(root, "theme.yaml");
        var y = File.ReadAllText(path);
        y = ThemeFile.SetProps(y, "presets", "sidebar", new Dictionary<string, string?> { ["shaddow"] = "1px", ["font"] = "Comic" });
        y = ThemeFile.SetProps(y, "roles", "table", new Dictionary<string, string?> { ["font"] = "Missing Sans" });
        File.WriteAllText(path, y);
        var diags = Checker.Check(SourceRepo.Load(root)).Diagnostics;
        Assert.Contains(diags, d => d.Severity == Severity.Warning && d.Message.Contains("shaddow"));
        Assert.Contains(diags, d => d.Severity == Severity.Error && d.Message.Contains("font Comic"));
        Assert.Contains(diags, d => d.Severity == Severity.Error && d.Message.Contains("Missing Sans"));
    }

    [Fact]
    public void Saving_refuses_unsafe_values_and_removing_required_properties()
    {
        var root = TestRepo.Copy();
        var editor = new ThemeEditor(root);
        var before = File.ReadAllText(Path.Combine(root, "theme.yaml"));
        Assert.Throws<ThemeEditException>(() => editor.Save(new ThemeDrafts { Presets = { ["sidebar"] = new() { ["color"] = "red;}body{" } } }));
        Assert.Throws<ThemeEditException>(() => editor.Save(new ThemeDrafts { Roles = { ["body"] = new() { ["font"] = null } } }));
        Assert.Throws<ThemeEditException>(() => editor.Save(new ThemeDrafts { Presets = { ["nope"] = new() { ["color"] = "red" } } }));
        Assert.Equal(before, File.ReadAllText(Path.Combine(root, "theme.yaml")));
    }
}
