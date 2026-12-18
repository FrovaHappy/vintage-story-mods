using SeraphQoL.Config;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class StackSizeConfigTests
{
    [Fact]
    public void ServerConfig_StackSizeDefaultsAreVanilla()
    {
        var cfg = new SeraphQoLServerConfig();

        Assert.Equal(StackSizePreset.Vanilla, cfg.StackSizePreset);
        Assert.False(cfg.EnableStackSizeModifier);
        Assert.Equal(1.0, cfg.GlobalStackMultiplier);
        Assert.Equal(1.0, cfg.BuildingBlocksStackMultiplier);
        Assert.Equal(1.0, cfg.ResourcesStackMultiplier);
        Assert.Equal(1.0, cfg.FoodStackMultiplier);
        Assert.Equal(1.0, cfg.MiscStackMultiplier);
        Assert.False(cfg.AllowUnstackableContainersAndFurniture);
        Assert.Equal(1, cfg.EmptyContainersMaxStack);
        Assert.Equal(1, cfg.FurnitureUtilityMaxStack);
        Assert.Equal(1, cfg.ClothingMaxStack);
        Assert.Equal(512, cfg.MaxStackSizeCap);
    }

    [Fact]
    public void ServerConfig_Normalize_ClampsMultipliersAndCaps()
    {
        var cfg = new SeraphQoLServerConfig
        {
            GlobalStackMultiplier = 999.0,
            BuildingBlocksStackMultiplier = 0.01,
            EmptyContainersMaxStack = 9999,
            ClothingMaxStack = 0,
            MaxStackSizeCap = 999999
        };

        cfg.Normalize();

        Assert.Equal(SeraphQoLServerConfig.MaxStackMultiplier, cfg.GlobalStackMultiplier);
        Assert.Equal(SeraphQoLServerConfig.MinStackMultiplier, cfg.BuildingBlocksStackMultiplier);
        Assert.Equal(SeraphQoLServerConfig.MaxSingleItemMaxStack, cfg.EmptyContainersMaxStack);
        Assert.Equal(SeraphQoLServerConfig.MinSingleItemMaxStack, cfg.ClothingMaxStack);
        Assert.Equal(SeraphQoLServerConfig.MaxStackSizeCapValue, cfg.MaxStackSizeCap);
    }
}
