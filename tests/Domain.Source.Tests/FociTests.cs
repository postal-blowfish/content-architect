using Domain.Source.Data;

namespace Domain.Source.Tests;

/// <summary>Resilience and restoration focus: attribute focus, then its domain, then that domain's pools.</summary>
public class FociTests
{
    static void SetPools(string root, string domain, string life, string energy) =>
        File.AppendAllText(Path.Combine(root, "data", "domains", domain + ".yaml"), $"\nlife_pool: {life}\nenergy_pool: {energy}\n");

    [Fact]
    public void An_attribute_focus_follows_its_domain_to_both_pools()
    {
        var root = TestRepo.Copy();
        // Test values only: which pool is which is still Matt's call.
        SetPools(root, "body", "pool.stamina", "pool.faith");
        var data = SourceRepo.Load(root).Data;
        var foci = Foci.Of(data, data.Records["subspecies.stoneborn"]);
        Assert.Equal(["attr.physique"], foci.Attributes);
        Assert.Equal(["domain.body"], foci.Domains);
        Assert.Equal(["pool.stamina"], foci.Resilience);
        Assert.Equal(["pool.faith"], foci.Restoration);
        Assert.True(foci.Complete);
        Assert.False(foci.PlayerPicks);
    }

    [Fact]
    public void A_disposition_focus_leaves_the_pick_to_the_player()
    {
        var data = SourceRepo.Load(TestRepo.RealRoot).Data;
        var foci = Foci.Of(data, data.Records["subspecies.orsalin"]);
        Assert.True(foci.PlayerPicks);
        Assert.Equal(["attr.empathy", "attr.logic", "attr.physique"], foci.Attributes);
        Assert.Equal(3, foci.Domains.Count);
    }

    [Fact]
    public void Without_domain_pools_the_foci_are_not_worked_out()
    {
        var data = SourceRepo.Load(TestRepo.RealRoot).Data;
        var foci = Foci.Of(data, data.Records["subspecies.sylvan"]);
        Assert.Equal(["domain.ego"], foci.Domains);
        Assert.Empty(foci.Resilience);
        Assert.False(foci.Complete);
    }
}
