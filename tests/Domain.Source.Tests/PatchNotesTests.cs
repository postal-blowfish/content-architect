using System.Diagnostics;
using Domain.Source.Releases;

namespace Domain.Source.Tests;

public class PatchNotesTests
{
    static void Edit(string root, string rel, string from, string to)
    {
        var path = TestRepo.PathOf(root, rel);
        var text = File.ReadAllText(path);
        Assert.Contains(from, text);
        File.WriteAllText(path, text.Replace(from, to));
    }

    /// <summary>Milestone 2's "done when": notes lists Uppercut's new cost.</summary>
    [Fact]
    public void Notes_list_changed_fields_added_and_removed_records_and_edited_text()
    {
        var before = SourceRepo.Load(TestRepo.SampleRoot);
        var root = TestRepo.Copy();
        Edit(root, "data/powers/uppercut.yaml", "cost: 3", "cost: 4");
        Edit(root, "data/powers/uppercut.yaml", "tags: [melee, strike]", "tags: [melee, strike, stun]");
        Edit(root, "data/creatures/ash-wolf.yaml", "stamina: 18", "stamina: 20");
        Edit(root, "text/ch03-marshall/paragraphs.txt", "A sample creature", "A test creature");
        File.Delete(Path.Combine(TestRepo.Rules(root), "data/powers/psion-two.yaml"));
        Edit(root, "data/classes/psion.yaml", ", power.psion-two]", "]");
        File.WriteAllText(Path.Combine(TestRepo.Rules(root), "data/dispositions/test.yaml"), "id: disposition.test\nname: Test\nsummary: Test.\n");

        var notes = PatchNotes.Compare(before, SourceRepo.Load(root));
        var text = notes.Format("Domain Rules 0.8 (2026-12-19)");
        Assert.Contains("- Uppercut (power.uppercut) cost: 3 -> 4\n", text);
        Assert.Contains("- Uppercut (power.uppercut) tags: melee, strike -> melee, strike, stun\n", text);
        Assert.Contains("- Ash Wolf (creature.ash-wolf) pools.stamina: 18 -> 20\n", text);
        Assert.Contains("- Psion (class.psion) powers: power.psion-one, power.psion-two -> power.psion-one\n", text);
        Assert.Contains("Added\n- Test (disposition.test)\n", text);
        Assert.Contains("Removed\n- Psion Power Two (power.psion-two)\n", text);
        Assert.Contains("Text\n- The Marshall: 1 paragraph edited\n", text);
        Assert.StartsWith("Domain Rules 0.8 (2026-12-19)\n\nChanged\n", text);
    }

    [Fact]
    public void Identical_sources_have_no_changes()
    {
        var notes = PatchNotes.Compare(SourceRepo.Load(TestRepo.SampleRoot), SourceRepo.Load(TestRepo.Copy()));
        Assert.True(notes.IsEmpty);
    }

    [Fact]
    public void A_git_revision_can_be_read_back_as_a_source()
    {
        // A release is a tag in the ruleset's repository; the book reads the rules as they were then.
        var root = TestRepo.Copy();
        var rules = TestRepo.Rules(root);
        void Git(params string[] args)
        {
            var psi = new ProcessStartInfo("git") { RedirectStandardOutput = true, RedirectStandardError = true };
            // core.autocrlf=false: the machine's own setting (true on Windows) would warn about every
            // file. Both streams are read before waiting, or git blocks once a pipe fills.
            psi.ArgumentList.Add("-C"); psi.ArgumentList.Add(rules);
            psi.ArgumentList.Add("-c"); psi.ArgumentList.Add("core.autocrlf=false");
            foreach (var a in args) psi.ArgumentList.Add(a);
            using var p = Process.Start(psi)!;
            var error = p.StandardError.ReadToEndAsync();
            var output = p.StandardOutput.ReadToEnd();
            p.WaitForExit();
            Assert.True(p.ExitCode == 0, $"git {string.Join(' ', args)}: {error.Result}{output}");
        }
        Git("init", "-q");
        Git("add", "-A");
        Git("-c", "user.name=test", "-c", "user.email=test@example.invalid", "-c", "commit.gpgsign=false", "commit", "-q", "-m", "release");
        Git("tag", "v0.1");
        Edit(root, "data/powers/uppercut.yaml", "cost: 3", "cost: 4");

        var snapshot = GitSnapshot.Export(rules, "v0.1");
        var notes = PatchNotes.Compare(SourceRepo.Load(root, snapshot), SourceRepo.Load(root));
        Assert.Equal("power.uppercut cost 3 4", string.Join(" | ", notes.Changed.Select(c => $"{c.RecordId} {c.Field} {c.Before} {c.After}")));
        Assert.Equal("changes not committed yet", GitSnapshot.DriftFrom(rules, "v0.1"));
        Directory.Delete(snapshot, recursive: true);
    }
}
