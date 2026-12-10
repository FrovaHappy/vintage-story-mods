using SeraphQoL.Policy;
using Vintagestory.API.Common;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class PolicyApplyPipelineTests
{
    private sealed class FakePolicyModule : IPolicyModule
    {
        private int _baseline = 10;

        public string ModuleId => "fake";
        public int BaselineCaptureCount { get; private set; }
        public int ApplyCount { get; private set; }
        public int Value { get; private set; }

        public void CaptureBaseline(ICoreAPI api)
        {
            BaselineCaptureCount++;
            Value = _baseline;
        }

        public void Apply(ICoreAPI api, SharedPolicy policy, PolicyOwnership ownership)
        {
            ApplyCount++;
            Value = policy.Stacks.Enabled ? 99 : _baseline;
        }
    }

    [Fact]
    public void Apply_ServerCapturesBaselineOnceAndAppliesEveryModule()
    {
        var module = new FakePolicyModule();
        var pipeline = new PolicyApplyPipeline([module]);
        SharedPolicy enabled = SharedPolicy.Vanilla with
        {
            Stacks = StackPolicy.Vanilla with { Enabled = true }
        };

        Assert.True(pipeline.Apply(null!, enabled, PolicyOwnership.Server));
        Assert.True(pipeline.Apply(null!, enabled, PolicyOwnership.Server));

        Assert.Equal(1, module.BaselineCaptureCount);
        Assert.Equal(2, module.ApplyCount);
        Assert.Equal(99, module.Value);
        Assert.True(pipeline.BaselineCaptured);
    }

    [Fact]
    public void Apply_DedicatedClientAppliesAssets()
    {
        var module = new FakePolicyModule();
        var pipeline = new PolicyApplyPipeline([module]);

        Assert.True(pipeline.Apply(null!, SharedPolicy.Vanilla, PolicyOwnership.DedicatedClient));
        Assert.Equal(1, module.ApplyCount);
    }

    [Fact]
    public void Apply_SinglePlayerClientSkipsBaselineAndModules()
    {
        var module = new FakePolicyModule();
        var pipeline = new PolicyApplyPipeline([module]);

        Assert.False(pipeline.Apply(null!, SharedPolicy.Vanilla, PolicyOwnership.SinglePlayerClient));
        Assert.Equal(0, module.BaselineCaptureCount);
        Assert.Equal(0, module.ApplyCount);
        Assert.False(pipeline.BaselineCaptured);
    }

    [Fact]
    public void Apply_VanillaRestoresCapturedBaseline()
    {
        var module = new FakePolicyModule();
        var pipeline = new PolicyApplyPipeline([module]);
        SharedPolicy enabled = SharedPolicy.Vanilla with
        {
            Stacks = StackPolicy.Vanilla with { Enabled = true }
        };

        pipeline.Apply(null!, enabled, PolicyOwnership.Server);
        Assert.Equal(99, module.Value);

        pipeline.Apply(null!, SharedPolicy.Vanilla, PolicyOwnership.Server);
        Assert.Equal(10, module.Value);
    }
}
