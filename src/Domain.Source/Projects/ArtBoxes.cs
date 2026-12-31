using Domain.Source.Prose;
using Domain.Source.Rendering;
using Domain.Source.Styling;

namespace Domain.Source.Projects;

public sealed class ArtBoxException(string message) : InvalidOperationException(message);

/// <summary>An art box's picture as the editor's Art panel shows it.</summary>
/// <param name="Picture">The box's picture (a path in the book), or null when it isn't an art box yet.</param>
/// <param name="Exists">Whether that picture is in the book yet (a placeholder stands in until it is).</param>
/// <param name="Suggested">Where a new picture for this box goes when it has none: art/ and the box's place in the book.</param>
/// <param name="Pictures">Every picture in the book's art/ folder, to pick one from.</param>
public sealed record ArtInfo(string Id, string? Picture, bool Exists, string Suggested, IReadOnlyList<string> Pictures);

/// <summary>
/// The pictures of art boxes (Matt, 2026-12-31): kept in the book's own art/ folder, as files beside
/// its text, never written into it. A new picture for a box goes where its art setting says, or,
/// for a box that has none yet, under art/ by its chapter and its own name.
/// </summary>
public static class ArtBoxes
{
    /// <summary>The largest picture taken, in bytes: a full page of art at print resolution.</summary>
    public const int MaxBytes = 40 * 1024 * 1024;

    public const string Folder = "art";

    public static ArtInfo Describe(SourceRepo repo, string id)
    {
        var (format, suggested) = Find(repo, id);
        var picture = Art.Of(format);
        return new ArtInfo(id, picture, picture is not null && File.Exists(Path.Combine(repo.Root, picture)), suggested, Pictures(repo.Root));
    }

    /// <summary>Every picture under the book's art/ folder (not its letter art), as paths in the book.</summary>
    public static List<string> Pictures(string root)
    {
        var dir = Path.Combine(root, Folder);
        if (!Directory.Exists(dir)) return [];
        return Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories)
            .Select(f => Path.GetRelativePath(root, f).Replace('\\', '/'))
            .Where(f => Formats.IsArtPath(f) && !f.StartsWith(Openings.LetterFolder + "/", StringComparison.Ordinal))
            .Order(StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>
    /// Puts a picture in the book for a box and sets the box to show it: at the box's picture's place
    /// (with the new file's own kind), or at the suggested place when the box has none. Returns its path.
    /// </summary>
    public static string Upload(string root, string id, string fileName, byte[] bytes)
    {
        var repo = SourceRepo.Load(root);
        var (format, suggested) = Find(repo, id);
        var ext = Path.GetExtension(fileName ?? "").ToLowerInvariant();
        if (!Formats.ArtExtensions.Contains(ext))
            throw new ArtBoxException($"A picture is one of {string.Join(", ", Formats.ArtExtensions)}; {fileName} isn't.");
        if (bytes.Length == 0) throw new ArtBoxException($"{fileName} is empty.");
        if (bytes.Length > MaxBytes) throw new ArtBoxException($"{fileName} is {bytes.Length / (1024 * 1024)} MB; a picture can be up to {MaxBytes / (1024 * 1024)} MB.");
        if (ext == ".svg" && OpeningArtEditor.SvgProblem(bytes) is { } problem) throw new ArtBoxException($"{fileName} can't be used: {problem}.");
        var at = Art.Of(format) ?? suggested;
        var rel = at[..^Path.GetExtension(at).Length] + ext;
        var path = Path.GetFullPath(Path.Combine(root, rel));
        if (!path.StartsWith(Path.GetFullPath(root), StringComparison.Ordinal)) throw new ArtBoxException($"{rel} isn't inside the book.");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, bytes);
        if (Art.Of(format) != rel) Properties.Set(root, id, "art", rel);
        return rel;
    }

    /// <summary>A box's format and where its new picture would go, for a chapter (a laid-out page), a section or a sidebar.</summary>
    static (IReadOnlyDictionary<string, string> Format, string Suggested) Find(SourceRepo repo, string id)
    {
        foreach (var c in repo.Book.All)
        {
            var folder = Slug(c.Id.Split('.').Last());
            if (c.Id == id) return (c.Format, $"{Folder}/{folder}.png");
            foreach (var p in c.Passages.Where(p => p.Id == id))
                return (p.Format, $"{Folder}/{folder}/{Slug(Path.GetFileNameWithoutExtension(p.SectionFile ?? p.Id))}.png");
            foreach (var sb in c.Sidebars.Where(s => s.Id == id))
                return (sb.Format, $"{Folder}/{folder}/{Slug(Path.GetFileNameWithoutExtension(sb.File))}.png");
        }
        throw new ArtBoxException($"There's no page, section or sidebar with the ID {id} to put art in.");
    }

    static string Slug(string s)
    {
        var slug = ProjectMaker.Slug(s);
        return slug.Length > 0 ? slug : "art";
    }
}
