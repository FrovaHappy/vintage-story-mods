using Modules.Setting;
using Newtonsoft.Json.Linq;
using Xunit;
using static Setting.Tests.SettingsFixture;

namespace Setting.Tests;

public sealed class LiveSyncTests
{
    [Fact]
    public void SharedProvidersStillRequireTheSingleplayerReplica()
    {
        var manager = CreateManager().Manager;
        var local = manager.OpenClient("testmod", "world", true);
        Assert.False(local.Ready);
        Assert.True(local.HasWorldOverrides);
        Assert.True(local.CreateDraft().IsReadOnly("ClientFlag"));
        var online = manager.OpenClient("testmod", "world", false);
        Assert.False(online.CreateDraft().IsReadOnly("ClientFlag"));
        Assert.True(online.CreateDraft().IsReadOnly("Count"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ModuleFailureRestoresOnlyStartedStepsAndReportsProviderError(bool brokenRestore)
    {
        var manager = CreateManager().Manager;
        var server = manager.OpenMultiplayerServer("testmod", "w", true)!;
        var authority = new SettingsAuthority();
        var calls = new List<string>();
        server.Prepare = (_, _) => SettingsApplication.Combine(
            new(() => calls.Add("one"), () => calls.Add("-one")),
            new(() => { calls.Add("two"); throw new InvalidOperationException("settings-error-example"); },
                () => { calls.Add("-two"); if (brokenRestore) throw new IOException(); }),
            new(() => calls.Add("three"), () => calls.Add("-three")));
        var packet = new SettingsCommitRequestPacket { ModId = server.ModId, Json = "{Count:8}",
            Protocol = 2, Schema = server.SchemaVersion, Id = Guid.NewGuid().ToString("N"), Session = authority.Session };
        var result = authority.Commit(server, "a", true, packet);
        Assert.False(result.Success);
        Assert.Equal(brokenRestore ? "blocked" : "settings-error-example", result.Error);
        Assert.Equal(result, authority.Query("a", server.ModId, packet.Id));
        Assert.Equal(new[] { "one", "two", "-two", "-one" }, calls);
        Assert.Equal(0, server.ServerVersion);
        Assert.Equal(0, manager.OpenMultiplayerServer("testmod", "w", true)!.ServerVersion);
        server.Prepare = (_, _) => new(() => { }, () => { });
        packet.Id = Guid.NewGuid().ToString("N");
        Assert.Equal(!brokenRestore, authority.Commit(server, "a", true, packet).Success);
    }

    [Theory]
    [InlineData("settings-error-unsafe", "settings-error-unsafe")]
    [InlineData("settings-error-<b>private", "failed")]
    [InlineData("internal path: /tmp/file", "failed")]
    public void ProviderRejectionCrossesBridgeWithoutLeakingExceptionText(string message, string expected)
    {
        var runtime = new SettingModuleRuntime { PrepareSettings = (_, _) => throw new InvalidOperationException(message) };
        var actions = runtime.BridgePrepare("{}", 1);
        var error = Assert.Throws<InvalidOperationException>(() => actions[0]());
        Assert.Equal(expected, SettingsApplication.PublicError(error.Message));
        actions[1]();
    }

    [Fact]
    public void QueriesRecoverLostResponsesAndExpiredIdsCannotReapplyOldChanges()
    {
        var server = CreateManager().Manager.OpenMultiplayerServer("testmod", "w", true)!;
        var authority = new SettingsAuthority();
        var packet = new SettingsCommitRequestPacket { ModId = server.ModId, Json = "{Count:8}",
            Protocol = 2, Schema = server.SchemaVersion, Id = Guid.NewGuid().ToString("N"), Session = authority.Session };
        Assert.True(authority.Commit(server, "a", true, packet).Success);
        Assert.True(authority.Query("a", server.ModId, packet.Id).Success);
        Assert.False(authority.Query("b", server.ModId, packet.Id).Success);
        var id = packet.Id;
        for (int i = 0; i < 128; i++)
        {
            packet.Id = Guid.NewGuid().ToString("N");
            Assert.Equal("conflict", authority.Commit(server, "b", true, packet).Error);
        }
        packet.Id = id;
        Assert.Equal("unknown", authority.Query("a", server.ModId, id).Error);
        Assert.Equal("conflict", authority.Commit(server, "a", true, packet).Error);
        Assert.Equal(1, server.ServerVersion);
        for (int i = 0; i < 12; i++) Assert.True(authority.Allow("a"));
        Assert.False(authority.Allow("a"));
        Assert.True(authority.Allow("b"));
    }

    [Fact]
    public void ChangingBackToOriginalDuringSendIsStillAnEdit()
    {
        var client = CreateManager().Manager.OpenMultiplayerClient("testmod", "w", true)!;
        client.Replica = true;
        client.ApplyServerSnapshot(JObject.Parse("{Count:5}"), 1, true);
        var draft = client.CreateDraft();
        draft.SetValue("Count", SettingRawValue.From(7));
        client.Sent = draft.Save().ServerSnapshotJson;
        draft.SetValue("Count", SettingRawValue.From(5));
        client.ApplyServerSnapshot(JObject.Parse("{Count:7}"), 2);
        Assert.Equal(5, draft.GetValue("Count").Token!.Value<int>());
        Assert.True(draft.IsDirty);
    }

    private sealed class InterruptedStorage : InMemorySettingsStorage
    {
        public int Failure;
        public override void SaveWorldOverride(string worldId, string modId, JObject data)
        {
            base.SaveWorldOverride(worldId, modId, data);
            if (--Failure == 0) throw new IOException("Interrupted after write");
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void InterruptedWriteRestoresRuntimeAndPreviousDocument(int failure)
    {
        var storage = new InterruptedStorage { Failure = failure };
        var manager = new SettingManager(storage);
        Assert.True(manager.RegisterProvider(new TestProvider(), out _));
        var server = manager.OpenSingleplayer("testmod", "w")!;
        int applied = 0;
        server.Prepare = (_, _) => new(() => applied++, () => applied--);
        Assert.False(server.CommitServerSettings(JObject.Parse("{Count:8}"), true).Success);
        Assert.Equal(0, applied);
        Assert.False(server.Blocked);
        Assert.Equal(5, manager.OpenSingleplayer("testmod", "w")!.GetValue("Count").Token!.Value<int>());
    }

    [Fact]
    public void StartupRecoversInterruptedGlobalPromotion()
    {
        var (manager, storage) = CreateManager();
        storage.SaveGlobal("testmod", SettingAuthority.Server, JObject.Parse("{Count:9}"));
        storage.SaveWorldOverride("w", "testmod", JObject.Parse(
            "{__revision:4,__intent:'pending',__rollbackGlobal:{Count:6},__proposedGlobal:{Count:9},__rollbackSide:'Server',extension:42}"));
        var ws = manager.OpenSingleplayer("testmod", "w")!;
        Assert.Equal(6, ws.GetValue("Count").Token!.Value<int>());
        Assert.Equal(4, ws.ServerVersion);
        Assert.Null(storage.LoadWorldOverride("w", "testmod")!["__intent"]);
        Assert.Equal(42, storage.LoadWorldOverride("w", "testmod")!["extension"]!.Value<int>());
    }

    [Fact]
    public void IntegratedReplicaNeedsNoAccessToWorldStorage()
    {
        var server = CreateManager().Manager.OpenSingleplayer("testmod", "w")!;
        var client = CreateManager().Manager.OpenSingleplayer("testmod", "w")!;
        client.Replica = true;
        int applied = 0;
        server.Prepare = (_, _) => new(() => applied++, () => applied--);
        Assert.True(server.CommitServerSettings(JObject.Parse("{ClientFlag:'two'}"), true).Success);
        Assert.True(client.ApplyServerSnapshot(server.ExportServerSnapshotJson(), 0));
        Assert.Equal("two", client.GetValue("ClientFlag").Token!.Value<string>());
        Assert.Equal(0, applied);
        Assert.True(server.CommitServerSettings(JObject.Parse("{Count:8}"), true).Success);
        client.ApplyServerSnapshot(server.ExportServerSnapshotJson(), 1);
        Assert.Equal(1, client.ServerVersion);
        Assert.Equal(1, applied);
    }

    [Fact]
    public void RevocationPreservesLocalSaveAndUnsentPolicy()
    {
        var client = CreateManager().Manager.OpenMultiplayerClient("testmod", "w", true)!;
        client.Replica = true;
        client.ApplyServerSnapshot(JObject.Parse("{Count:5}"), 1, true);
        var draft = client.CreateDraft();
        Assert.True(draft.SetValue("Count", SettingRawValue.From(8)));
        Assert.True(draft.SetValue("ClientFlag", SettingRawValue.From("two")));
        client.ApplyServerSnapshot(JObject.Parse("{Count:5}"), 1, false);
        Assert.Equal("partial", draft.Save().Error);
        Assert.Equal(new[] { "Count" }, draft.DirtyKeys);
    }

    [Fact]
    public void LaterEditSurvivesAcknowledgementAndConflictsWithAnotherAdmin()
    {
        var client = CreateManager().Manager.OpenMultiplayerClient("testmod", "w", true)!;
        client.Replica = true;
        client.ApplyServerSnapshot(JObject.Parse("{Count:5}"), 1, true);
        var draft = client.CreateDraft();
        draft.SetValue("Count", SettingRawValue.From(7));
        client.Sent = draft.Save().ServerSnapshotJson;
        draft.SetValue("Count", SettingRawValue.From(9));
        client.ApplyServerSnapshot(JObject.Parse("{Count:7}"), 2);
        Assert.Equal(9, draft.Save().ServerSnapshotJson!["Count"]!.Value<int>());
        client.ApplyServerSnapshot(JObject.Parse("{Count:8}"), 3);
        Assert.Equal("conflict", draft.Save().Error);
        Assert.False(client.ApplyServerSnapshot(JObject.Parse("{Count:7}"), 2));
        draft.SetValue("Count", SettingRawValue.From(9));
        Assert.Equal(3, draft.Save().Version);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AuthorityChecksIdentityContentAndRevision(bool mp)
    {
        var manager = CreateManager().Manager;
        var ws = mp ? manager.OpenMultiplayerServer("testmod","w",true)! : manager.OpenSingleplayer("testmod","w")!;
        var authority = new SettingsAuthority();
        var request = new SettingsCommitRequestPacket { ModId = ws.ModId, Json = "{Count:8}",
            Protocol = 2, Schema = ws.SchemaVersion, Id = Guid.NewGuid().ToString("N"), Session = authority.Session };
        int applied = 0;
        ws.Prepare = (_, _) => new(() => applied++, () => applied--);
        Assert.False(authority.Commit(ws, "guest", false, request).Success);
        Assert.True(authority.Commit(ws, "a", true, request).Success);
        Assert.True(authority.Commit(ws, "a", true, request).Success);
        Assert.False(authority.Commit(ws, "b", true, request).Success);
        request.Json = "{Count:9}";
        Assert.False(authority.Commit(ws, "a", true, request).Success);
        request.Id = Guid.NewGuid().ToString("N");
        request.Revision = 1;
        Assert.False(new SettingsAuthority().Commit(ws,"a",true,request).Success);
        request.Json = "{Count:8,Count:9}";
        Assert.False(authority.Commit(ws,"a",true,request).Success);
        Assert.Equal(1, applied);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void FailedApplicationRestoresOrBlocks(bool broken)
    {
        var manager = CreateManager().Manager;
        var ws = manager.OpenSingleplayer("testmod","w")!;
        bool restored = false;
        ws.Prepare = (_, _) => new(() => throw new IOException(), () =>
        {
            restored = true;
            if (broken) throw new IOException();
        });
        Assert.False(ws.CommitServerSettings(JObject.Parse("{Count:8}"),true).Success);
        Assert.True(restored);
        Assert.Equal(broken, ws.Blocked);
        Assert.Equal(0, manager.OpenSingleplayer("testmod","w")!.ServerVersion);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TwoOpenWorkspaces_CommitOnlyChangedKeys_AndPreserveExtras(bool dedicated)
    {
        var (manager, storage) = CreateManager();
        var raw = JObject.Parse("{Count:7,extension:42}");
        if (dedicated) storage.SaveServerConfig("testmod", "w", raw);
        else storage.SaveWorldOverride("w", "testmod", raw);
        SettingsWorkspace Open() => dedicated ? manager.OpenMultiplayerServer("testmod","w",true)!
            : manager.OpenSingleplayer("testmod","w")!;
        var server = Open();
        var replica = dedicated ? manager.OpenMultiplayerClient("testmod","w",true)! : Open();
        Assert.True(server.CommitServerSettings(new JObject { ["Enabled"] = false }, true).Success);
        Assert.True(replica.ApplyServerSnapshot(server.ExportServerSnapshotJson(), server.ServerVersion));
        Assert.False(replica.GetValue("Enabled").Token!.Value<bool>());
        Assert.Equal(7, replica.GetValue("Count").Token!.Value<int>());
        Assert.Equal(1, Open().ServerVersion);
        Assert.Equal(42, (dedicated ? storage.LoadServerConfig("testmod","w") :
            storage.LoadWorldOverride("w","testmod"))!["extension"]!.Value<int>());
        Assert.Null(server.ExportServerSnapshotJson()["extension"]);
        Assert.Equal(1, server.CommitServerSettings(new JObject { ["Enabled"] = false }, true).Version);
    }

    [Theory]
    [InlineData("{Count:7,Fake:true}")]
    [InlineData("{Count:7,ClientFlag:'two'}")]
    [InlineData("{Count:7,count:8}")]
    public void RejectEntireInvalidPatch(string json)
    {
        var server = CreateManager().Manager.OpenMultiplayerServer("testmod","w",true)!;
        Assert.False(server.CommitServerSettings(JObject.Parse(json),true).Success);
        Assert.Equal(0, server.ServerVersion);
    }
}
