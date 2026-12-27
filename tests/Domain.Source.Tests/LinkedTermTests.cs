using Domain.Source.Checking;
using Domain.Source.Data;
using Domain.Source.Rendering;

namespace Domain.Source.Tests;

/// <summary>Milestone 4, slice 2: links to terms in feature descriptions (Matt's Stonehide example).</summary>
public class LinkedTermTests
{
    // Matt's example of 2026-12-24, written with curly braces as he typed it.
    const string Stonehide =
        "@{cooldown.test-round}, after damage has been decided against you, reduce that damage by your @{domain.body}. " +
        "If the attack was a melee attack, the reduced damage is reflected back to the attacker as @{property.armor-piercing} " +
        "@{damage.blunt} damage. Reflected damage can be canceled with a successful @{difficulty.average} difficulty @{skill.endurance} check.";

    [Fact]
    public void Curly_links_are_written_as_links()
    {
        Assert.Equal("by your @[domain.body].", RecordEditor.FixLinks("by your @{domain.body}."));
        Assert.Equal("a {value.path} stays", RecordEditor.FixLinks("a {value.path} stays"));
        Assert.Equal(@"\@{kept}", RecordEditor.FixLinks(@"\@{kept}"));
    }

    [Fact]
    public void The_stonehide_example_checks_clean_and_draws_every_link()
    {
        var root = TestRepo.Copy();
        AddRoundCooldown(root);
        var id = RecordEditor.NewFeature(root, "species.stoneborn", "Stonehide", "4", Stonehide);
        var repo = SourceRepo.Load(root);
        var text = repo.Data.Records[id].Get("text")!;
        Assert.DoesNotContain("@{", text);
        Assert.DoesNotContain(Checker.Check(repo).Diagnostics, d => d.Severity == Severity.Error);

        var html = HtmlRenderer.RenderMarkupSample(repo, text);
        Assert.DoesNotContain("broken", html.Split("<body")[1]);
        Assert.Contains(">Once per round</a>, after damage", html);         // capitalized at the sentence's start
        Assert.Contains(">armor-piercing</a>", html);                        // lowercase mid-sentence
        Assert.Contains(">Endurance</a>", html);
    }

    /// <summary>
    /// A cooldown entry of the tests' own, named in lowercase for running text, so the capitals
    /// check doesn't depend on how Matt names his own entries.
    /// </summary>
    public static void AddRoundCooldown(string root) =>
        File.WriteAllText(Path.Combine(TestRepo.Rules(root), "data", "cooldowns", "test-round.yaml"),
            "id: cooldown.test-round\nname: once per round\nsummary: Usable once each round.\n");

    [Fact]
    public void A_link_to_nothing_draws_as_broken()
    {
        var repo = SourceRepo.Load(TestRepo.SampleRoot);
        Assert.Contains("ref broken", HtmlRenderer.RenderMarkupSample(repo, "A @[damage.psychic] hit."));
    }
}

public class LinkedTermLookTests
{
    [Fact]
    public void A_domain_keyed_entry_without_a_symbol_draws_in_its_domain_color()
    {
        var root = TestRepo.Copy();
        LinkedTermTests.AddRoundCooldown(root);
        var repo = SourceRepo.Load(root);
        var html = HtmlRenderer.RenderMarkupSample(repo, "@[damage.blunt] and @[skill.focus] and @[cooldown.test-round]");
        var body = repo.Data.Records["domain.body"].Get("color");
        var mind = repo.Data.Records["domain.mind"].Get("color");
        Assert.Contains($"style=\"color: {body}\">Blunt</a>", html);
        Assert.Contains($"style=\"color: {mind}\">Focus</a>", html);
        Assert.Contains(">once per round</a>", html);
        Assert.DoesNotContain("color: inherit\">once", html);
    }

    [Fact]
    public void A_feature_preview_carries_its_name_as_a_heading()
    {
        var repo = SourceRepo.Load(TestRepo.SampleRoot);
        var html = HtmlRenderer.RenderMarkupSample(repo, "Some text.", heading: "Stonesense");
        Assert.Contains("<h3 class=\"header\">Stonesense</h3>", html);
    }
}
