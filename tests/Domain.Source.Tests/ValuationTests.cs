using Domain.Source.Checking;
using Domain.Source.Data;

namespace Domain.Source.Tests;

/// <summary>Milestone 4: the valuation rates and the scores they give species and subspecies.</summary>
public class ValuationTests
{
    static (DataStore Data, Valuation Rates) Load(string root)
    {
        var data = SourceRepo.Load(root).Data;
        var rates = Valuation.Load(data, out var problem);
        Assert.Null(problem);
        return (data, rates!);
    }

    static void Replace(string root, string rel, string from, string to)
    {
        var path = Path.Combine(root, rel);
        var text = File.ReadAllText(path);
        Assert.Contains(from, text);
        File.WriteAllText(path, text.Replace(from, to));
    }

    [Theory]
    // Species, then each line's points in order: speed, skill points, skill list, vision range,
    // vision type, pools, attribute, movement; then the feature budget (docs/MILESTONE-4.md).
    [InlineData("stoneborn", 1, 3, 2, 0, 3, 6, 1, 0, 12)]
    [InlineData("oculon", 2, 3, 2, 1, 0, 7, 1, 0, 12)]
    [InlineData("drakeborn", 2, 3, 2, 1, 0, 7, 1, 0, 12)]
    [InlineData("spiritborn", 2, 1, 1, 1, 3, 7, 1, 0, 12)]
    [InlineData("sylvan", 1, 2, 1, 1, 3, 7, 1, 0, 12)]
    [InlineData("furfoot", 3, 1, 2, 1, 0, 8, 1, 0, 12)]
    [InlineData("orsalin", 2, 2, 1, 0, 3, 6, 2, 0, 12)]
    [InlineData("human", 2, 4, 3, 1, 0, 8, 2, 0, 8)]
    public void Every_core_species_scores_28_with_the_planned_breakdown(string slug, params int[] expected)
    {
        var (data, rates) = Load(TestRepo.RealRoot);
        var card = Scorer.Score(data, rates, "subspecies." + slug)!;
        Assert.Equal(expected[..8], card.Lines.Select(l => l.Points).ToArray());
        if (card.UsesBudget) Assert.Equal(expected[8], card.Budget);
        else Assert.Equal(expected[8], card.FeaturePoints);
        Assert.Equal(28, card.Total);
        Assert.DoesNotContain(card.Problems, p => p.Severity is "error" or "warning");
    }

    [Fact]
    public void A_part_step_is_paid_in_full_and_nothing_scores_below_zero()
    {
        var vision = new StepRate(1, 3, 9);
        Assert.Equal(0, vision.Score(4));
        Assert.Equal(0, vision.Score(9));
        Assert.Equal(1, vision.Score(10));
        Assert.Equal(1, vision.Score(12));
        Assert.Equal(2, vision.Score(13));
        Assert.Equal(7, new StepRate(1, 3, 36).Score(55));
    }

    [Fact]
    public void A_pool_under_the_minimum_is_an_error()
    {
        var root = TestRepo.Copy();
        Replace(root, "data/subspecies/stoneborn.yaml", "mana: 12", "mana: 11");
        var (data, rates) = Load(root);
        var card = Scorer.Score(data, rates, "subspecies.stoneborn")!;
        Assert.Contains(card.Problems, p => p.Severity == "error" && p.Message.Contains("Mana is 11"));
        Assert.Contains(Checker.Check(SourceRepo.Load(root)).Diagnostics,
            d => d.Severity == Severity.Error && d.Message.Contains("Mana is 11"));
    }

    [Fact]
    public void Changing_a_rate_rescores_every_species()
    {
        var root = TestRepo.Copy();
        Replace(root, "data/valuations/core.yaml", "speed: { points: 1, per: 1, above: 4 }", "speed: { points: 2, per: 1, above: 4 }");
        var (data, rates) = Load(root);
        var cards = Scorer.All(data, rates).ToDictionary(c => c.Subspecies);
        Assert.Equal(29, cards["subspecies.stoneborn"].Total);   // speed 5: 1 step
        Assert.Equal(31, cards["subspecies.furfoot"].Total);     // speed 7: 3 steps
        Assert.Contains(Checker.Check(SourceRepo.Load(root)).Diagnostics,
            d => d.Severity == Severity.Warning && d.Message.Contains("Furfoot") && d.Message.Contains("3 above the target"));
    }

    [Fact]
    public void An_overlay_changes_the_score_without_saving()
    {
        var (data, rates) = Load(TestRepo.RealRoot);
        var overlay = new Dictionary<string, Dictionary<string, string?>> { ["species.stoneborn"] = new() { ["speed"] = "7" } };
        Assert.Equal(30, Scorer.Score(data, rates, "subspecies.stoneborn", overlay)!.Total);
        Assert.Equal(28, Scorer.Score(data, rates, "subspecies.stoneborn")!.Total);
    }

    [Fact]
    public void Entered_features_replace_the_budget_and_a_big_one_is_a_warning()
    {
        var root = TestRepo.Copy();
        TestRepo.AddBlankSpecies(root);
        File.WriteAllText(Path.Combine(root, "data/features/breath.yaml"),
            "id: feature.breath\nname: Breath\npoints: 8\nbelongs_to: species.testkin\ntext: Test.\n");
        File.AppendAllText(Path.Combine(root, "data/species/testkin.yaml"), "features: [feature.breath]\n");
        var (data, rates) = Load(root);
        var card = Scorer.Score(data, rates, "subspecies.testkin")!;
        Assert.False(card.UsesBudget);
        Assert.Equal(16 + 8, card.Total);
        Assert.Contains(card.Problems, p => p.Severity == "warning" && p.Message.Contains("Breath is worth 8"));
        Assert.Contains(card.Problems, p => p.Severity == "info" && p.Message.Contains("add up to 8; the budget is 12"));
    }

    [Fact]
    public void A_movement_mode_a_feature_grants_costs_only_the_features_value()
    {
        // Winged Drakeborn (Matt, 2026-12-22): walking (0), plus a feature granting full-speed
        // limited flight valued at 4, totals the same as charging movement 4 directly.
        var root = TestRepo.Copy();
        TestRepo.AddBlankSpecies(root);
        RecordEditor.NewFeature(root, "species.testkin", "Breath weapon", "6", "Test.");
        RecordEditor.NewFeature(root, "subspecies.testkin", "Draconic sense", "2", "Test.");
        var winged = RecordEditor.NewSubspecies(root, "species.testkin", "Winged");
        RecordEditor.NewFeature(root, winged, "Wings", "4", "Full-speed limited flight.");
        RecordEditor.NewFeature(root, winged, "Draconic sense", "2", "Test.");
        var direct = RecordEditor.NewSubspecies(root, "species.testkin", "Flier");
        RecordEditor.Set(root, direct, "movement", "flight_limited");
        RecordEditor.NewFeature(root, direct, "Draconic sense", "2", "Test.");

        var (data, rates) = Load(root);
        var w = Scorer.Score(data, rates, winged)!;
        var d = Scorer.Score(data, rates, direct)!;
        Assert.Equal(0, w.Lines.Single(l => l.Label == "Movement").Points);
        Assert.Equal(4, d.Lines.Single(l => l.Label == "Movement").Points);
        Assert.Equal(28, w.Total);   // 16 + Breath 6 + Wings 4 + sense 2
        Assert.Equal(28, d.Total);   // 16 + flight 4 + Breath 6 + sense 2
    }
}
