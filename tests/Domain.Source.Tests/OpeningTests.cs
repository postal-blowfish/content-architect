using Domain.Source.Checking;
using Domain.Source.Prose;
using Domain.Source.Rendering;
using Domain.Source.Styling;

namespace Domain.Source.Tests;

public class OpeningTests
{
    static string Page(string root) => HtmlRenderer.RenderPage(SourceRepo.Load(root));

    [Fact]
    public void A_chapter_opens_with_a_drop_word_unless_the_publication_says_otherwise()
    {
        Assert.Contains("<span class=\"dropword preset-dropword\">Imagine</span>", Page(TestRepo.SampleRoot));

        var root = TestRepo.Copy();
        Properties.Set(root, "book.domain", "opening", "drop-cap");
        var page = Page(root);
        Assert.Contains("<span class=\"dropcap preset-dropcap\">I</span>magine", page);
        Assert.DoesNotContain("preset-dropword\">Imagine", page);

        // One switch on the publication: every chapter opens plainly, and nothing is marked to write in.
        Properties.Set(root, "book.domain", "opening", "none");
        page = Page(root);
        Assert.DoesNotContain("class=\"dropword", page);
        Assert.DoesNotContain("class=\"dropcap", page);
        Assert.Contains(">Imagine, if you will", page);
        Assert.Empty(Checker.Check(SourceRepo.Load(root)).MissingDropWords);
    }

    [Fact]
    public void A_written_in_opening_word_follows_the_setting_too()
    {
        var root = TestRepo.Copy();
        var file = Path.Combine(root, "text", "ch01-branching", "paragraphs.txt");
        File.WriteAllText(file, File.ReadAllText(file).Replace("Imagine", "{dropword:Imagine}"));
        Assert.Contains("<span class=\"dropword preset-dropword\">Imagine</span>", Page(root));
        Properties.Set(root, "book.domain", "opening", "none");
        Assert.DoesNotContain("class=\"dropword", Page(root));
        Assert.Contains("{dropword:Imagine}", File.ReadAllText(file));   // the word stays the text
    }

    [Fact]
    public void A_chapter_can_differ_and_small_screens_can_open_plainer()
    {
        var root = TestRepo.Copy();
        Properties.Set(root, "book.domain", "opening", "drop-cap");
        Properties.Set(root, "book.domain", "opening_small", "drop-word");
        Properties.Set(root, "chapter.essence", "opening", "none");
        Properties.Set(root, "chapter.essence", "opening_small", "none");
        var page = Page(root);
        Assert.Contains("<span class=\"opening-wide\"><span class=\"dropcap preset-dropcap\">I</span>magine</span>", page);
        Assert.Contains("<span class=\"opening-small\" aria-hidden=\"true\"><span class=\"dropword preset-dropword\">Imagine</span></span>", page);
        Assert.DoesNotContain("preset-dropword\">Welcome", page);
        Assert.Contains(">Welcome", page);
    }

    [Fact]
    public void The_opening_is_offered_on_the_publication_and_its_chapters_only_and_checked()
    {
        var repo = SourceRepo.Load(TestRepo.SampleRoot);
        var pub = Properties.Describe(repo, "book.domain")!.Fields;
        Assert.Contains(pub, f => f.Key == "opening" && f.Inherited == "drop-word");
        Assert.Contains(Properties.Describe(repo, "chapter.marshall")!.Fields, f => f.Key == "opening_small");
        Assert.DoesNotContain(Properties.Describe(repo, "passage.marshall.powers")!.Fields, f => f.Key.StartsWith("opening"));
        Assert.DoesNotContain(Properties.Describe(repo, "chapter.title-page")!.Fields, f => f.Key.StartsWith("opening"));
        Assert.NotNull(Formats.Problem(repo.Theme, "opening", "fancy"));
        Assert.Equal((Openings.DropCap, Openings.DropWord),
            Openings.Of(new Dictionary<string, string> { ["opening"] = "drop-cap" }, new Dictionary<string, string> { ["opening_small"] = "drop-word" }));
    }

    const string Svg = "<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 10 10\"><rect width=\"10\" height=\"10\"/></svg>";

    [Fact]
    public void Letter_art_comes_from_the_books_letter_folder_and_a_missing_one_draws_the_missing_picture()
    {
        var root = TestRepo.Copy();
        Properties.Set(root, "book.domain", "opening", "letter-art");
        var page = Page(root);
        Assert.Contains("opening-art missing\" title=\"No art yet: add art/letters/i", page);
        Assert.Contains(HtmlRenderer.MissingArt, page);
        Assert.Contains(Checker.Check(SourceRepo.Load(root)).Diagnostics, d => d.Severity == Severity.Warning && d.Message.Contains("art/letters/i picture"));

        var rel = Domain.Source.Projects.OpeningArtEditor.Save(root, "letter:i", "illuminated-I.svg", System.Text.Encoding.UTF8.GetBytes(Svg));
        Assert.Equal("art/letters/i.svg", rel);
        page = Page(root);
        Assert.Contains("<img class=\"dropcap preset-dropcap opening-art\" src=\"data:image/svg+xml;base64,", page);
        Assert.Contains("alt=\"I\">magine", page);   // the rest of the word is text
        Assert.DoesNotContain(Checker.Check(SourceRepo.Load(root)).Diagnostics, d => d.Message.Contains("art/letters/i picture"));

        // A new picture for the slot replaces the old one, in any kind.
        Domain.Source.Projects.OpeningArtEditor.Save(root, "letter:i", "i.png", [0x89, 0x50, 0x4e, 0x47]);
        Assert.False(File.Exists(Path.Combine(root, "art", "letters", "i.svg")));
        Assert.True(File.Exists(Path.Combine(root, "art", "letters", "i.png")));
        Assert.True(Domain.Source.Projects.OpeningArtEditor.Remove(root, "letter:i"));
        Assert.Contains(HtmlRenderer.MissingArt, Page(root));
    }

    [Fact]
    public void Word_art_comes_from_each_chapters_own_folder()
    {
        var root = TestRepo.Copy();
        Properties.Set(root, "book.domain", "opening", "word-art");
        Domain.Source.Projects.OpeningArtEditor.Save(root, "word:chapter.branching", "Imagine.svg", System.Text.Encoding.UTF8.GetBytes(Svg));
        Assert.True(File.Exists(Path.Combine(root, "text", "ch01-branching", "dropword.svg")));
        var page = Page(root);
        Assert.Contains("src=\"data:image/svg+xml;base64,", page);
        Assert.Contains("alt=\"Imagine\">, if you will", page);    // the picture stands for the whole word
        Assert.Contains("No art yet: add text/ch02-essence/dropword", page);

        var slots = Domain.Source.Projects.OpeningArtEditor.Slots(SourceRepo.Load(root));
        Assert.Equal("word-art", slots.Wide);
        Assert.Contains(slots.Words, w => w.ChapterId == "chapter.branching" && w.Word == "Imagine" && w.File == "text/ch01-branching/dropword.svg");
        Assert.Contains(slots.Letters, l => l.Letter == "I" && l.Chapters.Count == 1);
        Assert.Equal(26, slots.Letters.Count(l => l.Letter.Length == 1 && char.IsLetter(l.Letter[0])));
    }

    [Fact]
    public void Only_safe_pictures_of_the_right_kinds_go_in()
    {
        var root = TestRepo.Copy();
        Assert.Throws<Domain.Source.Projects.OpeningArtException>(() => Domain.Source.Projects.OpeningArtEditor.Save(root, "letter:i", "i.gif", [1, 2]));
        Assert.Throws<Domain.Source.Projects.OpeningArtException>(() => Domain.Source.Projects.OpeningArtEditor.Save(root, "letter:i", "i.svg",
            System.Text.Encoding.UTF8.GetBytes("<svg xmlns=\"http://www.w3.org/2000/svg\"><script>alert(1)</script></svg>")));
        Assert.Throws<Domain.Source.Projects.OpeningArtException>(() => Domain.Source.Projects.OpeningArtEditor.Save(root, "letter:../x", "i.svg", System.Text.Encoding.UTF8.GetBytes(Svg)));
        Assert.Throws<Domain.Source.Projects.OpeningArtException>(() => Domain.Source.Projects.OpeningArtEditor.Save(root, "word:chapter.nowhere", "i.svg", System.Text.Encoding.UTF8.GetBytes(Svg)));
        Assert.Equal("e", Openings.LetterKey("\u00c9lan"));
    }
}
