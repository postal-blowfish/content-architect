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
        var path = TestRepo.PathOf(root, rel);
        var text = File.ReadAllText(path);
        Assert.Contains(from, text);
        File.WriteAllText(path, text.Replace(from, to));
    }

    [Theory]
    [InlineData("stoneborn")]
    [InlineData("oculon")]
    [InlineData("drakeborn")]
    [InlineData("spiritborn")]
    [InlineData("sylvan")]
    [InlineData("furfoot")]
    [InlineData("orsalin")]
    [InlineData("human")]
    public void Every_core_species_is_scored_against_the_valuations_target(string slug)
    {
        // Matt's species values and the rates change as he balances them, so this checks the card
        // against the rates file rather than fixed numbers; the scoring itself is tested on the
        // tests' own species below. A species off target, or a big feature, is a warning, not an error.
        var (data, rates) = Load(TestRepo.SampleRoot);
        var card = Scorer.Score(data, rates, "subspecies." + slug)!;
        Assert.Equal(8, card.Lines.Count);   // speed, skill points, skill list, vision range, vision type, pools, attribute, movement
        Assert.Equal(rates.Target, card.Target);
        Assert.Equal(rates.Tolerance, card.Tolerance);
        Assert.Equal(card.Lines.Sum(l => l.Points) + (card.UsesBudget ? card.Budget : card.FeaturePoints), card.Total);
        Assert.DoesNotContain(card.Problems, p => p.Severity == "error");
    }

    [Fact]
    public void A_feature_above_the_set_limit_is_a_warning_not_an_error()
    {
        var root = TestRepo.Copy();
        var kin = TestRepo.AddBlankSpecies(root);
        var (_, rates) = Load(root);
        var over = rates.FeatureWarning + 1;
        RecordEditor.NewFeature(root, "species." + kin, "Big Gift", over.ToString(), "Test.");
        RecordEditor.NewFeature(root, "species." + kin, "Fair Gift", rates.FeatureWarning.ToString(), "Test.");
        var (data, _) = Load(root);
        var card = Scorer.Score(data, rates, "subspecies." + kin)!;
        Assert.Contains(card.Problems, p => p.Severity == "warning" && p.Message.Contains($"Big Gift is worth {over}"));
        Assert.DoesNotContain(card.Problems, p => p.Message.Contains("Fair Gift is worth"));
        var diags = Checker.Check(SourceRepo.Load(root)).Diagnostics;
        Assert.Contains(diags, d => d.Severity == Severity.Warning && d.Message.Contains($"Big Gift is worth {over}"));
        Assert.DoesNotContain(diags, d => d.Severity == Severity.Error);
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
        var (data, rates) = Load(TestRepo.SampleRoot);
        var overlay = new Dictionary<string, Dictionary<string, string?>> { ["species.stoneborn"] = new() { ["speed"] = "7" } };
        Assert.Equal(30, Scorer.Score(data, rates, "subspecies.stoneborn", overlay)!.Total);
        Assert.Equal(28, Scorer.Score(data, rates, "subspecies.stoneborn")!.Total);
    }

    [Fact]
    public void Entered_features_replace_the_budget_and_a_big_one_is_a_warning()
    {
        var root = TestRepo.Copy();
        TestRepo.AddBlankSpecies(root);
        File.WriteAllText(Path.Combine(TestRepo.Rules(root), "data/features/breath.yaml"),
            "id: feature.breath\nname: Breath\npoints: 8\nbelongs_to: species.testkin\ntext: Test.\n");
        File.AppendAllText(Path.Combine(TestRepo.Rules(root), "data/species/testkin.yaml"), "features: [feature.breath]\n");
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
