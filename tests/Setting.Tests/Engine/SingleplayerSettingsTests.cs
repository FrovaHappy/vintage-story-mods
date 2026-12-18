using Modules.Setting;
using Newtonsoft.Json.Linq;
using Xunit;
using static Setting.Tests.SettingsFixture;

namespace Setting.Tests;

public sealed class SingleplayerSettingsTests
{
    [Fact]
    public void Singleplayer_SavesSparseWorldOverride_AndReopensFromLayers()
    {
        var (manager, storage) = CreateManager();
        SettingsWorkspace ws = manager.OpenSingleplayer("testmod", "world1")!;
        Assert.True(ws.GetValue("Enabled").Token!.Value<bool>());
        Assert.Equal(5, ws.GetValue("Count").Token!.Value<int>());

        SettingsDraft draft = ws.CreateDraft();
        Assert.False(draft.IsDirty);
        Assert.True(draft.SetValue("Count", SettingRawValue.From(8)));
        Assert.True(draft.SetValue("ClientFlag", SettingRawValue.From("two")));
        Assert.True(draft.IsDirty);
        SettingCommitResult result = ws.SaveDraft(draft);
        Assert.True(result.Success);

        JObject overrideJson = storage.LoadWorldOverride("world1", "testmod")!;
        Assert.Equal(8, overrideJson["Count"]!.Value<int>());
        Assert.Equal("two", overrideJson["ClientFlag"]!.Value<string>());
        Assert.Null(overrideJson["Enabled"]);

        var manager2 = new SettingManager(storage);
        Assert.True(manager2.RegisterProvider(new TestProvider(), out _));
        SettingsWorkspace reopened = manager2.OpenSingleplayer("testmod", "world1")!;
        Assert.Equal(8, reopened.GetValue("Count").Token!.Value<int>());
        Assert.Equal("two", reopened.GetValue("ClientFlag").Token!.Value<string>());
    }

    [Fact]
    public void Singleplayer_PromoteToGlobal_UpdatesGlobalAndRemovesRedundantOverride()
    {
        var (manager, storage) = CreateManager();
        SettingsWorkspace ws = manager.OpenSingleplayer("testmod", "world1")!;
        SettingsDraft draft = ws.CreateDraft();
        Assert.True(draft.SetValue("Count", SettingRawValue.From(9)));
        Assert.True(draft.PromoteToGlobal("Count"));

        JObject global = storage.LoadGlobal("testmod", SettingAuthority.Server)!;
        Assert.Equal(9, global["Count"]!.Value<int>());
        Assert.True(draft.IsGlobeActive("Count"));
        Assert.False(draft.IsDirty);
    }

    [Fact]
    public void Singleplayer_PreservesUnknownJsonKeys_AndDiscardsInvalidValues()
    {
        var storage = new InMemorySettingsStorage();
        storage.SaveGlobal("testmod", SettingAuthority.Server, JObject.Parse("{\"Count\":\"invalid\",\"customKey\":{\"nested\":1}}"));
        var manager = new SettingManager(storage);
        Assert.True(manager.RegisterProvider(new TestProvider(), out _));
        SettingsWorkspace ws = manager.OpenSingleplayer("testmod", "world1")!;
        Assert.Equal(5, ws.GetValue("Count").Token!.Value<int>());

        SettingsDraft draft = ws.CreateDraft();
        Assert.True(draft.SetValue("Count", SettingRawValue.From(7)));
        Assert.True(draft.Save().Success);
        JObject global = storage.LoadGlobal("testmod", SettingAuthority.Server)!;
        Assert.Equal(1, global["customKey"]!["nested"]!.Value<int>());
        JObject worldOverride = storage.LoadWorldOverride("world1", "testmod")!;
        Assert.Equal(7, worldOverride["Count"]!.Value<int>());
        SettingsWorkspace reopened = manager.OpenSingleplayer("testmod", "world1")!;
        Assert.Equal(7, reopened.GetValue("Count").Token!.Value<int>());
    }

    [Fact]
    public void Singleplayer_MigratesLegacyCombinedServerKeys()
    {
        var storage = new InMemorySettingsStorage();
        storage.SaveGlobal("testmod", SettingAuthority.Client, JObject.Parse("{\"Count\":9,\"ClientFlag\":\"two\"}"));
        var manager = new SettingManager(storage);
        Assert.True(manager.RegisterProvider(new TestProvider(), out _));
        SettingsWorkspace ws = manager.OpenSingleplayer("testmod", "world1")!;
        Assert.Equal(9, ws.GetValue("Count").Token!.Value<int>());
        Assert.Equal("two", ws.GetValue("ClientFlag").Token!.Value<string>());
        JObject serverGlobal = storage.LoadGlobal("testmod", SettingAuthority.Server)!;
        Assert.Equal(9, serverGlobal["Count"]!.Value<int>());
        JObject clientGlobal = storage.LoadGlobal("testmod", SettingAuthority.Client)!;
        Assert.Null(clientGlobal["Count"]);
    }

    [Fact]
    public void Singleplayer_ResetAllAndResetSetting_ResetDraftToDefaults()
    {
        var (manager, _) = CreateManager();
        SettingsWorkspace ws = manager.OpenSingleplayer("testmod", "world1")!;
        SettingsDraft draft = ws.CreateDraft();
        Assert.True(draft.SetValue("Count", SettingRawValue.From(9)));
        Assert.True(draft.ResetToDefault("Count"));
        Assert.Equal(5, draft.GetValue("Count").Token!.Value<int>());
        Assert.False(draft.IsDirty);
        Assert.True(draft.SetValue("Enabled", SettingRawValue.From(false)));
        Assert.True(draft.ResetAll());
        Assert.True(draft.GetValue("Enabled").Token!.Value<bool>());
    }
}
