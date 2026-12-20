using SeraphQoL.Patches;
using Vintagestory.GameContent;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class HarvestTraceTests
{
    [Theory]
    [InlineData(typeof(ItemKnife), "OnHeldInteractStart")]
    [InlineData(typeof(ItemKnife), "OnHeldInteractStop")]
    [InlineData(typeof(ItemKnife), "OnHeldInteractCancel")]
    [InlineData(typeof(EntityBehaviorHarvestable), "SetHarvested")]
    public void TraceOnlyReadsExistingArguments(Type target, string name)
    {
        var original = target.GetMethod(name)!;
        var observer = typeof(SeraphQoLCommonPatches).GetMethod("Trace" + name);
        Assert.NotNull(observer);
        Assert.Equal(typeof(void), observer.ReturnType);
        foreach (var arg in observer.GetParameters())
        {
            Assert.False(arg.ParameterType.IsByRef);
            var expected = arg.Name == "__instance" ? target :
                original.GetParameters().Single(p => p.Name == arg.Name).ParameterType;
            Assert.Equal(expected.GetElementType() ?? expected, arg.ParameterType);
        }
    }
}
