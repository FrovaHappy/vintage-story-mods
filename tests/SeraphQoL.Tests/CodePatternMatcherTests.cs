using SeraphQoL.Common;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class CodePatternMatcherTests
{
    [Theory]
    [InlineData("game:chest", "game:chest", true)]
    [InlineData("game:CHEST", "game:chest", true)]
    [InlineData("game:chest", "game:crate", false)]
    [InlineData("game:chest-oak", "game:chest-*", true)]
    [InlineData("game:chest-oak", "*chest*", true)]
    [InlineData("game:drifter-surface", "*-surface", true)]
    [InlineData("game:drifter-deep", "*-surface", false)]
    [InlineData("game:chest-oak", "game:*chest*", true)]
    [InlineData("game:chest-oak", "game:*oak", true)]
    [InlineData("game:chest-oak", "game:*oak*", true)]
    [InlineData("game:chest-oak", "game:*birch*", false)]
    [InlineData("anything", "*", true)]
    [InlineData("anything", "  ", false)]
    [InlineData("anything", " * ", true)]
    public void Matches_PreservesWildcardSemantics(string code, string pattern, bool expected)
    {
        Assert.Equal(expected, CodePatternMatcher.Matches(code, pattern));
    }

    [Fact]
    public void MatchesAny_StopsAtFirstMatch()
    {
        Assert.True(CodePatternMatcher.MatchesAny(
            "game:chest-oak",
            ["game:crate", "game:chest-*", "game:*"]));
        Assert.False(CodePatternMatcher.MatchesAny(
            "game:chest-oak",
            ["game:crate", "*-surface"]));
    }
}
