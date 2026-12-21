using SeraphQoL.Config;
using SeraphQoL.Visuals;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class InteractionIndicatorTests
{
    private readonly SeraphQoLClientConfig config = new();

    [Fact]
    public void ProjectRotatedTorsoAndIncludeHindquarters()
    {
        float[] pose = [0, 1, 0, 0, -1, 0, 0, 0, 0, 0, 1, 0, 2, -1, 3, 1];
        var bounds = new IndicatorBounds();
        for (int i = 0; i < 8; i++)
        {
            var p = InteractionIndicator.Corner(pose, 8, 16, 4, i);
            bounds.Include(p.X, -p.Y - p.Z);
        }
        Assert.Equal(1.5, bounds.Center);
        Assert.Equal(-2.75, bounds.Top);
        bounds.Include(3, -2);
        Assert.Equal(2, bounds.Center);
        Assert.Equal(-2.75, bounds.Top);
    }

    [Theory]
    [InlineData(24)]
    [InlineData(96)]
    public void WarningStartsBelowCrosshairRegardlessOfHeight(int height)
    {
        Assert.Equal(496, InteractionIndicator.WarningBottom(930, height, 31) - height);
    }

    [Fact]
    public void DisplaySettingsStayWithinBounds()
    {
        config.InteractionSize = 100;
        config.InteractionOpacity = -1;
        config.Normalize();
        Assert.Equal(48, config.InteractionSize);
        Assert.Equal(20, config.InteractionOpacity);
        config.InteractionWarnings = false;
        Assert.False(InteractionIndicator.Plan(config, true, true, false, 0, 0).Warning);
    }

    [Fact]
    public void GearTakesPriorityBeforeUse()
    {
        var preview = InteractionIndicator.Plan(config, true, true, false, 0, 0);
        Assert.True(preview.Visible && preview.Warning && preview.Gear);
        Assert.Equal(0, preview.Progress);
        var untargeted = InteractionIndicator.Plan(config, false, true, false, 0, 0);
        Assert.True(untargeted.Visible && untargeted.Warning);
        Assert.Equal(0, untargeted.Progress);
        Assert.False(InteractionIndicator.Plan(config, false, false, false, 0, 0).Visible);
        config.InteractionWarningsOnly = true;
        Assert.True(InteractionIndicator.Plan(config, false, true, false, 0, 0).Visible);
        config.InteractionWarnings = false;
        Assert.False(InteractionIndicator.Plan(config, false, true, false, 0, 0).Visible);
    }

    [Fact]
    public void GearInUseDoesNotRequireTarget()
    {
        var active = InteractionIndicator.Plan(config, false, true, true, 975, 4);
        Assert.True(active.Visible);
        Assert.Equal(.5f, active.Progress, 3);
    }

    [Fact]
    public void ReleaseImmediatelyRestoresPreview()
    {
        Assert.Equal(.25f, InteractionIndicator.Plan(config, true, false, true, 500, 2).Progress);
        Assert.Equal(0, InteractionIndicator.Plan(config, true, false, false, 500, 2).Progress);
        Assert.False(InteractionIndicator.Plan(config, false, false, true, 500, 2).Visible);
    }

    [Fact]
    public void WarningsOnlyHidesHarvestAndRespectsMasterSwitch()
    {
        config.InteractionWarningsOnly = true;
        Assert.False(InteractionIndicator.Plan(config, true, false, true, 500, 2).Visible);
        Assert.True(InteractionIndicator.Plan(config, true, true, true, 500, 2).Visible);
        config.EnableInteractionIndicator = false;
        Assert.False(InteractionIndicator.Plan(config, true, true, true, 500, 2).Visible);
    }

    [Fact]
    public void ProgressIsBoundedAndOptional()
    {
        Assert.Equal(1, InteractionIndicator.Plan(config, true, false, true, 5000, 2).Progress);
        Assert.Equal(0, InteractionIndicator.Plan(config, true, false, true, 5000, 0).Progress);
        config.InteractionProgress = false;
        Assert.Equal(0, InteractionIndicator.Plan(config, true, true, true, 500, 2).Progress);
    }
}
