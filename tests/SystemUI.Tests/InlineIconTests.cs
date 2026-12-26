using Xunit;

namespace SystemUI.Tests;

public class InlineIconTests
{
    [Theory]
    [InlineData(13)]
    [InlineData(26)]
    public void TradeIconsReserveSymmetricSpace(double em)
    {
        foreach (var name in new[] { "gear", "up", "down", "return" })
        {
            var box = InlineMarkup.TradeIcon(name, em);
            if (name == "gear") Assert.Equal(.90 * em, box.Size, 6);
            Assert.InRange(box.Size, .8 * em, 1.1 * em);
            Assert.Equal(.16 * em, (box.Width - box.Size) / 2, 6);
        }
    }

    [Fact]
    public void NestedStylesRestoreAcrossIconsAndLines()
    {
        var runs = InlineMarkup.Parse("<<bold>>a<<gold>>b<<size:18>>\n<<icon:gear>><<size:12>>c<</size>>d<</size>>e<</gold>>f<</bold>>.").ToArray();
        Assert.Equal(new InlineMarkup.Style(true, "gold", 18), runs[2].Style);
        Assert.Equal(runs[2].Style, runs[3].Style);
        Assert.Equal(12, runs[4].Style.Size);
        Assert.Equal(runs[2].Style, runs[5].Style);
        Assert.Equal(runs[1].Style, runs[6].Style);
        Assert.Equal(runs[0].Style, runs[7].Style);
        Assert.Equal(default, runs[8].Style);
    }

    [Fact]
    public void FormatAfterParsingKeepsArgumentsLiteral()
    {
        var runs = InlineMarkup.Format("<<muted>>{{{1}}}<<color:#ABC123>>{0}<</color>>!<</muted>>", ["<<icon:gear>>", "B"]).ToArray();
        Assert.Equal(new[] { "{B}", "<<icon:gear>>", "!" }, runs.Select(r => r.Value));
        Assert.Equal("#ABC123", runs[1].Style.Color);
        Assert.Equal("muted", runs[2].Style.Color);
        Assert.All(runs, r => Assert.Empty(r.Kind));
    }

    [Theory]
    [InlineData("<<bold>>x<<gold>>y<</bold>><</gold>>")]
    [InlineData("<<bold>>x")]
    [InlineData("<<color:#123>>x<</color>>")]
    [InlineData("<<size:0>>x<</size>>")]
    [InlineData("<<unknown>>x<</unknown>>")]
    public void BrokenStylesRemainLiteral(string input) =>
        Assert.Equal(input, Assert.Single(InlineMarkup.Parse(input)).Value);

    [Theory]
    [InlineData("up", true)]
    [InlineData("down", true)]
    [InlineData("return", true)]
    [InlineData("game:pointnorth", false)]
    [InlineData("other:up", false)]
    public void TradeArrowsAreIndependentOfCompassAssets(string code, bool arrow)
        => Assert.Equal(arrow, InlineMarkup.IsArrow(code));

    [Fact]
    public void PreservesWhitespaceAndAdjacentGameElements()
    {
        var runs = InlineMarkup.Parse("A <<icon:gear>> B\n<<item:game:gear-rusty>><<block:other:stone>>!").ToArray();
        Assert.Equal(new[] { "", "icon", "", "item", "block", "" }, runs.Select(r => r.Kind));
        Assert.Equal(new[] { "A ", "gear", " B\n", "game:gear-rusty", "other:stone", "!" }, runs.Select(r => r.Value));
    }

    [Theory]
    [InlineData("<<icon:>>")]
    [InlineData("<<item:game:>>")]
    [InlineData("<<icon:gear")]
    [InlineData("<<other:test>>")]
    [InlineData("<<svg:mod:../secret.svg>>")]
    [InlineData("<<svg:https://example.org/a.svg>>")]
    [InlineData("<<item:a:b:c>>")]
    [InlineData("<<block:bad code>>")]
    public void MalformedTagsStayReadableAndDoNotConsumeNextIcon(string invalid)
    {
        var runs = InlineMarkup.Parse(invalid + "<<icon:wpHome>>").ToArray();
        Assert.Equal(invalid, Assert.Single(runs, r => r.Kind == "").Value);
        Assert.Equal("wpHome", Assert.Single(runs, r => r.Kind == "icon").Value);
    }

    [Theory]
    [InlineData("gear", "game:textures/icons/worldmap/gear.svg")]
    [InlineData("check", "game:textures/icons/checkmark.svg")]
    [InlineData("other:gear", "other:textures/icons/gear.svg")]
    [InlineData("other:icons/symbol.svg", "other:textures/icons/symbol.svg")]
    [InlineData("mod:textures/gui/tool.svg", "mod:textures/gui/tool.svg")]
    public void SvgPathsResolveWithinAssetDomains(string code, string expected)
    {
        Assert.Equal(expected, InlineMarkup.SvgPath(code));
    }
}
