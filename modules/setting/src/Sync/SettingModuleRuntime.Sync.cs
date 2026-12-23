using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Vintagestory.API.Config;
using Vintagestory.API.Server;

namespace Modules.Setting;

public sealed partial class SettingModuleRuntime
{
    private sealed record Pending(string Id, JObject Patch, long At, bool Local, SettingsDraft Draft);
    private readonly Dictionary<string, Dictionary<string, SettingRawValue>> _queuedPreferences = new();
    private readonly SettingsAuthority _authority = new();
    private readonly string _clientId = Guid.NewGuid().ToString("N");
    private readonly Dictionary<string, string> _clients = new();
    private readonly Dictionary<string, Pending> _pending = new();
    private readonly Dictionary<string, SettingsSnapshotPacket> _deferred = new();
    private readonly Dictionary<string, long> _received = new();
    private long _sequence;
    private readonly Dictionary<string, string> _statuses = new();
    private string? _session;
    private long _tick, _requested;
    private bool _disposed;
    private void TraceSync(string message) => _api?.Logger.Debug("[SeraphSettingLib:Sync] {0}", message);
    public Func<JObject, long, SettingsApplication>? PrepareSettings { get; set; }
    public Func<long, JObject>? DerivedState { get; set; }
    public bool BridgeCanApply() => PrepareSettings != null;
    public string? BridgeDerived(long revision) => DerivedState?.Invoke(revision).ToString(Formatting.None);
    private object ProviderHost(string mod) => SettingModuleHub.GetCandidates().First(c => c.Side == _sideName && c.ModId == mod).Host;
    public long Revision(string mod) => SettingModuleHub.Invoke<long>(SettingModuleHub.GetActiveHost(this), nameof(BridgeRevision), mod);
    public long BridgeRevision(string mod) => GetWorkspace(mod)?.ServerVersion ?? 0;
    public bool ReplicaReady(string mod) => SettingModuleHub.Invoke<bool>(SettingModuleHub.GetActiveHost(this), nameof(BridgeReady), mod);
    public bool BridgeReady(string mod) => GetWorkspace(mod)?.Ready == true;
    public Action[] BridgePrepare(string json, long revision)
    {
        try
        {
            var app = PrepareSettings?.Invoke(JObject.Parse(json), revision) ?? throw new InvalidOperationException("No settings handler");
            return [app.Apply, app.Restore];
        }
        catch (InvalidOperationException ex)
        {
            var error = SettingsApplication.PublicError(ex.Message);
            return [() => throw new InvalidOperationException(error), () => { }];
        }
    }

    private SettingsApplication PrepareProvider(string mod, JObject json, long revision)
    {
        var host = ProviderHost(mod);
        if (ReferenceEquals(host, this) && PrepareSettings != null) return PrepareSettings(json, revision);
        var actions = SettingModuleHub.Invoke<Action[]>(host, nameof(BridgePrepare), json.ToString(Formatting.None), revision);
        if (actions is not { Length: 2 }) throw new InvalidOperationException("Settings preparation failed");
        return new(actions[0], actions[1]);
    }

    internal string? Status(string mod) => _statuses.GetValueOrDefault(mod);

    private SettingCommitResult SendProposal(SettingsDraft draft, SettingCommitResult result, string promote)
    {
        if (!result.ServerNeedsCommit || !result.Success || result.ServerSnapshotJson == null) return result;
        string mod = draft.Workspace.ModId;
        if (_session == null || _pending.ContainsKey(mod)) return new() { Error = "incompatible" };
        var packet = new SettingsCommitRequestPacket
        {
            ModId = mod, Session = _session, Schema = draft.Workspace.SchemaVersion,
            Protocol = SettingsAuthority.Protocol, Revision = result.Version, Id = Guid.NewGuid().ToString("N"),
            Json = result.ServerSnapshotJson.ToString(Formatting.None), Promote = promote, Client = _clientId
        };
        bool local = draft.Workspace.IsMultiplayer && draft.Workspace.AllDescriptors.Any(d =>
            d.Authority == SettingAuthority.Client && result.ChangedKeys.Contains(d.EffectiveId));
        _pending[mod] = new(packet.Id, result.ServerSnapshotJson, Environment.TickCount64, local, draft);
        _statuses[mod] = "waiting";
        TraceSync($"request mod={mod} id={packet.Id} rev={packet.Revision} keys={result.ServerSnapshotJson.Count}");
        try
        {
            if (_clientChannel != null) _clientChannel.SendPacket(packet);
            else Local("Server", nameof(BridgeCommit), packet);
        }
        catch (Exception ex) { _statuses[mod] = "unknown"; TraceSync($"send id={packet.Id} error={ex.GetType().Name}"); }
        return result;
    }

    // The SP bridge crosses assembly boundaries only with immutable strings.
    private static void Local(string side, string method, object packet) =>
        SettingModuleHub.Invoke(SettingModuleHub.SelectActiveCandidate(side)?.Host, method, JsonConvert.SerializeObject(packet));
    public void BridgeCommit(string json)
    {
        if (_sapi?.Server.IsDedicated == false) QueueCommit(null, JsonConvert.DeserializeObject<SettingsCommitRequestPacket>(json)!);
    }
    public void BridgeSync(string json)
    {
        if (_sapi?.Server.IsDedicated == false) QueueSync(null, JsonConvert.DeserializeObject<SettingsSyncRequestPacket>(json)!);
    }
    public void BridgeSnapshot(string json) => OnClientSnapshot(JsonConvert.DeserializeObject<SettingsSnapshotPacket>(json)!);
    public void BridgeResult(string json) => OnClientCommitResult(JsonConvert.DeserializeObject<SettingsCommitResultPacket>(json)!);

    private void RequestState(string mod = "", string id = "")
    {
        _requested = Environment.TickCount64;
        var packet = new SettingsSyncRequestPacket { Client = _clientId, Protocol = SettingsAuthority.Protocol, ModId = mod, Id = id };
        try
        {
            if (_clientChannel != null) _clientChannel.SendPacket(packet);
            else Local("Server", nameof(BridgeSync), packet);
        }
        catch { SettingLog.Write("Settings", "Waiting for settings connection"); }
    }

    private void CheckTimeout()
    {
        long now = Environment.TickCount64;
        if (_requested == 0 || _disposed) return;
        if (now - _requested > 5000 && _clientWorkspaces.Values.Any(ws => ws.RefreshPending)) RequestState();
        if (_session == null && now - _requested > 10000)
        {
            foreach (var (mod, workspace) in _clientWorkspaces)
                if (!workspace.ClientOnly) _statuses[mod] = "incompatible";
            _dialog?.RefreshFromExternal();
            RequestState();
        }
        foreach (var (mod, pending) in _pending.ToArray())
        {
            if (now - pending.At < 5000) continue;
            _statuses[mod] = "unknown";
            TraceSync($"timeout mod={mod} id={pending.Id}");
            _pending[mod] = pending with { At = now };
            RequestState(mod, pending.Id);
            _dialog?.RefreshFromExternal();
        }
    }

    private SettingsSnapshotPacket Snapshot(SettingsWorkspace ws, IServerPlayer? player, string client) => new()
    {
        Client = client, ModId = ws.ModId, Session = _authority.Session, Protocol = SettingsAuthority.Protocol,
        Version = ws.ServerVersion, Schema = ws.SchemaVersion, Json = PublicState(ws),
        Sequence = ++_sequence, CanApply = SettingModuleHub.Invoke<bool>(ProviderHost(ws.ModId), nameof(BridgeCanApply)),
        IsAdmin = player == null || player.HasPrivilege(Privilege.controlserver)
    };

    private string PublicState(SettingsWorkspace ws)
    {
        var json = ws.ExportServerSnapshotJson();
        var derived = SettingModuleHub.Invoke<string>(ProviderHost(ws.ModId), nameof(BridgeDerived), ws.ServerVersion);
        if (derived != null) json["__derived"] = JObject.Parse(derived);
        return json.ToString(Formatting.None);
    }

    private void SendState(SettingsWorkspace ws, IServerPlayer? player, string id = "", SettingsAuthority.Outcome? outcome = null)
    {
        if (!_clients.TryGetValue(player?.PlayerUID ?? "", out var client)) return;
        try
        {
            var state = Snapshot(ws, player, client);
            if (outcome == null)
            {
                if (player == null) Local("Client", nameof(BridgeSnapshot), state);
                else _serverChannel!.SendPacket(state, player);
                return;
            }
            var result = new SettingsCommitResultPacket { ModId = ws.ModId, Id = id, State = state,
                Success = outcome.Success, Error = outcome.Error };
            if (player == null) Local("Client", nameof(BridgeResult), result);
            else _serverChannel!.SendPacket(result, player);
        }
        catch (Exception ex) { TraceSync($"delivery mod={ws.ModId} error={ex.GetType().Name}"); }
    }

    private void Distribute(SettingsWorkspace ws)
    {
        if (!ws.IsMultiplayer) SendState(ws, null);
        else foreach (var player in _sapi!.World.AllOnlinePlayers.OfType<IServerPlayer>()) SendState(ws, player);
    }

    private void OnServerSyncRequest(IServerPlayer player, SettingsSyncRequestPacket packet) => QueueSync(player, packet);
    private void ForgetClient(IServerPlayer player) => _clients.Remove(player.PlayerUID);
    private void QueueSync(IServerPlayer? player, SettingsSyncRequestPacket packet) =>
        _sapi!.Event.EnqueueMainThreadTask(() =>
        {
            string author = player?.PlayerUID ?? "";
            if (_disposed || packet.Protocol != SettingsAuthority.Protocol || !Guid.TryParseExact(packet.Client, "N", out _)
                || packet.Id.Length > 32 || packet.ModId.Length > 128 || !_authority.Allow(author)) return;
            if (player != null && !ReferenceEquals(_sapi.World.PlayerByUid(author), player)) return;
            _clients[author] = packet.Client;
            EnsureRemoteProvidersRegistered();
            foreach (var provider in Manager.Providers)
            {
                if (packet.ModId.Length != 0 && provider.ModId != packet.ModId) continue;
                if (GetLocalWorkspace(provider.ModId) is not { } ws) continue;
                SendState(ws, player, packet.Id, packet.Id.Length == 0 ? null : _authority.Query(author, ws.ModId, packet.Id));
            }
        }, "settings-sync");

    private void OnServerCommitRequest(IServerPlayer player, SettingsCommitRequestPacket packet) => QueueCommit(player, packet);
    private void QueueCommit(IServerPlayer? player, SettingsCommitRequestPacket packet) =>
        _sapi!.Event.EnqueueMainThreadTask(() =>
        {
            string author = player?.PlayerUID ?? "";
            if (_disposed || !_clients.TryGetValue(author, out var client) || client != packet.Client
                || !_authority.Allow(author) || packet.ModId.Length > 128
                || packet.Id.Length > 32 || GetLocalWorkspace(packet.ModId) is not { } ws) return;
            if (player != null && !ReferenceEquals(_sapi.World.PlayerByUid(author), player)) return;
            var outcome = _authority.Commit(ws, author, player == null || player.HasPrivilege(Privilege.controlserver), packet);
            SendState(ws, player, packet.Id, outcome);
        }, "settings-commit");

    private void OnClientSnapshot(SettingsSnapshotPacket packet) =>
        _capi!.Event.EnqueueMainThreadTask(() => Receive(packet, null), "settings-state");
    private void OnClientCommitResult(SettingsCommitResultPacket packet) =>
        _capi!.Event.EnqueueMainThreadTask(() =>
        {
            if (packet.State != null && packet.ModId == packet.State.ModId) Receive(packet.State, packet);
        }, "settings-result");

    private void Receive(SettingsSnapshotPacket state, SettingsCommitResultPacket? result)
    {
        string mod = state.ModId;
        if (_disposed || state.Client != _clientId || _session != null && _session != state.Session
            || !Guid.TryParseExact(state.Session, "N", out _) || GetWorkspace(mod) is not { } ws || ws.ClientOnly) return;
        if (state.Protocol != SettingsAuthority.Protocol || state.Schema != ws.SchemaVersion || !state.CanApply
            || ProviderHost(mod).GetType().GetMethod(nameof(BridgePrepare)) == null)
        {
            _statuses[mod] = "incompatible";
            _dialog?.RefreshFromExternal();
            return;
        }
        _session = state.Session;
        _pending.TryGetValue(mod, out var pending);
        if (result != null && (pending == null || result.Id != pending.Id)) return;
        if (state.Sequence <= _received.GetValueOrDefault(mod)) return;
        if (result == null && pending != null)
        {
            if (!_deferred.TryGetValue(mod, out var last) || last.Sequence < state.Sequence) _deferred[mod] = state;
            return;
        }
        try
        {
            var json = JObject.Parse(state.Json);
            if (result?.Success == true && ws.Tracks(pending!.Draft)) ws.Sent = pending.Patch;
            bool applied = ws.ApplyServerSnapshot(json, state.Version, state.IsAdmin);
            _received[mod] = state.Sequence;
            if (result != null)
            {
                _pending.Remove(mod);
                var error = SettingsApplication.PublicError(result.Error);
                _statuses[mod] = result.Success ? "saved" : result.Error == "blocked" ? "blocked" :
                    error != "failed" ? error : pending!.Local ? "partial" :
                    result.Error is "conflict" or "unknown" or "denied" ? result.Error : "failed";
            }
            else if (!state.IsAdmin) _statuses[mod] = "denied";
            else if (Status(mod) is "denied" or "incompatible") _statuses.Remove(mod);
            if (ws.RefreshPending) _statuses[mod] = "refresh-pending";
            else if (Status(mod) == "refresh-pending") _statuses[mod] = "saved";
            TraceSync($"client mod={mod} id={result?.Id ?? "snapshot"} rev={state.Version} seq={state.Sequence} applied={applied} status={Status(mod) ?? "ready"}");
        }
        catch (Exception ex)
        {
            _statuses[mod] = result?.Success == true ? "refresh-pending" : "failed";
            TraceSync($"replica mod={mod} rev={state.Version} error={ex.GetType().Name}");
        }
        finally { ws.Sent = null; }
        if (!_pending.ContainsKey(mod) && _deferred.Remove(mod, out var newer) && newer.Sequence > state.Sequence)
        {
            Receive(newer, null);
            return;
        }
        if (!_pending.ContainsKey(mod) && ws.Ready && _queuedPreferences.Remove(mod, out var queued))
            SetValuesAndSaveLocal(mod, queued.Select(p => (p.Key, p.Value)).ToArray());
        _dialog?.RefreshFromExternal();
        SettingsChanged?.Invoke();
    }
}
