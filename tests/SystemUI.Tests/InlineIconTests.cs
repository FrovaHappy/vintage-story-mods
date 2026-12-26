using Xunit;

namespace SystemUI.Tests;

public class InlineIconTests
{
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
