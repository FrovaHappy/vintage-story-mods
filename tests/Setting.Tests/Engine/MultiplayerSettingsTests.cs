using Modules.Setting;
using Newtonsoft.Json.Linq;
using Xunit;
using static Setting.Tests.SettingsFixture;

namespace Setting.Tests;

public sealed class MultiplayerSettingsTests
{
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
