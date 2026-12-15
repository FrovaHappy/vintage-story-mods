using Modules.Setting;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Setting.Tests;

public sealed class SettingEngineTests
{
    private sealed class TestConfig
    {
        public bool Enabled { get; set; } = true;
        public int Count { get; set; } = 5;
        public double Scale { get; set; } = 1.5;
        public string Label { get; set; } = "alpha";
        public string ClientFlag { get; set; } = "one";
    }

    private class TestProvider : SettingsProvider<TestConfig>
    {
        public override string ModId => "testmod";
        public override string DisplayName => "Test Mod";
        public override string LogoAsset => "testmod:textures/gui/modicon.png";

        protected override void RegisterDescriptors(ISettingRegistry registry)
        {
            registry.AddTab("main", "tab-main", 0);
            registry.AddSubTab("main", "general", "tab-general", 0);
            registry.AddSection("main", "general", "general", "section-general", 0);
            registry.AddDescriptor(new SettingDescriptor<TestConfig, bool>
            {
                Id = "Enabled", JsonKey = "Enabled", TabId = "main", SubTabId = "general", SectionId = "general",
                Default = true, Primitive = new BoolSettingPrimitive(), Get = c => c.Enabled, Set = (c, v) => c.Enabled = v
            });
            registry.AddDescriptor(new SettingDescriptor<TestConfig, int>
            {
                Id = "Count", JsonKey = "Count", TabId = "main", SubTabId = "general", SectionId = "general",
                Default = 5, Constraints = SettingConstraints.Range(1, 10), Primitive = new IntSettingPrimitive(),
                Get = c => c.Count, Set = (c, v) => c.Count = v
            });
            registry.AddDescriptor(new SettingDescriptor<TestConfig, double>
            {
                Id = "Scale", JsonKey = "Scale", TabId = "main", SubTabId = "general", SectionId = "general",
                Default = 1.5, Constraints = SettingConstraints.Range(0.5, 4), Primitive = new FloatSettingPrimitive(),
                Get = c => c.Scale, Set = (c, v) => c.Scale = v
            });
            registry.AddDescriptor(new SettingDescriptor<TestConfig, string>
            {
                Id = "Label", JsonKey = "Label", TabId = "main", SubTabId = "general", SectionId = "general",
                Default = "alpha", Constraints = SettingConstraints.Choice("alpha", "beta"), Primitive = new StringSettingPrimitive(),
                Get = c => c.Label, Set = (c, v) => c.Label = v
            });
            registry.AddDescriptor(new SettingDescriptor<TestConfig, string>
            {
                Id = "ClientFlag", JsonKey = "ClientFlag", TabId = "main", SubTabId = "general", SectionId = "general",
                Authority = SettingAuthority.Client, Default = "one", Constraints = SettingConstraints.Choice("one", "two"),
                Primitive = new StringSettingPrimitive(), Get = c => c.ClientFlag, Set = (c, v) => c.ClientFlag = v
            });
        }

        protected override TestConfig CreateConfig() => new();
        protected override void NormalizeConfig(TestConfig config) { }
    }

    private sealed class IncompatibleProvider : TestProvider
    {
        public override string ModId => "incompatible";
        public override string RequiredApiRange => "[9.0,10.0)";
    }

    private static (SettingManager Manager, InMemorySettingsStorage Storage) CreateManager()
    {
        var storage = new InMemorySettingsStorage();
        var manager = new SettingManager(storage);
        Assert.True(manager.RegisterProvider(new TestProvider(), out string? error), error);
        return (manager, storage);
    }

    [Fact]
    public void RegisterProvider_DisablesIncompatibleApiRange()
    {
        var manager = new SettingManager(new InMemorySettingsStorage());
        Assert.False(manager.RegisterProvider(new IncompatibleProvider(), out string? error));
        Assert.NotNull(error);
        Assert.Contains("incompatible", manager.DisabledProviders);
        Assert.False(manager.IsProviderActive("incompatible"));
    }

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
        JObject serverExtras = overrideJson;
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

    [Fact]
    public void MultiplayerServer_RequiresAdmin_AndVersionsSnapshots()
    {
        var (manager, storage) = CreateManager();
        SettingsWorkspace nonAdmin = manager.OpenMultiplayerServer("testmod", "mp1", isAdmin: false)!;
        SettingsDraft denied = nonAdmin.CreateDraft();
        Assert.True(denied.IsReadOnly("Count"));
        Assert.False(denied.Save().Success);

        SettingsWorkspace admin = manager.OpenMultiplayerServer("testmod", "mp1", isAdmin: true)!;
        SettingsDraft draft = admin.CreateDraft();
        Assert.True(draft.SetValue("Count", SettingRawValue.From(4)));
        SettingCommitResult saved = draft.Save();
        Assert.True(saved.Success);
        Assert.Equal(1, saved.Version);
        Assert.Equal(1, storage.LoadServerVersion("testmod", "mp1"));
        Assert.Equal(4, storage.LoadServerConfig("testmod", "mp1")!["Count"]!.Value<int>());

        SettingCommitResult second = admin.CommitServerSettings(JObject.Parse("{\"Count\":7}"), isAdmin: true);
        Assert.True(second.Success);
        Assert.Equal(2, second.Version);

        SettingCommitResult invalid = admin.CommitServerSettings(JObject.Parse("{\"Count\":\"bad\"}"), isAdmin: true);
        Assert.False(invalid.Success);
        Assert.Equal(7, admin.GetValue("Count").Token!.Value<int>());
    }

    [Fact]
    public void MultiplayerClient_IsIsolatedFromSingleplayer_AndIgnoresStaleSnapshots()
    {
        var storage = new InMemorySettingsStorage();
        storage.SaveGlobal("testmod", SettingAuthority.Server, JObject.Parse("{\"Count\":10}"));
        storage.SaveGlobal("testmod", SettingAuthority.Client, JObject.Parse("{\"ClientFlag\":\"two\"}"));
        var manager = new SettingManager(storage);
        Assert.True(manager.RegisterProvider(new TestProvider(), out _));

        SettingsWorkspace client = manager.OpenMultiplayerClient("testmod", "serverA", isAdmin: true)!;
        Assert.Equal(5, client.GetValue("Count").Token!.Value<int>());
        Assert.Equal("one", client.GetValue("ClientFlag").Token!.Value<string>());
        Assert.False(client.IsSettingReadOnly(client.Schema.Descriptors.First(d => d.Id == "ClientFlag")));

        SettingsDraft draft = client.CreateDraft();
        Assert.True(draft.SetValue("ClientFlag", SettingRawValue.From("two")));
        Assert.True(draft.SetValue("Count", SettingRawValue.From(8)));
        SettingCommitResult result = draft.Save();
        Assert.True(result.Success);
        Assert.True(result.ServerNeedsCommit);
        Assert.False(string.IsNullOrEmpty(result.ServerSnapshotJson?.ToString()));
        Assert.Equal("two", storage.LoadIsolatedClient("testmod", "serverA")!["ClientFlag"]!.Value<string>());

        SettingsWorkspace server = manager.OpenMultiplayerServer("testmod", "serverA", isAdmin: true)!;
        SettingCommitResult committed = server.CommitServerSettings(result.ServerSnapshotJson!, isAdmin: true);
        Assert.True(committed.Success);
        JObject snapshot = server.ExportServerSnapshotJson();
        long version = server.ServerVersion;
        Assert.True(client.ApplyServerSnapshot(snapshot, version));
        Assert.Equal(8, client.GetValue("Count").Token!.Value<int>());
        Assert.False(client.ApplyServerSnapshot(snapshot, version));
        Assert.False(client.ApplyServerSnapshot(JObject.Parse("{\"Count\":1}"), version - 1));
        Assert.Equal(8, client.GetValue("Count").Token!.Value<int>());
    }

    [Fact]
    public void Multiplayer_GlobePromotionIsDisabled()
    {
        var (manager, _) = CreateManager();
        SettingsWorkspace server = manager.OpenMultiplayerServer("testmod", "mp", isAdmin: true)!;
        SettingsDraft draft = server.CreateDraft();
        Assert.True(draft.SetValue("Count", SettingRawValue.From(9)));
        Assert.False(draft.PromoteToGlobal("Count"));
        SettingsWorkspace client = manager.OpenMultiplayerClient("testmod", "mp", isAdmin: true)!;
        Assert.False(client.PromoteToGlobal(client.CreateDraft(), "Count"));
    }
}
