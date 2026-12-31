using Domain.Source.Checking;
using Domain.Source.Projects;
using Domain.Source.Prose;
using Domain.Source.Rendering;

namespace Domain.Source.Tests;

/// <summary>Groups of sections in the project tree, and copies of several sections at once (Matt, 2026-12-31).</summary>
public class SectionGroupTests
{
    [Fact]
    public void Sections_share_a_group_shown_in_the_outline_and_the_book_draws_the_same()
    {
        var root = TestRepo.Copy();
        var before = HtmlRenderer.RenderPage(SourceRepo.Load(root));
        SectionGroups.Set(root, ["passage.essence.basic-principle", "passage.essence.perfect-rolls"], "Rules");
        var repo = SourceRepo.Load(root);
        var essence = ProjectOutline.Of(repo).Chapters.Single(c => c.Id == "chapter.essence");
        Assert.Equal([null, "Rules", "Rules", null], essence.Sections.Take(4).Select(s => s.Group));
        Assert.Equal(before, HtmlRenderer.RenderPage(repo));
        Assert.Equal("Rules", Properties.Describe(repo, "passage.essence.basic-principle")!.Fields.Single(f => f.Key == "group").Value);

        SectionGroups.Rename(root, "chapter.essence", "Rules", "Core rules");
        Assert.Equal(2, ProjectOutline.Of(SourceRepo.Load(root)).Chapters.Single(c => c.Id == "chapter.essence").Sections.Count(s => s.Group == "Core rules"));
        SectionGroups.Set(root, ["passage.essence.basic-principle"], "");
        Assert.Null(SectionGroups.Of(SourceRepo.Load(root).Book.All.Single(c => c.Id == "chapter.essence").Passages.Single(p => p.Id == "passage.essence.basic-principle")));
        Assert.DoesNotContain(Checker.Check(SourceRepo.Load(root)).Diagnostics, TestRepo.IsNew);
    }

    [Fact]
    public void Copying_a_group_copies_its_sections_after_it_with_new_IDs_in_a_new_group()
    {
        var root = TestRepo.Copy();
        // The section with a sidebar in it, and the one after it, as a group with art on the first.
        SectionGroups.Set(root, ["passage.essence.basic-principle", "passage.essence.perfect-rolls"], "Rules");
        Properties.Set(root, "passage.essence.basic-principle", "art", "art/essence/rules.png");
        var made = SectionGroups.Duplicate(root, ["passage.essence.perfect-rolls", "passage.essence.basic-principle"]);
        Assert.Equal(2, made.Count);

        var repo = SourceRepo.Load(root);
        var chapter = repo.Book.All.Single(c => c.Id == "chapter.essence");
        var order = chapter.Passages.Select(p => p.Id).ToList();
        Assert.Equal(["passage.essence.basic-principle", "passage.essence.perfect-rolls", made[0], made[1], "passage.essence.skills"], order.Skip(1).Take(5));
        var copy = chapter.Passages.Single(p => p.Id == made[0]);
        var original = chapter.Passages.Single(p => p.Id == "passage.essence.basic-principle");
        Assert.Equal("The Basic Principle copy", copy.Name);
        Assert.Equal("Rules copy", SectionGroups.Of(copy));
        Assert.Equal("art/essence/rules.png", copy.Format["art"]);
        Assert.Equal(original.Blocks.Count, copy.Blocks.Count);
        // Every block is new, the sidebar too, with the same text.
        Assert.Empty(copy.AllBlocks().Select(b => b.Id).Intersect(original.AllBlocks().Select(b => b.Id)));
        Assert.Contains(copy.Blocks, b => b is Container { IdLine: < 0 });
        Assert.Equal(original.AllBlocks().Count(), copy.AllBlocks().Count());
        Assert.Equal(2, chapter.Sidebars.Count(s => s.Name.StartsWith("Basic Principle", StringComparison.Ordinal) || s.Name.Contains("Basic Principle")));
        // The text stays in reading order: the copies' text comes right after the originals'.
        var lines = File.ReadAllLines(Path.Combine(root, chapter.ParagraphsFile!)).ToList();
        int Line(string text) => lines.FindIndex(l => l.Contains(text));
        Assert.True(Line("<!-- Section: Perfect Rolls") < Line("<!-- Section: The Basic Principle copy -->"));
        Assert.True(Line("<!-- Section: Perfect Rolls: Moments of Triumph copy -->") < Line("<!-- Section: Skills"));

        var diags = Checker.Check(repo).Diagnostics;
        Assert.DoesNotContain(diags, d => TestRepo.IsNew(d) && !d.Message.Contains("isn't in the book yet"));
        Assert.Throws<ProjectException>(() => SectionGroups.Duplicate(root, ["passage.essence.skills", "passage.branching.roleplaying"]));
    }
}
