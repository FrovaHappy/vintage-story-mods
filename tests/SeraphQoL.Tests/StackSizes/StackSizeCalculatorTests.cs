using SeraphQoL.Config;
using SeraphQoL.Policy;
using SeraphQoL.StackSizes;
using Vintagestory.API.Common;
using Xunit;
using static SeraphQoL.Tests.StackSizeFixture;

namespace SeraphQoL.Tests;

public sealed class StackSizeCalculatorTests
{
    [Theory]
    [InlineData(1, false)]
    [InlineData(64, false)]
    [InlineData(65, true)]
    public void ReturningToVanillaChecksActualQuantity(int quantity, bool blocked)
    {
        var item = new Item { Code = new AssetLocation("game:butterfly-dead-acmonbluefemale"), MaxStackSize = 64 };
        StackSizeBaseMaxCache.GetOrCapture(item);
        StackSizeBaseMaxCache.ApplyLimit(item, 128);
        var stack = new ItemStack(item, quantity);
        var service = new StackSizeAssetsService();
        Assert.Equal(blocked, service.WouldOverflow(stack, PolicyFor(StackSizePreset.Vanilla), out int target));
        Assert.Equal(64, target);
        Assert.Equal(quantity, stack.StackSize);
        Assert.Equal(128, item.MaxStackSize);
    }

    [Fact]
    public void LiveLimitPreservesExternalIncreaseButDetectsOwnReduction()
    {
        var item = new Item { MaxStackSize = 64 };
        StackSizeBaseMaxCache.GetOrCapture(item);
        item.MaxStackSize = 512;
        Assert.Equal(512, StackSizeBaseMaxCache.ResolveLimit(item, 128));
        StackSizeBaseMaxCache.ApplyLimit(item, 1024);
        Assert.Equal(1024, item.MaxStackSize);
        Assert.Equal(512, StackSizeBaseMaxCache.ResolveLimit(item, 128));
        Assert.Equal(64, StackSizeBaseMaxCache.GetOrCapture(item));
    }

    [Theory]
    [InlineData("game:stone-granite")]
    [InlineData("game:barrel")]
    public void ExpansionCapDoesNotShrinkLargerBaseStacks(string code)
    {
        var calculator = new StackSizeCalculator();
        Assert.Equal(1024, calculator.CalculateTargetMaxStackSize(
            MakeItem(code, 1024), PolicyFor(StackSizePreset.P1nksBalanced)));
    }

    [Fact]
    public void Calculator_WhenVanillaOrDisabled_PreservesOriginalMaxStackSizes()
    {
        var calculator = new StackSizeCalculator();
        StackPolicy policy = PolicyFor(StackSizePreset.Vanilla);

        Assert.False(policy.Enabled);
        Assert.Equal(64, calculator.CalculateTargetMaxStackSize(MakeItem("game:cobblestone-granite", 64, isBlock: true), policy));
        Assert.Equal(1, calculator.CalculateTargetMaxStackSize(MakeItem("game:barrel", 1, isBlock: true, className: "BlockBarrel"), policy));
        Assert.Equal(16, calculator.CalculateTargetMaxStackSize(MakeItem("game:ingot-copper", 16), policy));
    }

    [Fact]
    public void Calculator_P1nksBalanced_ScalesStackablesAndCapsContainersAndClothingSafely()
    {
        var calculator = new StackSizeCalculator();
        StackPolicy policy = PolicyFor(StackSizePreset.P1nksBalanced);

        Assert.Equal(128, calculator.CalculateTargetMaxStackSize(MakeItem("game:cobblestone-granite", 64, isBlock: true), policy));
        Assert.Equal(32, calculator.CalculateTargetMaxStackSize(MakeItem("game:ingot-copper", 16), policy));
        Assert.Equal(128, calculator.CalculateTargetMaxStackSize(MakeItem("game:redmeat-raw", 64, hasNutrition: true), policy));
        Assert.Equal(256, calculator.CalculateTargetMaxStackSize(MakeItem("game:nugget-nativecopper", 128), policy));
        Assert.Equal(policy.EmptyContainersMaxStack, calculator.CalculateTargetMaxStackSize(MakeItem("game:barrel", 1, isBlock: true, className: "BlockBarrel"), policy));
        Assert.Equal(policy.FurnitureUtilityMaxStack, calculator.CalculateTargetMaxStackSize(MakeItem("game:bed-wood-head-north", 1, isBlock: true, className: "BlockBed"), policy));
        Assert.Equal(policy.ClothingMaxStack, calculator.CalculateTargetMaxStackSize(MakeItem("game:clothes-upperbody-linen", 1, isWearable: true, className: "ItemWearable"), policy));

        // Protected items must stay at vanilla
        Assert.Equal(1, calculator.CalculateTargetMaxStackSize(MakeItem("game:pickaxe-copper", 1, durability: 250, hasTool: true, className: "ItemPickaxe"), policy));
        Assert.Equal(100, calculator.CalculateTargetMaxStackSize(MakeItem("game:waterportion", 100, isLiquid: true, className: "ItemLiquidPortion"), policy));
        Assert.Equal(1, calculator.CalculateTargetMaxStackSize(MakeItem("game:miningbag", 1, isBackpack: true, className: "ItemBag"), policy));
        Assert.Equal(1, calculator.CalculateTargetMaxStackSize(MakeItem("game:skep-populated-east", 1, isBlock: true, className: "BlockSkep"), policy));
    }

    [Fact]
    public void Calculator_ConservativeFlag_KeepsUnstackableContainersFurnitureAndClothingAtOne()
    {
        var cfg = new SeraphQoLServerConfig();
        cfg.ApplyStackPreset(StackSizePreset.P1nksBalanced);
        cfg.AllowUnstackableContainersAndFurniture = false;
        StackPolicy policy = PolicyBuilder.Build(cfg, 1).Stacks;
        var calculator = new StackSizeCalculator();

        Assert.Equal(1, calculator.CalculateTargetMaxStackSize(MakeItem("game:barrel", 1, isBlock: true, className: "BlockBarrel"), policy));
        Assert.Equal(1, calculator.CalculateTargetMaxStackSize(MakeItem("game:bed-wood-head-north", 1, isBlock: true, className: "BlockBed"), policy));
        Assert.Equal(1, calculator.CalculateTargetMaxStackSize(MakeItem("game:clothes-upperbody-linen", 1, isWearable: true, className: "ItemWearable"), policy));
        Assert.Equal(128, calculator.CalculateTargetMaxStackSize(MakeItem("game:cobblestone-granite", 64, isBlock: true), policy));
    }

    [Fact]
    public void BaseMaxCache_CapturesVanillaOnceAndKeepsP1nksIdempotent()
    {
        var collectible = new Item { MaxStackSize = 64 };
        var calculator = new StackSizeCalculator();
        StackPolicy p1nks = PolicyFor(StackSizePreset.P1nksBalanced);

        int vanillaMax = StackSizeBaseMaxCache.GetOrCapture(collectible);
        collectible.MaxStackSize = calculator.CalculateTargetMaxStackSize(
            MakeItem("game:cobblestone-granite", vanillaMax, isBlock: true),
            p1nks);

        Assert.Equal(128, collectible.MaxStackSize);

        int vanillaAfterApply = StackSizeBaseMaxCache.GetOrCapture(collectible);
        int targetAfterApply = calculator.CalculateTargetMaxStackSize(
            MakeItem("game:cobblestone-granite", vanillaAfterApply, isBlock: true),
            p1nks);

        Assert.Equal(64, vanillaAfterApply);
        Assert.Equal(128, targetAfterApply);
    }

    [Fact]
    public void Calculator_RespectsBlacklistOverridesAndCap()
    {
        var cfg = new SeraphQoLServerConfig();
        cfg.ApplyStackPreset(StackSizePreset.Builder4x);
        cfg.MaxStackSizeCap = 300;
        cfg.StackSizeBlacklist.Add("game:cobblestone-*");
        cfg.StackSizeOverrides["game:ingot-*"] = 48;
        cfg.StackSizeOverrides["game:ingot-gold"] = 12;
        cfg.StackSizeOverrides["game:nugget-*"] = 999;

        StackPolicy policy = PolicyBuilder.Build(cfg, 1).Stacks;
        var calculator = new StackSizeCalculator();

        // Blacklist keeps vanilla
        Assert.Equal(64, calculator.CalculateTargetMaxStackSize(MakeItem("game:cobblestone-granite", 64, isBlock: true), policy));
        // Exact override wins over wildcard override
        Assert.Equal(12, calculator.CalculateTargetMaxStackSize(MakeItem("game:ingot-gold", 16), policy));
        Assert.Equal(48, calculator.CalculateTargetMaxStackSize(MakeItem("game:ingot-copper", 16), policy));
        // Cap limits scaled and overridden items
        Assert.Equal(300, calculator.CalculateTargetMaxStackSize(MakeItem("game:nugget-nativecopper", 128), policy));
        Assert.Equal(256, calculator.CalculateTargetMaxStackSize(MakeItem("game:plank-oak", 64), policy));
    }
}
