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
        Properties.Set(root, "book.domain", "opening", "image");
        Properties.Set(root, "book.domain", "opening_small", "drop-word");
        Properties.Set(root, "chapter.essence", "opening", "none");
        Properties.Set(root, "chapter.essence", "opening_small", "none");
        var page = Page(root);
        Assert.Contains("<span class=\"opening-wide\"><span class=\"dropcap preset-dropcap opening-art\" role=\"img\" aria-label=\"I\"", page);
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
}
