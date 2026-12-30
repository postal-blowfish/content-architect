using Domain.Source.Checking;
using Domain.Source.Data;
using Domain.Source.Rendering;

namespace Domain.Source.Tests;

/// <summary>
/// Rank perks (Matt, 2026-12-30): a skill's ranks are perks, and a link to one opens the skill's
/// own entry, so the ranks need no glossary entries of their own.
/// </summary>
public class RankLinkTests
{
    /// <summary>A copy of the sample whose perks can name the skill they're a rank of, and one rank perk.</summary>
    static string WithRankPerk()
    {
        var root = TestRepo.Copy();
        var schema = Path.Combine(TestRepo.Rules(root), "schemas", "perk.yaml");
        File.AppendAllText(schema, "  rank_of:\n    type: ref\n    to: skill.\n    opens: true\n  rank:\n    type: int\n");
        File.WriteAllText(Path.Combine(TestRepo.Rules(root), "data", "perks", "endurance-2.yaml"),
            "id: perk.endurance-2\nname: Endurance rank 2\nrank_of: skill.endurance\nrank: 2\n");
        return root;
    }

    [Fact]
    public void A_link_to_a_rank_opens_its_skill_and_keeps_its_words()
    {
        var repo = SourceRepo.Load(WithRankPerk());
        var html = HtmlRenderer.RenderMarkupSample(repo, "You gain @[perk.endurance-2].");
        var body = html.Split("<body")[1];
        Assert.Contains("href=\"#glossary-skill.endurance\" data-ref=\"skill.endurance\"", body);
        Assert.Contains(">Endurance rank 2</a>", body);
        Assert.DoesNotContain("glossary-perk.endurance-2", body);
        // It draws in the skill's domain color, as a link to the skill would.
        Assert.Contains($"style=\"color: {repo.Data.Records["domain.body"].Get("color")}\">Endurance rank 2</a>", body);
    }

    [Fact]
    public void The_glossary_lists_the_skill_not_the_rank()
    {
        var root = WithRankPerk();
        var repo = SourceRepo.Load(root);
        Assert.Same(repo.Data.Records["skill.endurance"], repo.Data.Opened(repo.Data.Records["perk.endurance-2"]));
        Assert.Same(repo.Data.Records["perk.tinker"], repo.Data.Opened(repo.Data.Records["perk.tinker"]));
        Assert.DoesNotContain(Checker.Check(repo).Diagnostics, TestRepo.IsNew);
    }

    [Fact]
    public void Opens_works_only_on_a_ref()
    {
        var root = TestRepo.Copy();
        File.AppendAllText(Path.Combine(TestRepo.Rules(root), "schemas", "perk.yaml"), "  rank:\n    type: int\n    opens: true\n");
        var repo = SourceRepo.Load(root);
        Assert.Contains(repo.LoadDiagnostics, d => d.Message.Contains("opens only works on a ref"));
    }
}
