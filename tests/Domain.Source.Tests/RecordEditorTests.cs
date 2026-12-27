using Domain.Source.Checking;
using Domain.Source.Data;

namespace Domain.Source.Tests;

/// <summary>Milestone 4: the Records tab's writes to species, subspecies and feature files.</summary>
public class RecordEditorTests
{
    static string Text(string root, string rel) => File.ReadAllText(TestRepo.PathOf(root, rel));

    static void CheckClean(string root) =>
        Assert.DoesNotContain(Checker.Check(SourceRepo.Load(root)).Diagnostics, d => d.Severity == Severity.Error);

    [Fact]
    public void Setting_a_field_changes_only_its_line_and_keeps_comments()
    {
        var root = TestRepo.Copy();
        var before = Text(root, "data/species/stoneborn.yaml");
        RecordEditor.Set(root, "species.stoneborn", "speed", "6");
        var after = Text(root, "data/species/stoneborn.yaml");
        Assert.Equal(before.Replace("speed: 5", "speed: 6"), after);
        CheckClean(root);
    }

    [Fact]
    public void Bad_values_are_turned_down_with_a_reason()
    {
        var root = TestRepo.Copy();
        Assert.Contains("whole number", Assert.Throws<RecordEditException>(() => RecordEditor.Set(root, "species.stoneborn", "speed", "fast")).Message);
        Assert.Contains("one of", Assert.Throws<RecordEditException>(() => RecordEditor.Set(root, "subspecies.stoneborn", "vision_type", "xray")).Message);
        Assert.Contains("can't be left empty", Assert.Throws<RecordEditException>(() => RecordEditor.Set(root, "species.stoneborn", "name", " ")).Message);
        Assert.Contains("isn't a record", Assert.Throws<RecordEditException>(() => RecordEditor.Set(root, "subspecies.stoneborn", "attribute", "attr.luck")).Message);
    }

    [Fact]
    public void A_new_feature_is_written_and_listed_by_its_owner()
    {
        // The tests' own species, which starts with no features: Matt's species gain theirs as he writes.
        var root = TestRepo.Copy();
        var kin = TestRepo.AddBlankSpecies(root);
        var text = "You don't sleep.\n\nYou must still rest: \"twice as fast\".";
        var id = RecordEditor.NewFeature(root, "species." + kin, "Green Heart", "4", text);
        Assert.Equal("feature.green-heart", id);
        Assert.Contains("features: [feature.green-heart]", Text(root, $"data/species/{kin}.yaml"));

        var data = SourceRepo.Load(root).Data;
        Assert.Equal(text, data.Records[id].Get("text"));
        Assert.Equal("4", data.Records[id].Get("points"));
        Assert.Equal("species." + kin, data.Records[id].Get("belongs_to"));

        var second = RecordEditor.NewFeature(root, "species." + kin, "Green Heart", "1", null);
        Assert.Equal("feature.green-heart-2", second);
        Assert.Contains("features: [feature.green-heart, feature.green-heart-2]", Text(root, $"data/species/{kin}.yaml"));
        CheckClean(root);
    }

    [Fact]
    public void A_feature_moves_between_species_and_subspecies_and_can_be_deleted()
    {
        var root = TestRepo.Copy();
        var kin = TestRepo.AddBlankSpecies(root);
        var keep = RecordEditor.NewFeature(root, "species." + kin, "Old Roots", "1", "Test.");
        var id = RecordEditor.NewFeature(root, "species." + kin, "Swift", "1", "Test.");
        RecordEditor.MoveFeature(root, id, "subspecies." + kin);
        var data = SourceRepo.Load(root).Data;
        Assert.Equal(new[] { keep }, data.Records["species." + kin].Fields.StrList("features"));
        Assert.Equal(new[] { id }, data.Records["subspecies." + kin].Fields.StrList("features"));
        Assert.Equal("subspecies." + kin, data.Records[id].Get("belongs_to"));
        CheckClean(root);

        RecordEditor.DeleteFeature(root, id);
        Assert.False(File.Exists(Path.Combine(TestRepo.Rules(root), "data/features/swift.yaml")));
        Assert.DoesNotContain("features:", Text(root, $"data/subspecies/{kin}.yaml"));
        CheckClean(root);
    }

    [Fact]
    public void Features_reorder_within_their_owner()
    {
        var root = TestRepo.Copy();
        var kin = "species." + TestRepo.AddBlankSpecies(root);
        var a = RecordEditor.NewFeature(root, kin, "Third Eye", "4", "Test.");
        var b = RecordEditor.NewFeature(root, kin, "Infernal Blood", "4", "Test.");
        RecordEditor.ReorderFeature(root, b, -1);
        Assert.Equal(new[] { b, a }, SourceRepo.Load(root).Data.Records[kin].Fields.StrList("features"));
    }

    [Fact]
    public void A_new_subspecies_starts_from_the_default_values()
    {
        var root = TestRepo.Copy();
        RecordEditor.NewFeature(root, "species.oculon", "Third Eye", "4", "Test.");
        RecordEditor.NewFeature(root, "subspecies.oculon", "Glamour", "2", "Test.");
        var id = RecordEditor.NewSubspecies(root, "species.oculon", "Swindler");
        Assert.Equal("subspecies.oculon-swindler", id);
        var data = SourceRepo.Load(root).Data;
        var sub = data.Records[id];
        Assert.Equal("Swindler", sub.Name);
        Assert.Equal("species.oculon", sub.Get("species"));
        Assert.Equal("21", sub.Get("mana"));
        Assert.False(sub.Has("features"));
        CheckClean(root);
    }

    [Fact]
    public void A_form_lists_the_schema_fields_with_choices_and_ref_options()
    {
        var data = SourceRepo.Load(TestRepo.SampleRoot).Data;
        var form = RecordEditor.Form(data, "subspecies.orsalin")!;
        Assert.DoesNotContain(form.Fields, f => f.Key is "id" or "species" or "features");
        var vision = form.Fields.Single(f => f.Key == "vision_type");
        Assert.Contains("darkvision", vision.Values);
        var attr = form.Fields.Single(f => f.Key == "attribute");
        Assert.Equal("disposition.grit", attr.Value);
        Assert.Contains(attr.Options, o => o.Id == "attr.physique");
        Assert.Contains(attr.Options, o => o.Id == "disposition.grit" && o.Name.Contains("player picks"));
    }
}
