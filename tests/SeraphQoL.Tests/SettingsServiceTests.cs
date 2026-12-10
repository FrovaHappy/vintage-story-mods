using SeraphQoL.Config;
using SeraphQoL.Policy;
using Vintagestory.API.Datastructures;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class SettingsServiceTests
{
    [Fact]
    public void Preview_UpdatesDraftWithoutChangingCanonicalPolicyOrPersisting()
    {
        int persisted = 0;
        var service = new SettingsService(
            new SeraphQoLServerConfig(),
            _ => persisted++,
            initialVersion: 3);
        SharedPolicy? published = null;
        service.PolicyChanged += policy => published = policy;

        bool previewed = service.TryPreview(
            nameof(SeraphQoLServerConfig.StoreNearbyRadius),
            new IntAttribute(4));

        Assert.True(previewed);
        Assert.True(service.HasDraftChanges);
        Assert.Equal(4, service.Draft.StoreNearbyRadius);
        Assert.Equal(6, service.Config.StoreNearbyRadius);
        Assert.Equal(6, service.CurrentPolicy.Inventory.StoreNearbyRadius);
        Assert.Equal(3u, service.CurrentPolicy.Version);
        Assert.Null(published);
        Assert.Equal(0, persisted);
    }

    [Fact]
    public void CommitDraft_AppliesNormalizedValuesPersistsOnceAndPublishes()
    {
        int persisted = 0;
        var service = new SettingsService(
            new SeraphQoLServerConfig(),
            _ => persisted++,
            initialVersion: 3);
        SharedPolicy? published = null;
        service.PolicyChanged += policy => published = policy;

        Assert.True(service.TryPreview(
            nameof(SeraphQoLServerConfig.StoreNearbyRadius),
            new IntAttribute(99)));
        Assert.Equal(SeraphQoLServerConfig.MaxStoreNearbyRadius, service.Draft.StoreNearbyRadius);
        Assert.True(service.CommitDraft());

        Assert.False(service.HasDraftChanges);
        Assert.Equal(SeraphQoLServerConfig.MaxStoreNearbyRadius, service.Config.StoreNearbyRadius);
        Assert.Equal(SeraphQoLServerConfig.MaxStoreNearbyRadius, service.CurrentPolicy.Inventory.StoreNearbyRadius);
        Assert.Equal(4u, service.CurrentPolicy.Version);
        Assert.Equal(4u, published?.Version);
        Assert.Equal(1, persisted);
        Assert.False(service.CommitDraft());
    }

    [Fact]
    public void InvalidPreviewDoesNotChangeDraftOrCanonical()
    {
        var service = new SettingsService(new SeraphQoLServerConfig(), initialVersion: 2);

        Assert.False(service.TryPreview("NotAServerSetting", new BoolAttribute(true)));
        Assert.False(service.TryPreview(nameof(SeraphQoLServerConfig.FaunaPreset), null));
        Assert.False(service.HasDraftChanges);
        Assert.Equal(2u, service.CurrentPolicy.Version);
    }

    [Fact]
    public void PreviewPresetExpandsDraftButCanonicalChangesOnlyOnCommit()
    {
        int persisted = 0;
        var service = new SettingsService(
            new SeraphQoLServerConfig(),
            _ => persisted++,
            initialVersion: 0);

        Assert.True(service.TryPreview(
            nameof(SeraphQoLServerConfig.FaunaPreset),
            new StringAttribute("RealisticHunt")));

        Assert.True(service.Draft.EnableFaunaRebalance);
        Assert.Equal(3.5, service.Draft.PredatorHealthMultiplier);
        Assert.False(service.Config.EnableFaunaRebalance);
        Assert.Equal(1.0, service.CurrentPolicy.Fauna.PredatorHealthMultiplier);
        Assert.Equal(0u, service.CurrentPolicy.Version);
        Assert.Equal(0, persisted);

        Assert.True(service.CommitDraft());

        Assert.True(service.Config.EnableFaunaRebalance);
        Assert.Equal(3.5, service.Config.PredatorHealthMultiplier);
        Assert.True(service.CurrentPolicy.Fauna.Enabled);
        Assert.Equal(3.5, service.CurrentPolicy.Fauna.PredatorHealthMultiplier);
        Assert.Equal(1u, service.CurrentPolicy.Version);
        Assert.Equal(1, persisted);
    }

    [Fact]
    public void ResetDraft_DiscardsPreviewChanges()
    {
        var service = new SettingsService(new SeraphQoLServerConfig(), initialVersion: 1);

        Assert.True(service.TryPreview(
            nameof(SeraphQoLServerConfig.StoreNearbyRadius),
            new IntAttribute(4)));
        service.ResetDraft();

        Assert.False(service.HasDraftChanges);
        Assert.Equal(6, service.Draft.StoreNearbyRadius);
        Assert.Equal(6, service.Config.StoreNearbyRadius);
    }

    [Fact]
    public void SetAutoLootBlocked_DisablesPolicyWithoutIncrementingVersion()
    {
        var service = new SettingsService(
            new SeraphQoLServerConfig { EnableAutoLoot = true },
            initialVersion: 5);

        service.SetAutoLootBlocked(true);

        Assert.True(service.Config.EnableAutoLoot);
        Assert.False(service.CurrentPolicy.AutoLoot.Enabled);
        Assert.Equal(5u, service.CurrentPolicy.Version);
    }

    [Fact]
    public void SerializedPreview_RoundTripsExpandedPresetValues()
    {
        var config = new SeraphQoLServerConfig();
        config.ApplySetting(
            nameof(SeraphQoLServerConfig.BackpackPreset),
            new StringAttribute(nameof(BackpackPreset.Balanced15x)));

        string json = ConfigLibAdapter.SerializeServerConfig(config);
        SeraphQoLServerConfig? decoded = ConfigLibAdapter.DeserializeServerConfig(json);

        Assert.NotNull(decoded);
        Assert.True(decoded.EnableBackpackExpansion);
        Assert.Equal(1.5, decoded.StandardBackpacksMultiplier);
        Assert.Equal(48, decoded.MaxBackpackSlotsCap);
        Assert.Equal(BackpackPreset.Balanced15x, decoded.BackpackPreset);
    }

    [Theory]
    [InlineData(nameof(SeraphQoLServerConfig.EnableFaunaRebalance), true)]
    [InlineData(nameof(SeraphQoLServerConfig.EnableStackSizeModifier), true)]
    [InlineData(nameof(SeraphQoLServerConfig.BackpackPreset), true)]
    [InlineData("EnableDebugLogging", false)]
    [InlineData("CompassShowWaypointDistance", false)]
    public void IsServerSettingKey_MatchesCanonicalServerConfig(string key, bool expected)
    {
        Assert.Equal(expected, SettingsService.IsServerSettingKey(key));
    }
}
