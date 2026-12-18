using SeraphQoL.Config;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class HandbookConfigTests
{
    [Fact]
    public void ClientConfig_RecipeHelperDefaults()
    {
        var cfg = new SeraphQoLClientConfig();

        Assert.True(cfg.EnableHandbookRecipeHelpers);
        Assert.True(cfg.EnableHandbookVariantScroll);
        Assert.True(cfg.EnableHandbookGridAutoFill);
        Assert.True(cfg.HandbookAutoFillSkipLockedSlots);
        Assert.True(cfg.HandbookAutoFillIncludeOpenChests);
        Assert.True(cfg.ShowHandbookToolWrenchAndDurability);
        Assert.True(cfg.ShowItemMaxStackTooltip);
        Assert.True(cfg.HighlightMissingHandbookIngredients);
        Assert.True(cfg.HandbookSearchNearbyContainers);
        Assert.Equal(6, cfg.HandbookSearchRadius);
    }
}
