using Domain.Source.Prose;

namespace Domain.Source.Tests;

public class InlineParserTests
{
    [Fact]
    public void Parses_bold_italic_and_references()
    {
        var x = InlineParser.Parse("**Fortune adds** a *little* @[domain.body] and @[domain.mind|the mind], {domain.ego.name}, {roll:2d20 + TAL}.");
        Assert.Collection(x,
            a => Assert.Equal("Fortune adds", Assert.IsType<TextRun>(Assert.Single(Assert.IsType<Strong>(a).Children)).Text),
            a => Assert.Equal(" a ", Assert.IsType<TextRun>(a).Text),
            a => Assert.IsType<Emphasis>(a),
            a => Assert.Equal(" ", Assert.IsType<TextRun>(a).Text),
            a => Assert.Equal(new RefLink("domain.body", null), a),
            a => Assert.Equal(" and ", Assert.IsType<TextRun>(a).Text),
            a => Assert.Equal(new RefLink("domain.mind", "the mind"), a),
            a => Assert.Equal(", ", Assert.IsType<TextRun>(a).Text),
            a => Assert.Equal(new ValueRef("domain.ego.name"), a),
            a => Assert.Equal(", ", Assert.IsType<TextRun>(a).Text),
            a => Assert.Equal(new RollRef("2d20 + TAL"), a),
            a => Assert.Equal(".", Assert.IsType<TextRun>(a).Text));
    }

    [Fact]
    public void Escapes_and_unclosed_markers_stay_literal()
    {
        Assert.Equal("@[x] {y} *z", InlineParser.Plain(InlineParser.Parse(@"\@[x] \{y} \*z")));
        Assert.Equal("2 * 3 = 6", InlineParser.Plain(InlineParser.Parse("2 * 3 = 6")));
        Assert.Equal("a **b", InlineParser.Plain(InlineParser.Parse("a **b")));
    }

    [Fact]
    public void Bold_can_hold_italic()
    {
        var strong = Assert.IsType<Strong>(Assert.Single(InlineParser.Parse("**a *b* c**")));
        Assert.Contains(strong.Children, c => c is Emphasis);
    }
}

public class PassageParserTests
{
    static Passage Parse(string text)
    {
        if (!text.StartsWith("---")) text = "---\nid: passage.t.t\n---\n" + text;
        var diags = new DiagnosticBag();
        var p = PassageParser.Parse(text, "t.passage", "t.passage", diags);
        Assert.Empty(diags);
        return p;
    }

    [Fact]
    public void Reads_front_matter_headings_styles_and_ids()
    {
        var p = Parse("---\nid: passage.x.y\n---\n# Head ^h.head\n\n[callout] Roll it. ^p.ab12\n\nPlain\ntext.\n");
        Assert.Equal("passage.x.y", p.Id);
        var h = Assert.IsType<Heading>(p.Blocks[0]);
        Assert.Equal((1, "Head", "h.head"), (h.Level, h.PlainText, h.Id));
        var c = Assert.IsType<Paragraph>(p.Blocks[1]);
        Assert.Equal(("callout", "p.ab12"), (c.Style, c.Id));
        var plain = Assert.IsType<Paragraph>(p.Blocks[2]);
        Assert.Null(plain.Id);
        Assert.Equal("Plain text.", InlineParser.Plain(plain.Inlines));
        Assert.Equal(8, plain.IdLine); // 0-based line of "text."
    }

    [Fact]
    public void Lists_carry_their_id_on_the_last_item()
    {
        var p = Parse("1. one\n2. two ^p.li57\n\n- a\n  continued\n- b\n");
        var ol = Assert.IsType<ListBlock>(p.Blocks[0]);
        Assert.True(ol.Ordered);
        Assert.Equal(2, ol.Items.Count);
        Assert.Equal("p.li57", ol.Id);
        Assert.Equal("two", InlineParser.Plain(ol.Items[1]));
        var ul = Assert.IsType<ListBlock>(p.Blocks[1]);
        Assert.Equal("a continued", InlineParser.Plain(ul.Items[0]));
    }

    [Fact]
    public void Containers_nest_with_more_colons()
    {
        var p = Parse(":::: table ^p.tb01\n::: cell\n- x\n:::\n::: cell\n- y\n:::\n::::\n\n::: sidebar\n<!-- art -->\nNote.\n:::\n");
        var table = Assert.IsType<Container>(p.Blocks[0]);
        Assert.Equal(("table", "p.tb01"), (table.Name, table.Id));
        Assert.Equal(2, table.Children.Count);
        Assert.All(table.Children, c => Assert.Equal("cell", Assert.IsType<Container>(c).Name));
        var side = Assert.IsType<Container>(p.Blocks[1]);
        Assert.IsType<Comment>(side.Children[0]);
        Assert.IsType<Paragraph>(side.Children[1]);
    }

    [Fact]
    public void Unclosed_container_is_an_error()
    {
        var diags = new DiagnosticBag();
        PassageParser.Parse("::: sidebar\ntext\n", "t.passage", "t.passage", diags);
        Assert.True(diags.HasErrors);
    }
}
