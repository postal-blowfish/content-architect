using Domain.Source.Checking;
using Domain.Source.Prose;
using Domain.Source.Rendering;

namespace Domain.Source.Tests;

/// <summary>Slice 4: the text panel's writes to paragraphs.txt and the section lists.</summary>
public class BlockEditorTests
{
    const string Powers = "passage.marshall.powers";

    static string Para(string root) => File.ReadAllText(Path.Combine(root, "text", "ch03-marshall", "paragraphs.txt"));
    static string SectionFile(string root, string name) => File.ReadAllText(Path.Combine(root, "text", "ch03-marshall", "sections", name + ".section"));

    static void Clean(string root)
    {
        var diags = Checker.Check(SourceRepo.Load(root)).Diagnostics;
        Assert.DoesNotContain(diags, d => d.Severity != Severity.Info);
    }

    [Fact]
    public void A_section_shows_its_blocks_without_their_ids()
    {
        var blocks = BlockEditor.Blocks(SourceRepo.Load(TestRepo.RealRoot), Powers);
        Assert.Equal(["sec.marshall.powers", "p.lli5", "p.e6k4", "p.ehof", "p.pj1b", "p.gfg9"], blocks.Select(b => b.Id));
        Assert.Equal("## Powers", blocks[0].Markup);
        Assert.Equal("header", blocks[0].Kind);
        Assert.EndsWith("{roll:2d20 + TAL}.", blocks[1].Markup);
        Assert.StartsWith(":::: table\n::: cell ^p.euik", blocks[4].Markup);   // a table's cells keep theirs
        Assert.Equal("sidebar", blocks[5].Kind);
        Assert.Equal("endnote", blocks[5].Style);
        Assert.Equal("Every number in this chapter is a placeholder from the sample data.", blocks[5].Children!.Single().Markup);
    }

    [Fact]
    public void Saving_a_paragraph_keeps_its_id_and_a_blank_line_splits_it()
    {
        var root = TestRepo.Copy();
        Assert.Equal(["p.lli5"], BlockEditor.Save(root, "p.lli5", "Uppercut costs a lot."));
        Assert.Contains("\nUppercut costs a lot. ^p.lli5\n", Para(root));

        var ids = BlockEditor.Save(root, "p.lli5", "First part.\n\nSecond part, *new*.");
        Assert.Equal(2, ids.Count);
        Assert.Contains($"First part. ^p.lli5\n\nSecond part, *new*. ^{ids[1]}\n", Para(root));
        Assert.Contains($"  - p.lli5\n  - {ids[1]}\n  - p.e6k4\n", SectionFile(root, "powers"));
        Clean(root);
        Assert.Contains("Second part, <em>new</em>.", HtmlRenderer.RenderPage(SourceRepo.Load(root)));
    }

    [Fact]
    public void A_new_paragraph_goes_after_the_one_it_follows()
    {
        var root = TestRepo.Copy();
        var ids = BlockEditor.Add(root, Powers, "p.lli5", "A paragraph typed in the window.");
        Assert.Single(ids);
        Assert.Contains($"{{roll:2d20 + TAL}}. ^p.lli5\n\nA paragraph typed in the window. ^{ids[0]}\n\n@@card[power.uppercut] ^p.e6k4", Para(root));
        Assert.Contains($"  - p.lli5\n  - {ids[0]}\n  - p.e6k4\n", SectionFile(root, "powers"));
        var heading = BlockEditor.Add(root, Powers, null, "## A Header First");
        Assert.Equal(["sec.a-header-first"], heading);
        Assert.Contains("blocks:\n  - sec.a-header-first\n  - sec.marshall.powers\n", SectionFile(root, "powers"));
        Clean(root);
    }

    [Fact]
    public void Deleting_removes_the_text_and_the_listing()
    {
        var root = TestRepo.Copy();
        BlockEditor.Delete(root, "p.ehof");
        Assert.DoesNotContain("p.ehof", Para(root));
        Assert.DoesNotContain("p.ehof", SectionFile(root, "powers"));
        BlockEditor.Delete(root, "p.gfg9");   // the end note sidebar, with its paragraph and file
        Assert.DoesNotContain("p.c562", Para(root));
        Assert.False(File.Exists(Path.Combine(root, "text", "ch03-marshall", "sidebars", "powers-endnote.sidebar")));
        Clean(root);
    }

    [Fact]
    public void Duplicating_a_table_gives_it_and_its_cells_new_ids()
    {
        var root = TestRepo.Copy();
        var ids = BlockEditor.Duplicate(root, "p.pj1b");
        var text = Para(root);
        Assert.Equal(2, System.Text.RegularExpressions.Regex.Matches(text, @"- \*\*Uppercut:\*\*").Count);
        Assert.Contains($":::: table ^{ids[0]}\n::: cell ^p.", text);
        Assert.Contains($"  - p.pj1b\n  - {ids[0]}\n", SectionFile(root, "powers"));
        Clean(root);
    }

    [Fact]
    public void Moving_keeps_the_id_and_moves_the_text_into_the_other_chapter()
    {
        var root = TestRepo.Copy();
        BlockEditor.Move(root, "p.lli5", "passage.marshall.foes", null);
        Assert.DoesNotContain("p.lli5", SectionFile(root, "powers"));
        Assert.Contains("blocks:\n  - p.lli5\n  - sec.marshall.foes\n", SectionFile(root, "foes"));
        // The text moved too: it now sits just ahead of the Foes header, past the Powers end note.
        var text = Para(root);
        var at = text.IndexOf("^p.lli5", StringComparison.Ordinal);
        Assert.True(at > text.IndexOf("^p.c562", StringComparison.Ordinal) && at < text.IndexOf("^sec.marshall.foes", StringComparison.Ordinal));
        Clean(root);

        BlockEditor.Move(root, "p.lli5", "passage.branching.unique", null);
        Assert.DoesNotContain("p.lli5", Para(root));
        Assert.Contains("^p.lli5", File.ReadAllText(Path.Combine(root, "text", "ch01-branching", "paragraphs.txt")));
        Clean(root);
        Assert.Throws<BlockEditException>(() => BlockEditor.Move(root, "p.gfg9", "passage.branching.unique", null));
    }
}
