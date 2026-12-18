using SeraphQoL.Backpacks;
using SeraphQoL.Config;
using SeraphQoL.Policy;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class BackpackCapacityTests
{
    private static BackpackCollectibleDescriptor MakeBag(
        string code,
        int baseSlots,
        bool hasRestrictedStorageFlags = false,
        bool hasStorageTags = false,
        string className = "Item")
    {
        return new BackpackCollectibleDescriptor(
            Code: code,
            ClassName: className,
            BaseQuantitySlots: baseSlots,
            HasRestrictedStorageFlags: hasRestrictedStorageFlags,
            HasStorageTags: hasStorageTags);
    }

    private static BackpackPolicy PolicyFor(BackpackPreset preset)
    {
        var cfg = new SeraphQoLServerConfig();
        cfg.ApplyBackpackPreset(preset);
        return PolicyBuilder.Build(cfg, 1).Backpacks;
    }

    [Theory]
    [InlineData("game:glider", 2, false, false, "ItemGlider", BackpackCategory.Excluded)]
    [InlineData("game:backpack-normal", 6, false, false, "Item", BackpackCategory.StandardBackpacks)]
    [InlineData("game:backpack-sturdy", 8, false, false, "Item", BackpackCategory.StandardBackpacks)]
    [InlineData("game:basket-normal-reed", 3, false, false, "Item", BackpackCategory.StandardBackpacks)]
    [InlineData("game:hunterbackpack", 4, false, false, "Item", BackpackCategory.StandardBackpacks)]
    [InlineData("game:linensack", 5, false, false, "Item", BackpackCategory.StandardBackpacks)]
    [InlineData("game:miningbag", 12, true, false, "Item", BackpackCategory.SpecializedBags)]
    [InlineData("game:quiver", 10, true, false, "Item", BackpackCategory.SpecializedBags)]
    [InlineData("butchering:butcherybag-leather", 5, false, false, "Item", BackpackCategory.SpecializedBags)]
    [InlineData("lumbersling:woodpack_8", 8, false, false, "Item", BackpackCategory.SpecializedBags)]
    [InlineData("wildcrafttree:foragebasket", 10, false, false, "Item", BackpackCategory.SpecializedBags)]
    [InlineData("game:hoovedwearables-lowerbackside-saddlebags1", 16, false, false, "Item", BackpackCategory.Saddlebags)]
    [InlineData("game:hoovedwearables-lowerbackside-saddlebags2", 20, false, false, "Item", BackpackCategory.Saddlebags)]
    [InlineData("ithaniabackpacks:ithanialeather", 8, false, false, "Item", BackpackCategory.ModdedBackpacks)]
    [InlineData("theremnants:wickerpack", 5, false, false, "Item", BackpackCategory.ModdedBackpacks)]
    [InlineData("immersivebackpacks:hunterbackpack-right", 4, false, false, "Item", BackpackCategory.ModdedBackpacks)]
    public void Classifier_CategorizesVanillaSpecializedSaddlebagsAndModdedBackpacks(
        string code,
        int baseSlots,
        bool hasRestrictedStorageFlags,
        bool hasStorageTags,
        string className,
        BackpackCategory expected)
    {
        var classifier = new BackpackClassifier();
        BackpackCollectibleDescriptor bag = MakeBag(code, baseSlots, hasRestrictedStorageFlags, hasStorageTags, className);

        Assert.Equal(expected, classifier.Classify(bag));
    }

    [Fact]
    public void Calculator_WhenVanillaOrDisabled_PreservesBaseSlots()
    {
        var calculator = new BackpackCapacityCalculator();
        BackpackPolicy policy = PolicyFor(BackpackPreset.Vanilla);

        Assert.False(policy.Enabled);
        Assert.Equal(6, calculator.CalculateTargetSlots(MakeBag("game:backpack-normal", 6), policy));
        Assert.Equal(16, calculator.CalculateTargetSlots(MakeBag("game:hoovedwearables-lowerbackside-saddlebags1", 16), policy));
        Assert.Equal(20, calculator.CalculateTargetSlots(MakeBag("game:hoovedwearables-lowerbackside-saddlebags2", 20), policy));
        Assert.Equal(5, calculator.CalculateTargetSlots(MakeBag("butchering:butcherybag-leather", 5), policy));
    }

    [Fact]
    public void AssetsService_SharesCapturedBaseCapacityAcrossClientAndServerInstances()
    {
        const string code = "test:shared-backpack-baseline";
        var serverService = new BackpackAssetsService();
        var clientService = new BackpackAssetsService();
        var calculator = new BackpackCapacityCalculator();
        BackpackPolicy policy = PolicyFor(BackpackPreset.BiggerBackpacks2x);

        int baseSlots = serverService.GetBaseQuantitySlots(code, 6);
        int serverTarget = calculator.CalculateTargetSlots(MakeBag(code, baseSlots), policy);
        int clientBaseSlots = clientService.GetBaseQuantitySlots(code, serverTarget);

        Assert.Equal(12, serverTarget);
        Assert.Equal(6, clientBaseSlots);
        Assert.Equal(12, calculator.CalculateTargetSlots(MakeBag(code, clientBaseSlots), policy));
    }

    [Fact]
    public void Calculator_BiggerBackpacks2x_DoublesVanillaSaddlebagsAndModdedBagsAndExcludesGlider()
    {
        var calculator = new BackpackCapacityCalculator();
        BackpackPolicy policy = PolicyFor(BackpackPreset.BiggerBackpacks2x);

        Assert.Equal(6, calculator.CalculateTargetSlots(MakeBag("game:basket-normal-reed", 3), policy));
        Assert.Equal(8, calculator.CalculateTargetSlots(MakeBag("game:hunterbackpack", 4), policy));
        Assert.Equal(10, calculator.CalculateTargetSlots(MakeBag("game:linensack", 5), policy));
        Assert.Equal(12, calculator.CalculateTargetSlots(MakeBag("game:backpack-normal", 6), policy));
        Assert.Equal(16, calculator.CalculateTargetSlots(MakeBag("game:backpack-sturdy", 8), policy));
        Assert.Equal(24, calculator.CalculateTargetSlots(MakeBag("game:miningbag", 12, hasRestrictedStorageFlags: true), policy));
        Assert.Equal(28, calculator.CalculateTargetSlots(MakeBag("game:miningbagsturdy", 14, hasRestrictedStorageFlags: true), policy));
        Assert.Equal(20, calculator.CalculateTargetSlots(MakeBag("game:quiver", 10, hasRestrictedStorageFlags: true), policy));
        Assert.Equal(32, calculator.CalculateTargetSlots(MakeBag("game:hoovedwearables-lowerbackside-saddlebags1", 16), policy));
        Assert.Equal(40, calculator.CalculateTargetSlots(MakeBag("game:hoovedwearables-lowerbackside-saddlebags2", 20), policy));
        Assert.Equal(10, calculator.CalculateTargetSlots(MakeBag("butchering:butcherybag-leather", 5), policy));
        Assert.Equal(16, calculator.CalculateTargetSlots(MakeBag("ithaniabackpacks:ithanialeather", 8), policy));
        Assert.Equal(2, calculator.CalculateTargetSlots(MakeBag("game:glider", 2, className: "ItemGlider"), policy));
    }

    [Fact]
    public void Calculator_AppliesCategoryMultipliersBlacklistOverridesAndCap()
    {
        var cfg = new SeraphQoLServerConfig();
        cfg.ApplyBackpackPreset(BackpackPreset.Balanced15x);
        cfg.StandardBackpacksMultiplier = 2.0;
        cfg.SpecializedBagsMultiplier = 1.5;
        cfg.SaddlebagsMultiplier = 2.5;
        cfg.ModdedBackpacksMultiplier = 1.5;
        cfg.MaxBackpackSlotsCap = 36;
        cfg.BackpackBlacklist.Add("game:basket-*");
        cfg.BackpackOverrides["ithaniabackpacks:*"] = 22;
        cfg.BackpackOverrides["ithaniabackpacks:ithanialeather"] = 18;
        cfg.BackpackOverrides["game:glider"] = 4;

        BackpackPolicy policy = PolicyBuilder.Build(cfg, 1).Backpacks;
        var calculator = new BackpackCapacityCalculator();

        Assert.Equal(3, calculator.CalculateTargetSlots(MakeBag("game:basket-normal-reed", 3), policy));
        Assert.Equal(12, calculator.CalculateTargetSlots(MakeBag("game:backpack-normal", 6), policy));
        Assert.Equal(18, calculator.CalculateTargetSlots(MakeBag("game:miningbag", 12, hasRestrictedStorageFlags: true), policy));
        Assert.Equal(36, calculator.CalculateTargetSlots(MakeBag("game:hoovedwearables-lowerbackside-saddlebags1", 16), policy));
        Assert.Equal(18, calculator.CalculateTargetSlots(MakeBag("ithaniabackpacks:ithanialeather", 8), policy));
        Assert.Equal(22, calculator.CalculateTargetSlots(MakeBag("ithaniabackpacks:ithaniasturdy", 10), policy));
        Assert.Equal(4, calculator.CalculateTargetSlots(MakeBag("game:glider", 2, className: "ItemGlider"), policy));
    }
}
