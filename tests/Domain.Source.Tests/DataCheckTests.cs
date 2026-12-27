using Domain.Source.Checking;

namespace Domain.Source.Tests;

/// <summary>The schema field types Milestone 2 adds: ref, refs, choice, object, roll and markup.</summary>
public class DataCheckTests
{
    static List<Diagnostic> CheckAfter(Action<string> edit)
    {
        var root = TestRepo.Copy();
        edit(root);
        return Checker.Check(SourceRepo.Load(root)).Diagnostics;
    }

    static void Replace(string root, string rel, string from, string to)
    {
        var path = TestRepo.PathOf(root, rel);
        var text = File.ReadAllText(path);
        Assert.Contains(from, text);
        File.WriteAllText(path, text.Replace(from, to));
    }

    [Fact]
    public void A_choice_outside_its_values_is_an_error()
    {
        var diags = CheckAfter(r => Replace(r, "data/species/stoneborn.yaml", "size: medium", "size: medum"));
        Assert.Contains(diags, d => d.Severity == Severity.Error && d.Message.Contains("species.stoneborn.size is medum"));
    }

    [Fact]
    public void A_ref_must_resolve_and_point_at_its_prefix()
    {
        var missing = CheckAfter(r => Replace(r, "data/subspecies/oculon.yaml", "species: species.oculon", "species: species.ocullon"));
        Assert.Contains(missing, d => d.Message.Contains("species.ocullon, which doesn't exist"));

        var wrongType = CheckAfter(r => Replace(r, "data/subspecies/oculon.yaml", "species: species.oculon", "species: domain.body"));
        Assert.Contains(wrongType, d => d.Message.Contains("should name a species. record"));
    }

    [Fact]
    public void Every_species_needs_its_default_subspecies()
    {
        var diags = CheckAfter(r => File.Delete(Path.Combine(TestRepo.Rules(r), "data/subspecies/furfoot.yaml")));
        Assert.Contains(diags, d => d.Severity == Severity.Error && d.Message.Contains("species.furfoot has no default subspecies"));
    }

    [Fact]
    public void A_default_subspecies_must_point_back_at_its_species()
    {
        var diags = CheckAfter(r => Replace(r, "data/subspecies/furfoot.yaml", "species: species.furfoot", "species: species.human"));
        Assert.Contains(diags, d => d.Message.Contains("its species should be species.furfoot"));
    }

    [Fact]
    public void A_second_subspecies_checks_clean()
    {
        // A second subspecies of the tests' own species, with the default's values (it scores 28 on the budget).
        var diags = CheckAfter(r =>
        {
            TestRepo.AddBlankSpecies(r);
            File.WriteAllText(Path.Combine(TestRepo.Rules(r), "data/subspecies/testkin-swindler.yaml"), """
                id: subspecies.testkin-swindler
                name: Swindler
                species: species.testkin
                summary: Test subspecies.
                attribute: attr.logic
                stamina: 21
                mana: 24
                faith: 12
                vision_range: 12
                vision_type: normal
                movement: walk
                skills: 6
                """);
        });
        Assert.DoesNotContain(diags, TestRepo.IsNew);
    }

    [Fact]
    public void Object_fields_are_checked_inside()
    {
        var diags = CheckAfter(r =>
        {
            Replace(r, "data/creatures/ash-wolf.yaml", "stamina: ", "stamina: lots #");
            File.AppendAllText(Path.Combine(TestRepo.Rules(r), "data/creatures/ash-wolf.yaml"), "\nextra: 1\n");
        });
        Assert.Contains(diags, d => d.Message.Contains("creature.ash-wolf.pools.stamina should be a whole number"));
        Assert.Contains(diags, d => d.Severity == Severity.Warning && d.Message.Contains("field extra"));
    }

    [Fact]
    public void Markup_fields_are_checked_like_prose()
    {
        var diags = CheckAfter(r => Replace(r, "data/powers/uppercut.yaml", "text: >", "text: >\n  See @[condition.nowhere]."));
        Assert.Contains(diags, d => d.Message.Contains("power.uppercut.text: @[condition.nowhere] doesn't resolve"));
    }

    [Fact]
    public void A_roll_field_must_be_a_roll_expression()
    {
        var diags = CheckAfter(r => Replace(r, "data/powers/uppercut.yaml", "roll: 2d20 + PHY | DEF", "roll: two dice"));
        Assert.Contains(diags, d => d.Message.Contains("power.uppercut.roll 'two dice' isn't a roll expression"));
    }

    [Fact]
    public void A_power_and_its_class_must_agree()
    {
        var diags = CheckAfter(r => Replace(r, "data/powers/psion-two.yaml", "class: class.psion", "class: class.marshall"));
        Assert.Contains(diags, d => d.Message.Contains("class.marshall.powers doesn't list it"));
        Assert.Contains(diags, d => d.Message.Contains("power.psion-two.class is class.marshall"));
    }

    [Fact]
    public void An_unknown_field_type_in_a_schema_is_an_error()
    {
        var diags = CheckAfter(r => Replace(r, "schemas/species.yaml", "type: int\n    required: true\n    note: Cells per move.", "type: number\n    required: true\n    note: Cells per move."));
        Assert.Contains(diags, d => d.Severity == Severity.Error && d.Message.Contains("has type number"));
    }

    static void AddFeature(string root, string slug, string points, string owner) =>
        File.WriteAllText(Path.Combine(TestRepo.Rules(root), "data", "features", slug + ".yaml"),
            $"id: feature.{slug}\nname: Test {slug}\npoints: {points}\nbelongs_to: {owner}\ntext: Test text.\n");

    [Fact]
    public void Features_listed_in_the_species_and_its_subspecies_check_clean()
    {
        var diags = CheckAfter(r =>
        {
            TestRepo.AddBlankSpecies(r);
            AddFeature(r, "breath", "6", "species.testkin");
            AddFeature(r, "scales", "6", "subspecies.testkin");
            File.AppendAllText(Path.Combine(TestRepo.Rules(r), "data/species/testkin.yaml"), "\nfeatures: [feature.breath]\n");
            File.AppendAllText(Path.Combine(TestRepo.Rules(r), "data/subspecies/testkin.yaml"), "\nfeatures: [feature.scales]\n");
        });
        Assert.DoesNotContain(diags, TestRepo.IsNew);
    }

    [Fact]
    public void A_species_keeps_at_least_one_feature_in_itself()
    {
        var diags = CheckAfter(r =>
        {
            TestRepo.AddBlankSpecies(r);
            AddFeature(r, "scales", "4", "subspecies.testkin");
            File.AppendAllText(Path.Combine(TestRepo.Rules(r), "data/subspecies/testkin.yaml"), "\nfeatures: [feature.scales]\n");
        });
        Assert.Contains(diags, d => d.Severity == Severity.Error && d.Message.Contains("species.testkin has features only in its subspecies"));
    }

    [Fact]
    public void A_feature_and_the_record_listing_it_must_agree()
    {
        var diags = CheckAfter(r =>
        {
            TestRepo.AddBlankSpecies(r);
            AddFeature(r, "breath", "6", "species.stoneborn");
            File.AppendAllText(Path.Combine(TestRepo.Rules(r), "data/species/testkin.yaml"), "\nfeatures: [feature.breath]\n");
        });
        Assert.Contains(diags, d => d.Message.Contains("feature.breath.belongs_to is species.stoneborn"));
    }

    [Fact]
    public void A_symbol_must_be_a_drawable_svg_in_the_symbols_folder()
    {
        var missing = CheckAfter(r => Replace(r, "data/domains/body.yaml", "symbol: body.svg", "symbol: heart.svg"));
        Assert.Contains(missing, d => d.Severity == Severity.Error && d.Message.Contains("domain.body.symbol is heart.svg, but symbols/heart.svg doesn't exist"));

        var outside = CheckAfter(r => Replace(r, "data/domains/body.yaml", "symbol: body.svg", "symbol: ../theme.svg"));
        Assert.Contains(outside, d => d.Message.Contains("should be a file inside symbols/"));

        var broken = CheckAfter(r => File.WriteAllText(Path.Combine(TestRepo.Rules(r), "symbols", "body.svg"), "<svg xmlns=\"http://www.w3.org/2000/svg\"><path"));
        Assert.Contains(broken, d => d.Message.Contains("isn't readable SVG"));

        var noViewBox = CheckAfter(r => File.WriteAllText(Path.Combine(TestRepo.Rules(r), "symbols", "body.svg"), "<svg xmlns=\"http://www.w3.org/2000/svg\"><path d=\"M0 0\"/></svg>"));
        Assert.Contains(noViewBox, d => d.Message.Contains("needs a viewBox"));
    }

    [Fact]
    public void A_symbol_file_no_record_names_is_still_checked()
    {
        var diags = CheckAfter(r => File.WriteAllText(Path.Combine(TestRepo.Rules(r), "symbols", "outcomes", "unused.svg"), "<svg xmlns=\"http://www.w3.org/2000/svg\"><path d=\"M0 0\"/></svg>"));
        Assert.Contains(diags, d => d.Severity == Severity.Error && d.File == "../domain-ruleset/symbols/outcomes/unused.svg" && d.Message.Contains("needs a viewBox"));
    }

    [Fact]
    public void A_symbols_style_must_be_an_inline_preset()
    {
        var missing = CheckAfter(r => File.AppendAllText(Path.Combine(TestRepo.Rules(r), "data", "outcomes", "messy.yaml"), "style: shiny\n"));
        Assert.Contains(missing, d => d.Severity == Severity.Error && d.Message.Contains("outcome.messy.style is shiny, which isn't a preset"));
        var wrongKind = CheckAfter(r => File.AppendAllText(Path.Combine(TestRepo.Rules(r), "data", "outcomes", "messy.yaml"), "style: sidebar\n"));
        Assert.Contains(wrongKind, d => d.Severity == Severity.Error && d.Message.Contains("needs an inline preset"));
        var fine = CheckAfter(r => File.AppendAllText(Path.Combine(TestRepo.Rules(r), "data", "outcomes", "messy.yaml"), "style: domain\n"));
        Assert.DoesNotContain(fine, d => d.Severity == Severity.Error);
    }

    [Fact]
    public void The_real_symbols_pass_the_check()
    {
        var diags = Checker.Check(SourceRepo.Load(TestRepo.SampleRoot)).Diagnostics;
        Assert.DoesNotContain(diags, d => d.Severity == Severity.Error);
    }
}
