using SeraphQoL.StackSizes;
using Xunit;
using static SeraphQoL.Tests.StackSizeFixture;

namespace SeraphQoL.Tests;

public sealed class StackSizeClassifierTests
{
    [Theory]
    [InlineData("game:pickaxe-copper", 1, false, 250, true, false, false, false, "ItemPickaxe")]
    [InlineData("game:armor-body-chain-iron", 1, false, 900, false, false, false, true, "ItemWearable")]
    [InlineData("game:waterportion", 100, false, 0, false, true, false, false, "ItemLiquidPortion")]
    [InlineData("game:miningbag", 1, false, 0, false, false, true, false, "ItemBag")]
    [InlineData("game:skep-populated-east", 1, true, 0, false, false, false, false, "BlockSkep")]
    [InlineData("game:bowl-meal", 1, true, 0, false, false, false, false, "BlockMeal")]
    public void Classifier_ProtectsToolsArmorLiquidsBackpacksPopulatedSkepsAndMeals(
        string code,
        int vanillaMaxStack,
        bool isBlock,
        int durability,
        bool hasTool,
        bool isLiquid,
        bool isBackpack,
        bool isWearable,
        string className)
    {
        var classifier = new StackSizeClassifier();
        StackCollectibleDescriptor item = MakeItem(
            code,
            vanillaMaxStack: vanillaMaxStack,
            isBlock: isBlock,
            durability: durability,
            hasTool: hasTool,
            isLiquid: isLiquid,
            isBackpack: isBackpack,
            isWearable: isWearable,
            className: className);

        Assert.Equal(StackCategory.ProtectedSingle, classifier.Classify(item));
    }

    [Theory]
    [InlineData("game:cobblestone-granite", 64, true, false, false, false, "Block", StackCategory.BuildingBlocks)]
    [InlineData("game:plank-oak", 64, false, false, false, false, "Item", StackCategory.BuildingBlocks)]
    [InlineData("game:ingot-copper", 16, false, false, false, false, "ItemIngot", StackCategory.ResourcesAndMetals)]
    [InlineData("game:nugget-nativecopper", 128, false, false, false, false, "ItemNugget", StackCategory.ResourcesAndMetals)]
    [InlineData("game:redmeat-raw", 64, false, true, false, false, "Item", StackCategory.FoodAndAgriculture)]
    [InlineData("game:seeds-spelt", 64, false, false, false, false, "ItemPlantableSeed", StackCategory.FoodAndAgriculture)]
    [InlineData("game:barrel", 1, true, false, false, false, "BlockBarrel", StackCategory.Containers)]
    [InlineData("game:woodbucket", 1, true, false, false, false, "BlockBucket", StackCategory.Containers)]
    [InlineData("game:bed-wood-head-north", 1, true, false, false, false, "BlockBed", StackCategory.FurnitureAndUtility)]
    [InlineData("game:quern-granite", 1, true, false, false, false, "BlockQuern", StackCategory.FurnitureAndUtility)]
    [InlineData("game:clothes-upperbody-raw-linen-shirt", 1, false, false, false, true, "ItemWearable", StackCategory.Clothing)]
    public void Classifier_AssignsExpectedCategoriesForCoreItems(
        string code,
        int vanillaMaxStack,
        bool isBlock,
        bool hasNutrition,
        bool isBackpack,
        bool isWearable,
        string className,
        StackCategory expected)
    {
        var classifier = new StackSizeClassifier();
        StackCollectibleDescriptor item = MakeItem(
            code,
            vanillaMaxStack: vanillaMaxStack,
            isBlock: isBlock,
            hasNutrition: hasNutrition,
            isBackpack: isBackpack,
            isWearable: isWearable,
            className: className);

        Assert.Equal(expected, classifier.Classify(item));
    }
}
