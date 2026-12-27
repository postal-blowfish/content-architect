using System.Text;
using System.Text.RegularExpressions;
using Domain.Source.Checking;
using Domain.Source.Prose;

namespace Domain.Source.Projects;

public sealed class ProjectException(string message) : InvalidOperationException(message);

/// <summary>
/// Makes a new, blank project in a folder: the theme and fonts of the project it's made from (so
/// it starts with the same look), the term schema for glossary symbols, and one chapter with one
/// section and a paragraph to start writing in. Rules, symbols and more presets come in with Import.
/// </summary>
public static partial class ProjectMaker
{
    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex NotSlug();

    /// <summary>"The Lost Mines" -> "the-lost-mines"; empty names become "untitled".</summary>
    public static string Slug(string name)
    {
        var s = NotSlug().Replace(name.Trim().ToLowerInvariant(), "-").Trim('-');
        return s.Length == 0 ? "untitled" : s.Length > 40 ? s[..40].TrimEnd('-') : s;
    }

    static void Write(string path, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text, new UTF8Encoding(false));
    }

    /// <summary>Makes the project and returns its folder, made absolute.</summary>
    /// <param name="template">The project whose theme, fonts and term schema the new one starts with.</param>
    public static string Create(string folder, string title, string template)
    {
        if (string.IsNullOrWhiteSpace(folder)) throw new ProjectException("Give the new project a folder.");
        var root = Path.GetFullPath(folder.Trim().Trim('"'));
        if (File.Exists(root)) throw new ProjectException($"{root} is a file, not a folder.");
        if (Directory.Exists(root) && Directory.EnumerateFileSystemEntries(root).Any())
            throw new ProjectException($"{root} already has files in it. Pick an empty folder, or a new one.");
        title = string.IsNullOrWhiteSpace(title) ? Path.GetFileName(root.TrimEnd(Path.DirectorySeparatorChar)) : title.Trim();
        var slug = Slug(title);
        Directory.CreateDirectory(root);

        File.Copy(Path.Combine(template, "theme.yaml"), Path.Combine(root, "theme.yaml"));
        CopyDir(Path.Combine(template, "fonts"), Path.Combine(root, "fonts"));
        var term = Path.Combine(Paths.Ruleset(template), "schemas", "term.yaml");   // the open book's ruleset holds it
        Directory.CreateDirectory(Path.Combine(root, "schemas"));
        if (File.Exists(term)) File.Copy(term, Path.Combine(root, "schemas", "term.yaml"));
        Directory.CreateDirectory(Path.Combine(root, "data"));
        Directory.CreateDirectory(Path.Combine(root, "symbols"));
        Write(Path.Combine(root, ".gitignore"), "# Built pages and the editor's build\nout/\n");

        Write(Path.Combine(root, "text", "publication.yaml"),
            "# The publication: its title and chapter order. Each entry is a folder under text/.\n" +
            $"id: book.{slug}\ntitle: {SectionFiles.Scalar(title)}\nchapters:\n  - ch01-first-chapter\n");
        NewChapterFiles(root, "ch01-first-chapter", "chapter.first-chapter", 1, "First Chapter", "opening", "Opening", "sec.first-chapter.opening");
        // Its first chapter starts with an opener, as every new chapter does.
        ChapterOpeners.Add(root, "chapter.first-chapter");
        return root;
    }

    /// <summary>A chapter folder with its chapter.yaml, paragraphs.txt and one section with a header and a paragraph.</summary>
    internal static void NewChapterFiles(string root, string folder, string id, int? number, string title, string sectionStem, string sectionName, string headerId)
    {
        var dir = Path.Combine(root, "text", folder);
        Write(Path.Combine(dir, "chapter.yaml"),
            $"id: {id}\n" + (number is { } n ? $"number: {n}\n" : "") + $"title: {SectionFiles.Scalar(title)}\nsections:\n  - {sectionStem}\n");
        var used = new HashSet<string>();
        var para = IdWriter.RandomId(used, Random.Shared);
        Write(Path.Combine(dir, BookLoader.ParagraphsFile),
            $"<!-- Section: {sectionName} -->\n## {sectionName} ^{headerId}\n\nStart writing here. ^{para}\n");
        Write(Path.Combine(dir, "sections", sectionStem + ".section"),
            SectionFiles.Write($"Section of chapter {title}: its blocks in reading order, by ID.\nThe text is in ../paragraphs.txt.",
                               [("id", $"passage.{id.Split('.').Last()}.{sectionStem}"), ("name", sectionName)], [headerId, para]));
    }

    internal static void CopyDir(string from, string to)
    {
        if (!Directory.Exists(from)) return;
        Directory.CreateDirectory(to);
        foreach (var f in Directory.GetFiles(from)) File.Copy(f, Path.Combine(to, Path.GetFileName(f)), overwrite: false);
        foreach (var d in Directory.GetDirectories(from)) CopyDir(d, Path.Combine(to, Path.GetFileName(d)));
    }
}
