using Modules.Setting;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Comerciantes.Tests;

/// <summary>
/// Regression test for the in-game host arbitration path: when seraph-qol wins the hub,
/// comerciantes is exposed through <see cref="RemoteProviderAdapter"/> + <see cref="SettingProviderBridge"/>.
/// Choosing the economy preset must update the associated multipliers live in the editor draft.
/// </summary>
public sealed class RemoteProviderPresetTests
{
    // Mirrors the FakeRemoteHost pattern from Setting.Tests/RemoteProviderBridgeTests.
    public sealed class FakeRemoteHost
    {
        private readonly SettingProviderBridge _bridge;
        public FakeRemoteHost(SettingProviderBridge bridge) => _bridge = bridge;
        public string GetProviderMetadataJson() => _bridge.GetMetadataJson();
        public string GetProviderSchemaJson() => _bridge.GetSchemaJson();
        public string TryNormalizeDescriptorJson(string descriptorId, string? rawJson, bool hasToken) =>
            _bridge.TryNormalizeDescriptorJson(descriptorId, rawJson, hasToken);
        public string NormalizeProviderJson(string fullJson, string? changedKey, bool hasChangedKey, string authorityName, string contextJson) =>
            _bridge.NormalizeProviderJson(fullJson, changedKey, hasChangedKey, authorityName, contextJson);
        public string MigrateProviderLayerJson(string json, int fromVersion, int toVersion, string authorityName) =>
            _bridge.MigrateProviderLayerJson(json, fromVersion, toVersion, authorityName);
        public void OnProviderCommittedJson(string json, string authorityName, string contextJson) =>
            _bridge.OnProviderCommittedJson(json, authorityName, contextJson);
    }

    [Fact]
    public void RemoteComerciantes_EconomyPreset_UpdatesMultipliersLiveInDraft()
    {
        var provider = new ComerciantesSettingsProvider();
        var bridge = new SettingProviderBridge(provider);
        var remoteHost = new FakeRemoteHost(bridge);
        var adapter = new RemoteProviderAdapter(remoteHost, bridge.GetMetadataJson());
        var manager = new SettingManager(new InMemorySettingsStorage());
        Assert.True(manager.RegisterProvider(adapter, out string? error), error);

        SettingsWorkspace workspace = manager.OpenSingleplayer("tradersoverhaul", "world")!;
        SettingsDraft draft = workspace.CreateDraft();

        Assert.True(draft.SetValue("EconomyMode", SettingRawValue.From("Easy")));
        Assert.Equal(.90, draft.GetValue("BuyPriceMultiplier").Token!.Value<double>());
        Assert.Equal(1.15, draft.GetValue("SellPayoutMultiplier").Token!.Value<double>());
        Assert.True(draft.SetValue("EconomyMode", SettingRawValue.From("Normal")));
        Assert.Equal(1.0, draft.GetValue("BuyPriceMultiplier").Token!.Value<double>());
        Assert.Equal(1.0, draft.GetValue("SellPayoutMultiplier").Token!.Value<double>());
        Assert.True(draft.SetValue("EconomyMode", SettingRawValue.From("Hard")));
        Assert.Equal(.80, draft.GetValue("CapitalMultiplier").Token!.Value<double>());
        Assert.True(draft.SetValue("CapacityMultiplier", SettingRawValue.From(2.0)));
        Assert.Equal("Custom", draft.GetValue("EconomyMode").Token!.Value<string>());
        Assert.Equal(.75, draft.GetValue("RecoveryMultiplier").Token!.Value<double>());
    }
}
