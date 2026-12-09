using SeraphQoL.Inventory;
using Vintagestory.API.Datastructures;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class ItemMergeIdentityTests
{
    [Fact]
    public void Build_DistinguishesCollectibleIds()
    {
        string crateAged = ItemMergeIdentity.Build("block", 101, null, 0, isPerishable: false);
        string crateOak = ItemMergeIdentity.Build("block", 102, null, 0, isPerishable: false);

        Assert.NotEqual(crateAged, crateOak);
    }

    [Fact]
    public void Build_DistinguishesStackClass()
    {
        string asItem = ItemMergeIdentity.Build("item", 7, null, 0, isPerishable: false);
        string asBlock = ItemMergeIdentity.Build("block", 7, null, 0, isPerishable: false);

        Assert.NotEqual(asItem, asBlock);
    }

    [Fact]
    public void Build_NonPerishableDiffersByDurability()
    {
        string worn = ItemMergeIdentity.Build("item", 42, null, 120, isPerishable: false);
        string fresh = ItemMergeIdentity.Build("item", 42, null, 200, isPerishable: false);

        Assert.NotEqual(worn, fresh);
        Assert.Equal(fresh, ItemMergeIdentity.Build("item", 42, null, 200, isPerishable: false));
    }

    [Fact]
    public void Build_PerishableIgnoresDurability()
    {
        string ripe = ItemMergeIdentity.Build("item", 42, null, 200, isPerishable: true);
        string old = ItemMergeIdentity.Build("item", 42, null, 5, isPerishable: true);

        Assert.Equal(ripe, old);
    }

    [Fact]
    public void Build_PerishableIgnoresTransitionStateButKeepsOtherAttributes()
    {
        var fresh = new TreeAttribute();
        fresh.SetBytes("transitionstate", [1, 2, 3]);
        fresh.SetString("variant", "rye");

        var aged = new TreeAttribute();
        aged.SetBytes("transitionstate", [9, 8, 7]);
        aged.SetString("variant", "rye");

        Assert.Equal(
            ItemMergeIdentity.Build("item", 42, fresh, 0, isPerishable: true),
            ItemMergeIdentity.Build("item", 42, aged, 0, isPerishable: true));

        var otherVariant = new TreeAttribute();
        otherVariant.SetBytes("transitionstate", [1, 2, 3]);
        otherVariant.SetString("variant", "spelt");

        Assert.NotEqual(
            ItemMergeIdentity.Build("item", 42, fresh, 0, isPerishable: true),
            ItemMergeIdentity.Build("item", 42, otherVariant, 0, isPerishable: true));
    }

    [Fact]
    public void Build_PerishableIgnoresTemperature()
    {
        var warm = new TreeAttribute();
        warm.SetFloat("temperature", 80f);
        warm.SetString("variant", "rye");

        var cold = new TreeAttribute();
        cold.SetFloat("temperature", 5f);
        cold.SetString("variant", "rye");

        Assert.Equal(
            ItemMergeIdentity.Build("block", 77, warm, 0, isPerishable: true),
            ItemMergeIdentity.Build("block", 77, cold, 0, isPerishable: true));
    }

    [Fact]
    public void Build_IgnoresTemperatureForNonPerishables()
    {
        var hotNugget = new TreeAttribute();
        hotNugget.SetFloat("temperature", 800f);

        var coldNugget = new TreeAttribute();
        coldNugget.SetFloat("temperature", 20f);

        Assert.Equal(
            ItemMergeIdentity.Build("item", 55, hotNugget, 0, isPerishable: false),
            ItemMergeIdentity.Build("item", 55, coldNugget, 0, isPerishable: false));
    }

    [Theory]
    [InlineData("nugget-copper")]
    [InlineData("metalbit-bronze")]
    [InlineData("ingot-copper")]
    [InlineData("metalplate-iron")]
    [InlineData("nails-iron")]
    [InlineData("pickaxehead-copper")]
    [InlineData("axehead-bronze")]
    [InlineData("shovelhead-iron")]
    [InlineData("hoehead-steel")]
    [InlineData("hammerhead-tinbronze")]
    [InlineData("chiselhead-iron")]
    [InlineData("sawblade-iron")]
    [InlineData("spearhead-iron")]
    [InlineData("arrowhead-bronze")]
    [InlineData("chain-iron")]
    public void Build_MetalItemShapesIgnoreTemperatureForNonPerishables(string itemType)
    {
        var hot = new TreeAttribute();
        hot.SetString("type", itemType);
        hot.SetFloat("temperature", 900f);

        var cold = new TreeAttribute();
        cold.SetString("type", itemType);
        cold.SetFloat("temperature", 25f);

        string hotKey = ItemMergeIdentity.Build("item", 55, hot, 0, isPerishable: false);
        string coldKey = ItemMergeIdentity.Build("item", 55, cold, 0, isPerishable: false);

        Assert.Equal(hotKey, coldKey);

        var otherType = new TreeAttribute();
        otherType.SetString("type", itemType + "-variant");
        otherType.SetFloat("temperature", 900f);

        Assert.NotEqual(hotKey, ItemMergeIdentity.Build("item", 55, otherType, 0, isPerishable: false));
    }

    [Fact]
    public void Build_DistinguishesVariantAttributesForNonPerishables()
    {
        var oak = new TreeAttribute();
        oak.SetString("type", "wood-oak");

        var pine = new TreeAttribute();
        pine.SetString("type", "wood-pine");

        Assert.NotEqual(
            ItemMergeIdentity.Build("block", 101, oak, 0, isPerishable: false),
            ItemMergeIdentity.Build("block", 101, pine, 0, isPerishable: false));
    }

    [Fact]
    public void Build_IsIndependentOfAttributeInsertionOrder()
    {
        var first = new TreeAttribute();
        first.SetString("type", "wood-oak");
        first.SetString("label", "keeps");
        first.SetInt("durability", 50);

        var second = new TreeAttribute();
        second.SetInt("durability", 50);
        second.SetString("label", "keeps");
        second.SetString("type", "wood-oak");

        Assert.Equal(
            ItemMergeIdentity.Build("block", 101, first, 50, isPerishable: false),
            ItemMergeIdentity.Build("block", 101, second, 50, isPerishable: false));
    }
}
