using System.Text.Json.Nodes;
using Domain.Source.Rendering;

namespace Domain.Source.Tests;

public class BundleTests
{
    static JsonObject Bundle() => BundleWriter.Build(SourceRepo.Load(TestRepo.RealRoot));

    [Fact]
    public void Every_record_is_in_the_bundle_with_typed_values()
    {
        var b = Bundle();
        var repo = SourceRepo.Load(TestRepo.RealRoot);
        var records = b["records"]!.AsObject();
        Assert.Equal(repo.Data.Records.Count, records.Count);

        var uppercut = records["power.uppercut"]!;
        Assert.Equal("power", (string)uppercut["type"]!);
        Assert.Equal(3, (int)uppercut["cost"]!);
        Assert.Equal("2d20 + PHY | DEF", (string)uppercut["roll"]!);
        Assert.Equal(["melee", "strike"], uppercut["tags"]!.AsArray().Select(x => (string)x!));

        var wolf = records["creature.ash-wolf"]!;
        Assert.Equal(18, (int)wolf["pools"]!["stamina"]!);
    }

    [Fact]
    public void Subspecies_carry_their_derived_foci()
    {
        var sylvan = Bundle()["records"]!["subspecies.sylvan"]!["derived"]!;
        Assert.Equal(["domain.ego"], sylvan["focus_domains"]!.AsArray().Select(x => (string)x!));
        Assert.False((bool)sylvan["player_picks"]!);
        Assert.False((bool)sylvan["complete"]!);   // until the domains name their pools
    }

    [Fact]
    public void The_prose_tree_is_keyed_by_id()
    {
        var chapters = Bundle()["prose"]!["chapters"]!.AsArray();
        Assert.Equal(["chapter.branching", "chapter.essence", "chapter.marshall"], chapters.Select(c => (string)c!["id"]!));
        var powers = chapters[2]!["passages"]!.AsArray().Single(p => (string)p!["id"]! == "passage.marshall.powers")!;
        var heading = powers["blocks"]![0]!;
        Assert.Equal("sec.marshall.powers", (string)heading["id"]!);
        Assert.Equal("heading", (string)heading["kind"]!);
        var para = powers["blocks"]![1]!["inlines"]!.AsArray();
        Assert.Contains(para, n => (string?)n!["roll"] == "power.uppercut");
        Assert.Contains(para, n => n!["strong"] is JsonArray s && (string?)s[0]!["value"] == "power.uppercut.cost");
    }

    [Fact]
    public void The_bundle_carries_the_symbol_files_records_name()
    {
        var b = Bundle();
        Assert.Equal("body.svg", (string)b["records"]!["domain.body"]!["symbol"]!);
        var symbols = b["symbols"]!.AsObject();
        Assert.Equal(["body.svg", "ego.svg", "mind.svg"], symbols.Select(p => p.Key));
        Assert.Contains("fill=\"currentColor\"", (string)symbols["body.svg"]!);
    }
}
