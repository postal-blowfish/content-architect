using Domain.Source.Checking;
using Domain.Source.Data;
using Domain.Source.Rendering;

namespace Domain.Source.Tests;

/// <summary>The Glossary tab's writes: new symbols, edits that keep the file's other lines, new SVGs.</summary>
public class SymbolEditorTests
{
    [Fact]
    public void A_new_symbol_is_a_new_record_and_glossary_entry()
    {
        var root = TestRepo.Copy();
        var file = SymbolEditor.Save(root, new SymbolEdit
        {
            IsNew = true, Id = "term.critical", Name = "Critical", Symbol = "outcomes/super.svg",
            Color = "#7a2e1c", Summary = "Glossary text: with a colon.",
        });
        Assert.Equal("../domain-ruleset/data/terms/critical.yaml", file);
        var text = File.ReadAllText(Path.Combine(root, file));
        Assert.Contains("id: term.critical\nname: Critical\nsymbol: outcomes/super.svg\ncolor: \"#7a2e1c\"\nsummary: \"Glossary text: with a colon.\"\n", text);

        var repo = SourceRepo.Load(root);
        Assert.Equal("Glossary text: with a colon.", repo.Data.Records["term.critical"].Get("summary"));
        Assert.DoesNotContain(Checker.Check(repo).Diagnostics, d => d.Severity == Severity.Error);
        Assert.Contains("id=\"glossary-term.critical\"", HtmlRenderer.RenderSymbolSample(repo));

        var again = Assert.Throws<SymbolEditException>(() => SymbolEditor.Save(root, new SymbolEdit { IsNew = true, Id = "term.critical", Name = "X" }));
        Assert.Contains("already something at term.critical", again.Message);
        var notSymbol = Assert.Throws<SymbolEditException>(() => SymbolEditor.Save(root, new SymbolEdit { IsNew = true, Id = "attr.luck", Name = "Luck" }));
        Assert.Contains("starts with", notSymbol.Message);
    }

    [Fact]
    public void An_edit_changes_only_the_symbols_own_lines()
    {
        var root = TestRepo.Copy();
        var path = Path.Combine(TestRepo.Rules(root), "data", "domains", "body.yaml");
        var before = File.ReadAllText(path);
        var body = SourceRepo.Load(root).Data.Records["domain.body"];
        SymbolEditor.Save(root, new SymbolEdit
        {
            Id = "domain.body", Name = body.Name, Symbol = body.Get("symbol"), Color = "#a03a24",
            IconColor = "#5a1e10", Summary = body.Get("summary"),
        });
        var after = File.ReadAllText(path);
        Assert.Contains("color: \"#a03a24\"\nicon_color: \"#5a1e10\"\n", after);
        // Everything else, comments and the pools included, reads as before.
        Assert.Equal(before.Replace("color: \"#b0442c\"", "color: \"#a03a24\""), after.Replace("icon_color: \"#5a1e10\"\n", ""));

        SymbolEditor.Save(root, new SymbolEdit { Id = "domain.body", Name = "BODY", Symbol = "body.svg", Color = "#a03a24", Summary = body.Get("summary") });
        Assert.DoesNotContain("icon_color", File.ReadAllText(path));

        Assert.Throws<SymbolEditException>(() => SymbolEditor.Save(root, new SymbolEdit { Id = "domain.body", Name = "BODY", Color = "red", Summary = "x" }));
        Assert.Throws<SymbolEditException>(() => SymbolEditor.Save(root, new SymbolEdit { Id = "domain.body", Name = "BODY", Color = "", Summary = "x" }));
        Assert.Throws<SymbolEditException>(() => SymbolEditor.Save(root, new SymbolEdit { Id = "domain.body", Name = "BODY", Color = "#a03a24", Style = "sidebar", Summary = "x" }));
    }

    [Fact]
    public void A_new_svg_lands_in_symbols_only_if_it_can_be_drawn()
    {
        var root = TestRepo.Copy();
        const string good = "<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 10 10\"><circle r=\"4\" cx=\"5\" cy=\"5\" fill=\"currentColor\"/></svg>";
        Assert.Equal("terms/dot.svg", SymbolEditor.AddSymbolFile(root, "terms", "dot.svg", good));
        Assert.True(File.Exists(Path.Combine(TestRepo.Rules(root), "symbols", "terms", "dot.svg")));

        var script = Assert.Throws<SymbolEditException>(() => SymbolEditor.AddSymbolFile(root, null, "bad.svg",
            "<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 10 10\"><script>alert(1)</script></svg>"));
        Assert.Contains("script", script.Message);
        Assert.False(File.Exists(Path.Combine(TestRepo.Rules(root), "symbols", "bad.svg")));
        Assert.Throws<SymbolEditException>(() => SymbolEditor.AddSymbolFile(root, "..", "x.svg", good));
        Assert.Throws<SymbolEditException>(() => SymbolEditor.AddSymbolFile(root, null, "dot.png", good));
        Assert.Throws<SymbolEditException>(() => SymbolEditor.AddSymbolFile(root, "terms", "dot.svg", good));
    }
}
