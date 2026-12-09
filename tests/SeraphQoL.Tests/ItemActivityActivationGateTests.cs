using SeraphQoL.Client;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class ItemActivityActivationGateTests
{
    [Theory]
    [InlineData(true, true, ItemActivityActivation.AlreadyActive)]
    [InlineData(true, false, ItemActivityActivation.Activate)]
    [InlineData(false, true, ItemActivityActivation.Deactivate)]
    [InlineData(false, false, ItemActivityActivation.StayInactive)]
    public void Decide_MapsEnabledAndActiveToExpectedAction(bool enabled, bool isActive, ItemActivityActivation expected)
    {
        Assert.Equal(expected, ItemActivityActivationGate.Decide(enabled, isActive));
    }
}
