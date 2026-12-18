using SeraphQoL.Handbook;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class HandbookLayoutTests
{
    [Fact]
    public void RecipeGridBounds_AlignsOnRightAndBottomEdgesOf3x3Grid()
    {
        var bounds = new RecipeGridBounds(width: 2, height: 2, outerSize: 3);

        // Inner slot 0 placed at outer slot 4 (row 1, col 1) -> occupies cols 1..2, rows 1..2
        Assert.True(bounds.TryAlign(outerIndex: 4, innerIndex: 0));
        Assert.Equal(1, bounds.XPos);
        Assert.Equal(1, bounds.YPos);
        Assert.False(bounds.Contains(0));
        Assert.True(bounds.Contains(4));
        Assert.True(bounds.Contains(8));
        Assert.Equal(3, bounds.ToInnerIndex(8));

        // Inner slot 0 cannot be placed at outer slot 8 (would overflow 3x3)
        Assert.False(bounds.TryAlign(outerIndex: 8, innerIndex: 0));
    }

    [Fact]
    public void HandbookFillButton_ComputeNextOffsetX_AdvancesPastButtonColumnForLastButtonOnly()
    {
        double gridEndOffsetX = 160.0;
        double buttonX = gridEndOffsetX - 3.0;
        double buttonWidth = 24.0;
        double rightGap = 4.0;

        double afterFirstButton = HandbookFillButtonComponent.ComputeNextOffsetX(
            gridEndOffsetX, buttonX, buttonWidth, rightGap, advanceCursor: false);
        double afterSecondButton = HandbookFillButtonComponent.ComputeNextOffsetX(
            afterFirstButton, buttonX, buttonWidth, rightGap, advanceCursor: true);

        Assert.Equal(gridEndOffsetX, afterFirstButton);
        Assert.True(afterSecondButton >= buttonX + buttonWidth + rightGap);
        Assert.Equal(185.0, afterSecondButton);
    }
}
