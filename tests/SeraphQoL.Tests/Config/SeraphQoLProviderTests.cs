using Modules.Setting;
using Newtonsoft.Json.Linq;
using SeraphQoL.Config;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class SeraphQoLProviderTests
{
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
