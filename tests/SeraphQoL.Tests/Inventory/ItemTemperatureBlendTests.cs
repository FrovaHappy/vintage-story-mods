using SeraphQoL.Inventory;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class ItemTemperatureBlendTests
{
    [Fact]
    public void Average_UsesQuantityWeightedMean()
    {
        float blended = ItemTemperatureBlend.Average(currentTemp: 800f, currentQty: 3, addedTemp: 20f, addedQty: 1);

        Assert.Equal(605f, blended, 3);
    }

    [Fact]
    public void Average_EqualQuantitiesAveragesHalfway()
    {
        float blended = ItemTemperatureBlend.Average(currentTemp: 800f, currentQty: 1, addedTemp: 20f, addedQty: 1);

        Assert.Equal(410f, blended, 3);
    }

    [Fact]
    public void Average_AddedQuantityZeroKeepsCurrentTemperature()
    {
        float blended = ItemTemperatureBlend.Average(currentTemp: 300f, currentQty: 5, addedTemp: 900f, addedQty: 0);

        Assert.Equal(300f, blended, 3);
    }
}
