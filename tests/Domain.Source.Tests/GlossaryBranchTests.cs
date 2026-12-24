using Domain.Source.Checking;
using Domain.Source.Data;

namespace Domain.Source.Tests;

/// <summary>Milestone 4: glossary branches and entries Matt makes himself in the Records tab.</summary>
public class GlossaryBranchTests
{
    static void CheckClean(string root) =>
        Assert.DoesNotContain(Checker.Check(SourceRepo.Load(root)).Diagnostics, d => d.Severity == Severity.Error);

    [Fact]
    public void A_new_branch_takes_entries_that_text_can_link()
    {
        var root = TestRepo.Copy();
        Assert.Equal("schemas/condition.yaml", RecordEditor.NewBranch(root, "condition", null));
        var id = RecordEditor.NewEntry(root, "condition", "fear", new Dictionary<string, string?> { ["domain"] = "domain.ego", ["summary"] = "You flee." });
        Assert.Equal("condition.fear", id);
        var data = SourceRepo.Load(root).Data;
        Assert.Equal("Conditions", data.Schemas["condition"].Label);
        Assert.Contains(RecordEditor.Branches(data), b => b.Type == "condition");
        RecordEditor.NewFeature(root, "species.drakeborn", "Fierce Presence", "2", "Targets gain @{condition.fear}.");
        CheckClean(root);
    }

    [Fact]
    public void Branch_and_entry_mistakes_are_turned_down()
    {
        var root = TestRepo.Copy();
        Assert.Contains("already", Assert.Throws<RecordEditException>(() => RecordEditor.NewBranch(root, "damage", null)).Message);
        Assert.Contains("lowercase", Assert.Throws<RecordEditException>(() => RecordEditor.NewBranch(root, "Big Thing!", null)).Message);
        Assert.Contains("domain", Assert.Throws<RecordEditException>(() => RecordEditor.NewEntry(root, "skill", "Athletics", null)).Message);
        Assert.Contains("already", Assert.Throws<RecordEditException>(() => RecordEditor.NewEntry(root, "damage", "Blunt", new Dictionary<string, string?> { ["domain"] = "domain.body" })).Message);
        Assert.Contains("color like", Assert.Throws<RecordEditException>(() => RecordEditor.Set(root, "skill.endurance", "color", "zz")).Message);
    }

    [Fact]
    public void An_entry_can_be_deleted_only_when_nothing_links_to_it()
    {
        var root = TestRepo.Copy();
        var id = RecordEditor.NewEntry(root, "damage", "fire", new Dictionary<string, string?> { ["domain"] = "domain.body" });
        RecordEditor.NewFeature(root, "species.oculon", "Infernal Blood", "4", "Resist @[damage.fire].");
        Assert.Contains("still links", Assert.Throws<RecordEditException>(() => RecordEditor.DeleteEntry(root, id)).Message);
        RecordEditor.DeleteFeature(root, "feature.infernal-blood");
        RecordEditor.DeleteEntry(root, id);
        Assert.False(SourceRepo.Load(root).Data.Records.ContainsKey(id));
        CheckClean(root);
    }
}

public class GlossaryBranchFixTests
{
    [Fact]
    public void A_branch_heading_can_be_changed_and_an_empty_branch_made_here_deleted()
    {
        var root = TestRepo.Copy();
        // Matt's slip on 2026-12-24: the entry's name went in as the branch's heading.
        RecordEditor.NewBranch(root, "vision", "ultravision");
        Assert.Equal("ultravision", SourceRepo.Load(root).Data.Schemas["vision"].Label);
        RecordEditor.SetBranchLabel(root, "vision", "Vision types");
        Assert.Equal("Vision types", SourceRepo.Load(root).Data.Schemas["vision"].Label);

        RecordEditor.NewEntry(root, "vision", "ultravision", null);
        Assert.Contains("still has 1 entry", Assert.Throws<RecordEditException>(() => RecordEditor.DeleteBranch(root, "vision")).Message);
        RecordEditor.DeleteEntry(root, "vision.ultravision");
        RecordEditor.DeleteBranch(root, "vision");
        Assert.False(SourceRepo.Load(root).Data.Schemas.ContainsKey("vision"));
        Assert.False(Directory.Exists(Path.Combine(root, "data", "visions")));
    }

    [Fact]
    public void A_branch_that_came_with_the_project_isnt_deleted()
    {
        var root = TestRepo.Copy();
        Assert.Contains("came with the project", Assert.Throws<RecordEditException>(() => RecordEditor.DeleteBranch(root, "term")).Message);
        Assert.True(RecordEditor.MadeInEditor(root, SourceRepo.Load(root).Data.Schemas["bonus"]));
    }
}
