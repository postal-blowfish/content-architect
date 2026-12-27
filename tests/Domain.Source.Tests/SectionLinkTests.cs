using Domain.Source.Checking;
using Domain.Source.Data;
using Domain.Source.Rendering;

namespace Domain.Source.Tests;

/// <summary>Links with their own words to an entry in a section: @[section.entry|words] (Matt, 2026-12-24).</summary>
public class SectionLinkTests
{
    [Fact]
    public void A_words_link_as_typed_is_saved_in_the_repository_form()
    {
        Assert.Equal("on or @[advice.near-stone|near stone].", RecordEditor.FixLinks("on or @{advice.near-stone}near stone{}."));
        Assert.Equal("@[advice.near-stone|near stone] and @[domain.body]", RecordEditor.FixLinks("@{advice.near-stone}near stone{/} and @{domain.body}"));
    }

    [Fact]
    public void Section_and_entry_resolve_by_their_short_ids_wherever_they_sit()
    {
        var repo = SourceRepo.Load(TestRepo.SampleRoot);
        var index = new SourceIndex(repo);
        // passage.branching.unique holds h.unique and p.mpj6.
        Assert.Equal("h.unique", index.Resolve("unique.unique")?.Heading?.Id);
        Assert.Equal("p.mpj6", index.Resolve("unique.mpj6")?.Block?.Id);
        Assert.Null(index.Resolve("unique.near-stone"));
        Assert.Null(index.Resolve("advice.near-stone"));

        var html = HtmlRenderer.RenderMarkupSample(repo, "Read @[unique.unique|what's unique].");
        Assert.Contains("href=\"#h.unique\">what&#39;s unique</a>", html);
    }

    [Fact]
    public void A_words_link_written_before_its_target_is_a_warning_drawn_as_pending()
    {
        var root = TestRepo.Copy();
        RecordEditor.NewFeature(root, "species.stoneborn", "Rooted In Stone", "2",
            "When standing on or @{advice.near-stone}near stone{}, forced movement is reduced by @{domain.body}.");
        var repo = SourceRepo.Load(root);
        var diags = Checker.Check(repo).Diagnostics;
        Assert.DoesNotContain(diags, d => d.Severity == Severity.Error);
        Assert.Contains(diags, d => d.Severity == Severity.Warning && d.Message.Contains("a section advice that doesn't exist yet"));

        var html = HtmlRenderer.RenderMarkupSample(repo, repo.Data.Records["feature.rooted-in-stone"].Get("text")!);
        Assert.Contains("class=\"ref pending\" title=\"Link to advice.near-stone, not written yet\">near stone</span>", html);
        // A glossary link to nothing is still an error, drawn as broken.
        Assert.Contains("ref broken", HtmlRenderer.RenderMarkupSample(repo, "@[damage.nothing]"));
    }
}
