using SeraphQoL.Visuals;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class ResourceParticleTests
{
    [Fact]
    public void ResourceBlockClassifier_MatchesConfiguredCategoriesOnly()
    {
        var allOn = new ResourceParticlesOptions(true, true, true);

        Assert.Equal(ResourceCategory.Resin, ResourceBlockClassifier.Classify("game:log-resin-pine-ud", allOn));
        Assert.Equal(ResourceCategory.None, ResourceBlockClassifier.Classify("game:log-resinharvested-pine-ud", allOn));
        Assert.Equal(ResourceCategory.TerraPreta, ResourceBlockClassifier.Classify("game:soil-compost-none", allOn));
        Assert.Equal(ResourceCategory.MeteoricIron, ResourceBlockClassifier.Classify("game:meteorite-iron", allOn));
        Assert.Equal(ResourceCategory.None, ResourceBlockClassifier.Classify("game:rawclay-fire-verysparse", allOn));

        Assert.Equal(ResourceCategory.None, ResourceBlockClassifier.Classify("game:meteorite-iron", allOn with { MeteoricIron = false }));
    }

    [Fact]
    public void ResourceBlockClassifier_MatchesBuriedLootCategories()
    {
        var allOn = new ResourceParticlesOptions(true, true, true, true, true, true);

        // Ruined chests share their block code with normal chests; they are filtered by position instead.
        Assert.Equal(ResourceCategory.None, ResourceBlockClassifier.Classify("game:chest-north", allOn));
        Assert.Equal(ResourceCategory.None, ResourceBlockClassifier.Classify("game:stationarybasket-east", allOn));
        Assert.Equal(ResourceCategory.None, ResourceBlockClassifier.Classify("game:clutter", allOn));

        Assert.Equal(ResourceCategory.CrackedVessel, ResourceBlockClassifier.Classify("game:lootvessel-ore", allOn));
        Assert.Equal(ResourceCategory.CrackedVessel, ResourceBlockClassifier.Classify("game:lootvessel-seed", allOn));
        Assert.Equal(ResourceCategory.None, ResourceBlockClassifier.Classify("game:clayshattered-normal", allOn));

        Assert.Equal(ResourceCategory.BonySoil, ResourceBlockClassifier.Classify("game:bonysoil", allOn));
        Assert.Equal(ResourceCategory.None, ResourceBlockClassifier.Classify("game:bonysoil-7", allOn));

        Assert.Equal(ResourceCategory.None, ResourceBlockClassifier.Classify("game:lootvessel-ore", allOn with { CrackedVessel = false }));
        Assert.Equal(ResourceCategory.None, ResourceBlockClassifier.Classify("game:bonysoil", allOn with { BonySoil = false }));
    }

    [Theory]
    [InlineData("collapsed1", true)]
    [InlineData("collapsed2", true)]
    [InlineData("collapsed3", true)]
    [InlineData("collapsed4", true)]
    [InlineData("aged", true)]
    [InlineData("aged2", true)]
    [InlineData("chestrubble", true)]
    [InlineData("normal-aged", false)]
    [InlineData("normal-generic", false)]
    [InlineData("reed", false)]
    [InlineData("papyrus", false)]
    [InlineData("vine", false)]
    [InlineData(null, false)]
    public void ResourceParticlesPositionPolicy_MatchesOnlyRuinedChestTypes(string? type, bool expected)
    {
        Assert.Equal(expected, ResourceParticlesPositionPolicy.IsRuinedChestType(type));
    }

    // Sizes used by CreateRisingParticle callers: ruined chest dust/glint,
    // cracked vessel dust (largest)/shards and bony soil dust/flecks.
    [Theory]
    [InlineData(0.18f, 0.04f)]
    [InlineData(0.07f, 0.015f)]
    [InlineData(0.19f, 0.04f)]
    [InlineData(0.08f, 0.02f)]
    public void ResourceParticleRiseCap_WorstCaseEnvelopeRise_StaysWithinCap(float size, float sizeVariance)
    {
        float worst = ResourceParticleRiseCap.WorstCaseEnvelopeRise(size, sizeVariance);

        Assert.InRange(worst, 0f, 1.5f);
        Assert.True(ResourceParticleRiseCap.IsWithinCap(worst));
    }

    [Fact]
    public void ResourceParticleRiseCap_RejectsPreviousHighRisingParticles()
    {
        // Previous envelope (0.55±0.08, 3.6±0.2, 1.0±0.1, size 0.19±0.04) rose ~5 blocks.
        float oldEnvelope = ResourceParticleRiseCap.WorstCaseRise(
            posOffsetY: 0.55f, posOffsetYVariance: 0.08f,
            velocityY: 3.6f, velocityYVariance: 0.2f,
            lifeLength: 1.0f, lifeLengthVariance: 0.1f,
            size: 0.19f, sizeVariance: 0.04f);
        Assert.Equal(5.04f, oldEnvelope, 3);
        Assert.False(ResourceParticleRiseCap.IsWithinCap(oldEnvelope));
    }
}
