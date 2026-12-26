using Modules.Setting;
using Newtonsoft.Json.Linq;
using Xunit;
using static Setting.Tests.SettingsFixture;

namespace Setting.Tests;

public sealed class SettingStateTests
{
    [Fact]
    public void InheritGroup_StagesOnlySelectedOverridesIncludingEqualValues()
    {
        var (manager, storage) = CreateManager();
        storage.SaveGlobal("testmod", SettingAuthority.Server, new JObject { ["Count"] = 7 });
        storage.SaveWorldOverride("w", "testmod", new JObject { ["Count"] = 7, ["Enabled"] = false });
        var draft = manager.OpenSingleplayer("testmod", "w")!.CreateDraft();
        draft.SetValue("Label", SettingRawValue.From("beta"));
        Assert.True(draft.InheritGlobalGroup(["Count", "Enabled"]));
        Assert.True(draft.IsGlobeActive("Enabled"));
        Assert.Equal(3, draft.PendingCount());
        Assert.False(storage.LoadWorldOverride("w", "testmod")!["Enabled"]!.Value<bool>());
        Assert.True(draft.Save().Success);
        var world = storage.LoadWorldOverride("w", "testmod")!;
        Assert.Null(world["Count"]);
        Assert.Null(world["Enabled"]);
        Assert.Equal("beta", world["Label"]!.Value<string>());
    }

    [Fact]
    public void InheritGroup_RejectsInvalidGroupsAndMultiplayerWithoutPartialChanges()
    {
        var (manager, _) = CreateManager();
        var draft = manager.OpenSingleplayer("testmod", "w")!.CreateDraft();
        draft.SetValue("Count", SettingRawValue.From(8));
        Assert.False(draft.InheritGlobalGroup(["Count", "missing"]));
        Assert.False(draft.IsGlobeActive("Count"));
        var mp = manager.OpenMultiplayerClient("testmod", "mp", true)!.CreateDraft();
        Assert.False(mp.InheritGlobalGroup(["Count", "Enabled"]));
    }

    [Fact]
    public void IconStates_FollowDraftBeforeSaving()
    {
        var (manager, storage) = CreateManager();
        storage.SaveGlobal("testmod", SettingAuthority.Server, new JObject { ["Count"] = 7 });
        var draft = manager.OpenSingleplayer("testmod", "w")!.CreateDraft();
        Assert.True(draft.IsGlobeActive("Count"));
        Assert.True(draft.IsResetActive("Count"));
        draft.ResetToDefault("Count");
        Assert.False(draft.IsGlobeActive("Count"));
        Assert.False(draft.IsResetActive("Count"));
        draft.SetValue("Count", SettingRawValue.From(9));
        Assert.False(draft.IsGlobeActive("Count"));
        Assert.True(draft.IsResetActive("Count"));
        draft.InheritGlobal("Count");
        Assert.True(draft.IsGlobeActive("Count"));
        Assert.True(draft.IsResetActive("Count"));
    }

    [Fact]
    public void FailedWorldWrite_PreservesPendingChangesUntilRetry()
    {
        var storage = new FailingStorage();
        var manager = new SettingManager(storage);
        Assert.True(manager.RegisterProvider(new TestProvider(), out _));
        var draft = manager.OpenSingleplayer("testmod", "w")!.CreateDraft();
        draft.SetValue("Count", SettingRawValue.From(8));
        Assert.False(draft.Save().Success);
        Assert.Empty(draft.Workspace.ConfirmedActions);
        Assert.True(draft.Undo());
        Assert.True(draft.Redo());
        Assert.True(draft.IsDirty);
        Assert.False(draft.GetState("Count").SavedNonDefault);
        storage.Fail = false;
        Assert.True(draft.Save().Success);
        Assert.False(draft.IsDirty);
        Assert.True(draft.GetState("Count").SavedNonDefault);
    }

    private sealed class FailingStorage : InMemorySettingsStorage
    {
        public bool Fail { get; set; } = true;
        public override void SaveWorldOverride(string worldId, string modId, JObject data)
        {
            if (Fail) throw new IOException("Write failed");
            base.SaveWorldOverride(worldId, modId, data);
        }
    }

    [Fact]
    public void DialogTranslations_IncludeStateAndMatchingPlaceholders()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "../../../../../modules/setting/assets/seraphsettinglib/lang");
        JObject Load(string locale) => JObject.Parse(File.ReadAllText(Path.Combine(path, locale + ".json")));
        var english = Load("en");
        Assert.NotNull(english["pending"]);
        foreach (string locale in new[] { "es-es", "es-419", "ru" })
        {
            var translated = Load(locale);
            Assert.Equal(english.Properties().Select(p => p.Name).Order(), translated.Properties().Select(p => p.Name).Order());
            foreach (var p in english.Properties())
            {
                string text = translated[p.Name]!.ToString();
                Assert.False(string.IsNullOrWhiteSpace(text));
                for (int i = 0; i < 4; i++)
                    Assert.Equal(p.Value.ToString().Contains($"{{{i}}}"), text.Contains($"{{{i}}}"));
            }
        }
    }

    private sealed class LinkedProvider : TestProvider
    {
        protected override void RegisterDescriptors(ISettingRegistry registry)
        {
            base.RegisterDescriptors(registry);
            registry.AddDescriptor(new SettingDescriptor<TestConfig, List<string>>
            {
                Id = "Tags", JsonKey = "Tags", TabId = "main", SubTabId = "general", SectionId = "general",
                Default = [], Primitive = new StringListSettingPrimitive(), Get = c => c.Tags, Set = (c, v) => c.Tags = v
            });
        }

        protected override void NormalizeConfig(TestConfig config)
        {
            if (config.Tags.Count > 0) config.Count = 9;
        }
    }

    [Fact]
    public void EqualOverride_SurvivesUnrelatedSaveUntilExplicitInheritance()
    {
        var (manager, storage) = CreateManager();
        storage.SaveGlobal("testmod", SettingAuthority.Server, new JObject { ["Count"] = 7 });
        storage.SaveWorldOverride("w", "testmod", new JObject { ["Count"] = 7 });
        var draft = manager.OpenSingleplayer("testmod", "w")!.CreateDraft();
        draft.SetValue("Enabled", SettingRawValue.From(false));
        Assert.True(draft.Save().Success);
        Assert.Equal(7, storage.LoadWorldOverride("w", "testmod")!["Count"]!.Value<int>());
        var row = draft.GetState("Count");
        Assert.Equal(SettingOrigin.World, row.Origin);
        Assert.True(row.SavedNonDefault);
        Assert.True(draft.InheritGlobal("Count"));
        Assert.True(draft.IsDirty);
        Assert.Equal(["Count"], draft.DirtyKeys);
        Assert.True(draft.Save().Success);
        Assert.False(draft.IsDirty);
        Assert.Equal(SettingOrigin.Global, draft.GetState("Count").Origin);
        draft.ResetToDefault("Count");
        Assert.True(draft.GetState("Count").Pending);
        Assert.True(draft.InheritGlobal("Count"));
        Assert.False(draft.IsDirty);
    }

    [Fact]
    public void CollectionsAndDerivedChanges_AreCountedOnceAndCanBeReverted()
    {
        var manager = new SettingManager(new InMemorySettingsStorage());
        Assert.True(manager.RegisterProvider(new LinkedProvider(), out _));
        var draft = manager.OpenSingleplayer("testmod", "w")!.CreateDraft();
        draft.SetValue("Tags", SettingRawValue.From("a,b"));
        draft.SetValue("Tags", SettingRawValue.From("a,b"));
        Assert.Equal(["Count", "Tags"], draft.DirtyKeys);
        Assert.Equal(2, draft.PendingCount());
        Assert.Equal(2, draft.PendingCount("main", "general", "general"));
        Assert.False(draft.GetState("Count").SavedNonDefault);
        draft.ResetToDefault("Tags");
        draft.ResetToDefault("Count");
        Assert.False(draft.IsDirty);
    }

    [Fact]
    public void CancelPromotion_PreservesDraftAndConfirmedPromotionOnlyCommitsSelectedSetting()
    {
        var (manager, storage) = CreateManager();
        var draft = manager.OpenSingleplayer("testmod", "w")!.CreateDraft();
        draft.SetValue("Count", SettingRawValue.From(8));
        draft.SetValue("Enabled", SettingRawValue.From(false));
        var confirmation = draft.PrepareGlobalAction("Count")!;
        Assert.Equal(8, confirmation.Value.Token!.Value<int>());
        Assert.Equal(5, confirmation.Global.Token!.Value<int>());
        Assert.Null(storage.LoadGlobal("testmod", SettingAuthority.Server));
        Assert.Equal(["Count", "Enabled"], draft.DirtyKeys);
        Assert.True(draft.PromoteToGlobal("Count"));
        Assert.Equal(["Enabled"], draft.DirtyKeys);
        Assert.True(storage.LoadGlobal("testmod", SettingAuthority.Server)!["Enabled"]!.Value<bool>());
        Assert.Equal(SettingOrigin.Global, draft.GetState("Count").Origin);
    }

    [Fact]
    public void RejectedProposal_RemainsPendingAndRetryCanBeConfirmed()
    {
        var (manager, _) = CreateManager();
        var client = manager.OpenMultiplayerClient("testmod", "mp", true)!;
        var server = manager.OpenMultiplayerServer("testmod", "mp", true)!;
        var draft = client.CreateDraft();
        Assert.Null(draft.PrepareGlobalAction("Count"));
        draft.SetValue("Count", SettingRawValue.From(8));
        var proposal = draft.Save().ServerSnapshotJson!;
        Assert.False(server.CommitServerSettings(proposal, false).Success);
        Assert.Equal(["Count"], draft.DirtyKeys);
        var accepted = server.CommitServerSettings(draft.Save().ServerSnapshotJson!, true);
        Assert.True(client.ApplyServerSnapshot(accepted.ServerSnapshotJson!, accepted.Version));
        Assert.False(draft.IsDirty);
    }

    [Fact]
    public void ServerEdits_WaitForSnapshotAndKeepLaterEdits()
    {
        var (manager, _) = CreateManager();
        var ws = manager.OpenMultiplayerClient("testmod", "mp", false)!;
        var draft = ws.CreateDraft();
        Assert.True(draft.GetState("Count").ReadOnly);
        Assert.Equal(SettingOrigin.Local, draft.GetState("ClientFlag").Origin);
        Assert.False(draft.InheritGlobal("Count"));
        Assert.True(ws.ApplyServerSnapshot(new JObject { ["Count"] = 6 }, 0, true));
        Assert.True(draft.SetValue("Count", SettingRawValue.From(8)));
        draft.SetValue("ClientFlag", SettingRawValue.From("two"));
        Assert.True(draft.Save().ServerNeedsCommit);
        Assert.Equal(["Count"], draft.DirtyKeys);
        draft.SetValue("Count", SettingRawValue.From(9));
        ws.ApplyServerSnapshot(new JObject { ["Count"] = 8 }, 1);
        Assert.True(draft.IsDirty);
        Assert.Equal(9, draft.GetValue("Count").Token!.Value<int>());
        Assert.True(draft.Save().ServerNeedsCommit);
        ws.ApplyServerSnapshot(new JObject { ["Count"] = 9 }, 2);
        Assert.False(draft.IsDirty);
    }
}
