using Modules.Setting;
using Newtonsoft.Json.Linq;
using SeraphQoL.Config;
using SeraphQoL.Network;
using SeraphQoL.Policy;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class SeraphQoLProviderTests
{
    [Fact]
    public void ExportsOnlyIncludeVisibleFieldsOfOneAuthority()
    {
        var manager = new SettingManager(new InMemorySettingsStorage());
        Assert.True(manager.RegisterProvider(new SeraphQoLSettingsProvider(), out _));
        var draft = manager.OpenSingleplayer("seraphqol", "w")!.CreateDraft();
        foreach (var authority in Enum.GetValues<SettingAuthority>())
        {
            string json = draft.ExportSettings(authority);
            Assert.Null(JObject.Parse(json)["values"]!["LockedSlots"]);
            Assert.Null(draft.Profile(json, authority).Error);
            Assert.Empty(draft.Profile(json, authority).Changes);
        }
    }

    [Fact]
    public void AlloyHelpUsesDraftAndKeepsDisabledValues()
    {
        var manager = new SettingManager(new InMemorySettingsStorage());
        Assert.True(manager.RegisterProvider(new SeraphQoLSettingsProvider(), out _));
        var draft = manager.OpenSingleplayer("seraphqol", "w")!.CreateDraft();
        var units = draft.Workspace.VisibleDescriptors.Single(d => d.Id == "AlloyUnitsPerNugget");
        Assert.Equal("20", draft.Example(units));
        draft.SetValue(units.Id, SettingRawValue.From(6));
        Assert.Equal("17", draft.Example(units));
        draft.SetValue("EnableAlloyCalculator", SettingRawValue.From(false));
        Assert.Equal("EnableAlloyCalculator", draft.Blocker("AlloySearchRadius")!.Id);
        Assert.False(draft.CanEdit(units.Id));
        Assert.Equal("17", draft.Example(units));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void BackpackReductionAndFaunaPersistTogether(bool dedicated)
    {
        var manager = new SettingManager(new InMemorySettingsStorage());
        Assert.True(manager.RegisterProvider(new SeraphQoLSettingsProvider(), out _));
        SettingsWorkspace Open() => dedicated ? manager.OpenMultiplayerServer("seraphqol", "w", true)!
            : manager.OpenSingleplayer("seraphqol", "w")!;
        var ws = Open();
        Assert.True(ws.CommitServerSettings(new JObject { ["BackpackPreset"] = "Explorer3x",
            ["FaunaPreset"] = "Vanilla", ["StandardBackpacksMultiplier"] = 3.0 }, true).Success);
        long revision = ws.ServerVersion;
        Assert.True(ws.CommitServerSettings(new JObject { ["BackpackPreset"] = "BiggerBackpacks2x",
            ["FaunaPreset"] = "RealisticHunt", ["StandardBackpacksMultiplier"] = 2.0 }, true).Success);
        var reopened = Open();
        Assert.Equal(revision + 1, reopened.ServerVersion);
        Assert.Equal("RealisticHunt", reopened.GetValue("FaunaPreset").Token!.Value<string>());
        Assert.Equal(2.0, reopened.GetValue("StandardBackpacksMultiplier").Token!.Value<double>());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void LiveAutoLootPolicyMatchesWorldAndReplica(bool dedicated)
    {
        var manager = new SettingManager(new InMemorySettingsStorage());
        Assert.True(manager.RegisterProvider(new SeraphQoLSettingsProvider(), out _));
        SettingsWorkspace Open() => dedicated ? manager.OpenMultiplayerServer("seraphqol", "w", true)!
            : manager.OpenSingleplayer("seraphqol", "w")!;
        var server = Open();
        var replica = dedicated ? manager.OpenMultiplayerClient("seraphqol", "w", false)! : Open();
        var registry = new SharedStateRegistry();
        var store = new PolicyStore(registry);
        foreach (bool enabled in new[] { true, false })
        {
            Assert.True(server.CommitServerSettings(new JObject { ["EnableAutoLoot"] = enabled }, true).Success);
            var config = SettingConfigMapper.Parse(server.ExportEffectiveJson(), server.Schema,
                () => new SeraphQoLServerConfig(), SettingAuthority.Server);
            var policy = PolicyBuilder.Build(config, (uint)server.ServerVersion + 1);
            var snapshot = server.ExportServerSnapshotJson();
            snapshot["__derived"] = JObject.FromObject(ServerPolicySyncPacket.FromPolicy(policy));
            var wire = JObject.Parse(snapshot.ToString());
            Assert.True(replica.ApplyServerSnapshot(wire, server.ServerVersion));
            Assert.True(store.TryApply(wire["__derived"]!.ToObject<ServerPolicySyncPacket>()!));
            Assert.Equal(enabled, registry.Policy.AutoLoot.Enabled);
            Assert.Equal(enabled, replica.GetValue("EnableAutoLoot").Token!.Value<bool>());
            Assert.Equal(enabled, Open().GetValue("EnableAutoLoot").Token!.Value<bool>());
        }
    }

    [Fact]
    public void RoundTrip_PresetsAndForcedValues()
    {
        var storage = new InMemorySettingsStorage();
        storage.SaveGlobal("seraphqol", SettingAuthority.Client, JObject.Parse("{\"ItemActivityTrackContainers\":false,\"LockedSlots\":{\"game:backpack\":[1,2]}}"));
        var manager = new SettingManager(storage);
        Assert.True(manager.RegisterProvider(new SeraphQoLSettingsProvider(), out string? error), error);
        SettingsWorkspace ws = manager.OpenSingleplayer("seraphqol", "world")!;
        SettingRegistry schema = ws.Schema;

        SeraphQoLClientConfig clientDefaults = SettingConfigMapper.Parse<SeraphQoLClientConfig>(ws.ExportEffectiveJson(), schema, () => new SeraphQoLClientConfig(), SettingAuthority.Client);
        SeraphQoLServerConfig serverDefaults = SettingConfigMapper.Parse<SeraphQoLServerConfig>(ws.ExportEffectiveJson(), schema, () => new SeraphQoLServerConfig(), SettingAuthority.Server);
        Assert.Equal(SortOrder.Category, clientDefaults.SortOrder);
        Assert.Equal(FaunaPreset.Vanilla, serverDefaults.FaunaPreset);
        Assert.True(serverDefaults.AllowHotbarRefill);

        SettingsDraft draft = ws.CreateDraft();
        Assert.True(clientDefaults.ItemActivityTrackContainers);
        Assert.Equal([1, 2], clientDefaults.LockedSlots["game:backpack"].OrderBy(v => v).ToArray());
        Assert.True(draft.SetValue("SortOrder", SettingRawValue.From("StackCount")));
        Assert.True(draft.SetValue("EnableServerDebugLogging", SettingRawValue.From(true)));
        Assert.True(draft.SetValue("FaunaPreset", SettingRawValue.From("RealisticHunt")));
        Assert.Equal(3.5, draft.GetValue("PredatorHealthMultiplier").Token!.Value<double>());
        Assert.False(draft.SetValue("FaunaPreset", SettingRawValue.From("NotAPreset")));
        Assert.True(draft.SetValue("PredatorHealthMultiplier", SettingRawValue.From(9.0)));
        Assert.Equal("Custom", draft.GetValue("FaunaPreset").Token!.Value<string>());

        Assert.True(draft.SetValue("StackSizePreset", SettingRawValue.From("Builder4x")));
        Assert.Equal(1024, draft.GetValue("MaxStackSizeCap").Token!.Value<int>());
        Assert.True(draft.SetValue("BackpackPreset", SettingRawValue.From("Explorer3x")));
        Assert.Equal(96, draft.GetValue("MaxBackpackSlotsCap").Token!.Value<int>());
        Assert.True(draft.Save().Success);

        SeraphQoLClientConfig client = SettingConfigMapper.Parse<SeraphQoLClientConfig>(ws.ExportEffectiveJson(), schema, () => new SeraphQoLClientConfig(), SettingAuthority.Client);
        SeraphQoLServerConfig server = SettingConfigMapper.Parse<SeraphQoLServerConfig>(ws.ExportEffectiveJson(), schema, () => new SeraphQoLServerConfig(), SettingAuthority.Server);
        Assert.Equal(SortOrder.StackCount, client.SortOrder);
        Assert.False(client.EnableDebugLogging);
        Assert.True(server.EnableServerDebugLogging);
        Assert.True(client.ItemActivityTrackContainers);
        Assert.Equal([1, 2], client.LockedSlots["game:backpack"].OrderBy(v => v).ToArray());
        Assert.Equal(FaunaPreset.Custom, server.FaunaPreset);
        Assert.Equal(StackSizePreset.Builder4x, server.StackSizePreset);
        Assert.Equal(BackpackPreset.Explorer3x, server.BackpackPreset);
    }

    [Fact]
    public void InvalidSchemaAndDuplicateProvider_AreHandled()
    {
        var manager = new SettingManager(new InMemorySettingsStorage());
        Assert.Null(manager.GetSchema("missing"));
        Assert.Null(manager.OpenSingleplayer("missing", "world"));
        Assert.True(manager.RegisterProvider(new SeraphQoLSettingsProvider(), out _));
        Assert.False(manager.RegisterProvider(new SeraphQoLSettingsProvider(), out string? error));
        Assert.NotNull(error);
    }
}
