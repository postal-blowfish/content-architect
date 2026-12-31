using System.Xml;
using System.Xml.Linq;
using Domain.Source.Prose;
using Domain.Source.Rendering;
using Domain.Source.Styling;

namespace Domain.Source.Projects;

public sealed class OpeningArtException(string message) : InvalidOperationException(message);

/// <summary>One letter of the book's letter art: its picture (or none yet) and the chapters that open with it.</summary>
public sealed record LetterSlot(string Slot, string Letter, string? File, IReadOnlyList<string> Chapters);

/// <summary>One chapter's word art: the word it opens with and its picture, if it has one.</summary>
public sealed record WordSlot(string Slot, string ChapterId, string Chapter, string? Word, string? File);

/// <summary>Every opening art slot of the book, and how the book opens, for the editor's Opening art panel.</summary>
public sealed record OpeningArtSlots(string Wide, string Small, string LetterFolder, IReadOnlyList<LetterSlot> Letters, IReadOnlyList<WordSlot> Words);

/// <summary>
/// Puts pictures in the places chapter openings look for them (Matt, 2026-12-27): a letter's picture
/// in the book's letter folder (art/letters/i.png), a chapter's word picture in its own folder
/// (text/ch01-branching/dropword.png). A slot holds one picture: adding one replaces whatever was
/// there, in any of the picture kinds. The bake draws them into the page, so the built book shows
/// what the preview does.
/// </summary>
public static class OpeningArtEditor
{
    /// <summary>The largest picture taken, in bytes: an opening is drawn a few lines tall.</summary>
    public const int MaxBytes = 8 * 1024 * 1024;

    public static OpeningArtSlots Slots(SourceRepo repo)
    {
        var (wide, small) = Openings.Of(new Dictionary<string, string>(), repo.Book.Format);
        var words = new List<WordSlot>();
        var byLetter = new Dictionary<string, List<string>>();
        var openers = HtmlRenderer.Openers(repo.Book).ToDictionary(o => o.Passage.Chapter!.Id, o => HtmlRenderer.OpenerWord(o.Paragraph));
        foreach (var chapter in repo.Book.Chapters)
        {
            var word = openers.GetValueOrDefault(chapter.Id);
            if (word is null && chapter.Passages.SelectMany(p => p.Blocks).OfType<Paragraph>().FirstOrDefault(b => b.Style is null) is { } first)
                word = HtmlRenderer.OpenerWord(first);   // a chapter set to open plainly still has a first word
            words.Add(new WordSlot($"word:{chapter.Id}", chapter.Id, chapter.DisplayTitle, word,
                word is null ? null : Openings.Art(repo.Root, Openings.WordArt, chapter.Folder, word).File));
            if (word is not null && Openings.LetterKey(word) is { } key)
                (byLetter.TryGetValue(key, out var list) ? list : byLetter[key] = []).Add(chapter.DisplayTitle);
        }
        var keys = Enumerable.Range('a', 26).Select(c => ((char)c).ToString()).Concat(byLetter.Keys.Order()).Distinct();
        var letters = keys.Select(k => new LetterSlot($"letter:{k}", k.ToUpperInvariant(), Openings.Art(repo.Root, Openings.LetterArt, "", k).File,
            byLetter.GetValueOrDefault(k) ?? [])).ToList();
        return new OpeningArtSlots(wide, small, Openings.LetterFolder, letters, words);
    }

    /// <summary>Where a slot's picture goes, without its extension, relative to the book's folder.</summary>
    public static string Stem(SourceRepo repo, string slot)
    {
        if (slot.StartsWith("letter:") && slot[7..] is { Length: > 0 } letter && Openings.LetterKey(letter) == letter)
            return $"{Openings.LetterFolder}/{letter}";
        if (slot.StartsWith("word:") && repo.Book.Chapters.FirstOrDefault(c => c.Id == slot[5..]) is { } chapter)
            return $"text/{chapter.Folder}/{Openings.WordFile}";
        throw new OpeningArtException($"There's no opening art slot {slot}.");
    }

    /// <summary>The picture a slot holds now, relative to the book's folder, or null.</summary>
    public static string? FileOf(SourceRepo repo, string slot)
    {
        var stem = Stem(repo, slot);
        return Openings.ArtExtensions.Select(ext => stem + ext).FirstOrDefault(f => File.Exists(Path.Combine(repo.Root, f)));
    }

    /// <summary>Puts a picture in a slot, replacing the one there. Returns its path in the book.</summary>
    public static string Save(string root, string slot, string fileName, byte[] bytes)
    {
        var repo = SourceRepo.Load(root);
        var stem = Stem(repo, slot);
        var ext = Path.GetExtension(fileName ?? "").ToLowerInvariant();
        if (!Openings.ArtExtensions.Contains(ext))
            throw new OpeningArtException($"An opening picture is one of {string.Join(", ", Openings.ArtExtensions)}; {fileName} isn't.");
        if (bytes.Length == 0) throw new OpeningArtException($"{fileName} is empty.");
        if (bytes.Length > MaxBytes) throw new OpeningArtException($"{fileName} is {bytes.Length / (1024 * 1024)} MB; an opening picture can be up to {MaxBytes / (1024 * 1024)} MB.");
        if (ext == ".svg" && SvgProblem(bytes) is { } problem) throw new OpeningArtException($"{fileName} can't be used: {problem}.");
        Clear(root, stem);
        var rel = stem + ext;
        var path = Path.Combine(root, rel);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, bytes);
        return rel;
    }

    /// <summary>Takes a slot's picture away, so the opening draws the missing-art picture. Returns false if it had none.</summary>
    public static bool Remove(string root, string slot)
    {
        var repo = SourceRepo.Load(root);
        return Clear(root, Stem(repo, slot)) > 0;
    }

    static int Clear(string root, string stem)
    {
        int n = 0;
        foreach (var ext in Openings.ArtExtensions)
        {
            var f = Path.Combine(root, stem + ext);
            if (File.Exists(f)) { File.Delete(f); n++; }
        }
        return n;
    }

    /// <summary>Why an SVG can't be an opening picture (a script, an outside link, not an SVG), or null.</summary>
    internal static string? SvgProblem(byte[] bytes)
    {
        XDocument doc;
        try
        {
            using var reader = XmlReader.Create(new MemoryStream(bytes), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
            doc = XDocument.Load(reader);
        }
        catch (XmlException ex) { return $"it isn't readable SVG ({ex.Message})"; }
        if (doc.Root?.Name.LocalName != "svg") return "it isn't an SVG drawing";
        foreach (var e in doc.Descendants())
        {
            if (e.Name.LocalName is "script" or "foreignObject" or "iframe") return "it holds a script or a page";
            foreach (var a in e.Attributes())
            {
                if (a.Name.LocalName.StartsWith("on", StringComparison.OrdinalIgnoreCase)) return "it holds a script";
                if (a.Name.LocalName == "href" && !a.Value.StartsWith('#') && !a.Value.StartsWith("data:image/", StringComparison.Ordinal))
                    return "it links to a file outside itself";
            }
        }
        return null;
    }
}
