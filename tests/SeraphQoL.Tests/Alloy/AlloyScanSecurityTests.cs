using SeraphQoL.Alloy;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class AlloyScanSecurityTests
{
    [Fact]
    public void IsScanAllowed_RequiresFeatureFirepitAndRange()
    {
        Assert.True(AlloyInteractionGuard.IsScanAllowed(true, true, 1.0));
        Assert.False(AlloyInteractionGuard.IsScanAllowed(false, true, 1.0));
        Assert.False(AlloyInteractionGuard.IsScanAllowed(true, false, 1.0));
        Assert.False(AlloyInteractionGuard.IsScanAllowed(true, true, AlloyInteractionGuard.MaxInteractionDistance + 0.01));
    }
}
