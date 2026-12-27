using Domain.Source.Checking;
using Domain.Source.Prose;
using Domain.Source.Styling;

namespace Domain.Source.Projects;

/// <summary>
/// Chapter openers (Matt, 2026-12-27): "a special section starting each chapter that contains the
/// front matter", less than a page, where art or the title in its own formatting can go. It's a
/// section like any other, marked with <c>opener: true</c> and listed first, so it's written and
/// formatted the same way; the renderer draws it across the page, above the chapter's columns, in
/// place of the chapter's plain title. Its first paragraph is the chapter's title as a data token,
/// <c>[title] {chapter.title}</c>, so renaming the chapter changes it too. A chapter without one
/// draws its title as before.
/// </summary>
public static class ChapterOpeners
{
    public const string Stem = "opener";
    public const string Name = "Opener";
    /// <summary>The opener's first paragraph: the chapter's title, kept in step with it, in the title preset.</summary>
    public const string TitleMarkup = "[title] {chapter.title}";

    /// <summary>Whether a section is its chapter's opener.</summary>
    public static bool IsOpener(Passage p) => p.FrontMatter.Str("opener") is { } v && v.Trim().ToLowerInvariant() is "true" or "yes";

    /// <summary>The chapter's opener, when its first section is one.</summary>
    public static Passage? Of(Chapter chapter) => chapter.Passages.FirstOrDefault() is { } first && IsOpener(first) ? first : null;

    /// <summary>Chapters that can have an opener: every chapter written in sections (appendices too), not the drawn pages.</summary>
    static bool Takes(Chapter c) => c.Kind == PageKinds.Chapter && c.UsesSections;

    /// <summary>Gives every chapter that lacks one an opener. Returns the chapters' titles.</summary>
    public static List<string> AddMissing(string root)
    {
        var added = new List<string>();
        foreach (var chapter in SourceRepo.Load(root).Book.All.Where(c => Takes(c) && Of(c) is null))
        {
            Add(root, chapter.Id);
            added.Add(chapter.DisplayTitle);
        }
        return added;
    }

    /// <summary>Adds an opener at the start of a chapter. Returns its section's ID.</summary>
    public static string Add(string root, string chapterId)
    {
        var repo = SourceRepo.Load(root);
        var chapter = repo.Book.All.FirstOrDefault(c => c.Id == chapterId) ?? throw new ProjectException($"There's no chapter {chapterId}.");
        if (!Takes(chapter)) throw new ProjectException($"{chapter.Title} isn't a chapter written in sections, so it has no opener.");
        if (Of(chapter) is { } existing) return existing.Id;
        EnsureTitlePreset(root, repo.Theme);

        var used = new SourceIndex(repo).AllIds();
        var cslug = chapter.Id.Split('.').Last();
        var dir = Path.Combine(root, "text", chapter.Folder, "sections");
        var stem = Stem;
        for (int n = 2; File.Exists(Path.Combine(dir, stem + ".section")); n++) stem = $"{Stem}-{n}";
        var id = $"passage.{cslug}.{Stem}";
        for (int n = 2; used.Contains(id); n++) id = $"passage.{cslug}.{Stem}-{n}";
        var para = IdWriter.RandomId(used, Random.Shared);

        // The title goes first in the chapter's text, so the file stays in reading order.
        var paraPath = Path.Combine(root, chapter.ParagraphsFile!);
        var text = File.Exists(paraPath) ? File.ReadAllText(paraPath).Replace("\r\n", "\n") : "";
        File.WriteAllText(paraPath, $"<!-- Section: {Name} -->\n{TitleMarkup} ^{para}\n\n" + text, new System.Text.UTF8Encoding(false));
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, stem + ".section"),
            SectionFiles.Write($"The opener of chapter {(chapter.Number is { } num ? $"{num}, " : "")}{chapter.Title}: drawn across the page above its columns,\n" +
                               "with the chapter's title as a data token. Art can go here too. The text is in ../paragraphs.txt.",
                               [("id", id), ("name", Name), ("opener", "true")], [para]),
            new System.Text.UTF8Encoding(false));
        YamlLines.InsertInList(Path.Combine(root, chapter.File), "sections", stem, null);
        return id;
    }

    /// <summary>The title preset the opener's title is set in, added when the theme has none (as the title page has it).</summary>
    static void EnsureTitlePreset(string root, Theme theme)
    {
        if (theme.Presets.ContainsKey("title")) return;
        var path = Path.Combine(root, "theme.yaml");
        File.WriteAllText(path, ThemeFile.AddItem(File.ReadAllText(path), "presets", "title", new Dictionary<string, string>
        {
            ["kind"] = PresetKinds.Paragraph, ["role"] = "title", ["size"] = "3.6rem", ["font_weight"] = "700", ["text_align"] = "center",
        }), new System.Text.UTF8Encoding(false));
    }
}
