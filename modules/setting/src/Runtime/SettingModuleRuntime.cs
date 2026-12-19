using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Server;
using Vintagestory.API.MathTools;

namespace Modules.Setting;

/// <summary>
/// Shared settings module compiled into each consumer mod. All loaded copies coordinate through
/// SettingModuleHub; the highest implementation version is the active host and owns UI/network
/// while other copies expose their providers through a JSON bridge.
/// </summary>
public sealed class SettingModuleRuntime
{
    public const string ChannelName = "seraphsettinglib";
    public const string OpenHotkeyCode = "seraphsettinglib.open";

    private SettingManager? _manager;
    private ICoreAPI? _api;
    private string _sideName = "Unknown";
    private string _ownerModId = string.Empty;
    private string _ownerModVersion = string.Empty;
    private ICoreClientAPI? _capi;
    private ICoreServerAPI? _sapi;
    private IClientNetworkChannel? _clientChannel;
    private IServerNetworkChannel? _serverChannel;
    private readonly Dictionary<string, SettingsWorkspace> _clientWorkspaces = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, SettingsWorkspace> _serverWorkspaces = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, PendingSnapshot> _pendingSnapshots = new(StringComparer.OrdinalIgnoreCase);
    private GuiDialogSettings? _dialog;
    private Action? _onLevelFinalize;
    private PlayerDelegate? _onPlayerNowPlaying;
    private Action<SettingCommittedEventArgs>? _onCommitted;
    private ISettingsProvider? _localProvider;
    private SettingProviderBridge? _localProviderBridge;
    private bool _localProviderRegistered;
    private readonly HashSet<object> _registeredRemoteHosts = new();

    public SettingManager Manager => _manager ?? throw new InvalidOperationException("SettingsModSystem is not started.");
    public event Action? SettingsChanged;

    private sealed record PendingSnapshot(JObject Json, long Version, bool IsAdmin);

    public void Start(ICoreAPI api, string modId, string modVersion)
    {
        _ownerModId = modId;
        _ownerModVersion = modVersion;
        _api = api;
        _sideName = api.Side.ToString();
        if (api is ICoreClientAPI clientApi) _capi = clientApi;
        if (api is ICoreServerAPI serverApi)
        {
            _sapi = serverApi;
            VsSettingsStorage.SingleplayerServerApi = serverApi;
        }
        _manager = new SettingManager(new VsSettingsStorage(api));
        _onCommitted = OnAnyCommitted;
        SettingsEvents.Committed += _onCommitted;
        RegisterCandidate();
        if (_localProvider != null && !_localProviderRegistered)
        {
            RegisterLocalProviderWithManager();
        }
    }

    private void RegisterCandidate()
    {
        string modId = _localProvider?.ModId ?? _ownerModId;
        if (string.IsNullOrWhiteSpace(modId)) modId = GetType().Assembly.GetName().Name ?? "settings";
        string modVersion = _ownerModVersion;
        SettingModuleHub.RegisterCandidate(this, modId, SettingsVersion.ImplementationVersionString, modVersion, _sideName);
    }

    public bool RegisterProvider(ISettingsProvider provider)
    {
        _localProvider = provider;
        _localProviderBridge ??= new SettingProviderBridge(provider);
        RegisterCandidate();
        if (_manager == null || _localProviderRegistered)
        {
            return true;
        }
        return RegisterLocalProviderWithManager();
    }

    private bool RegisterLocalProviderWithManager()
    {
        if (_manager == null || _localProvider == null) return false;
        bool ok = _manager.RegisterProvider(_localProvider, out string? error);
        if (!ok)
        {
            SettingLog.Write("Settings", $"Provider '{_localProvider.ModId}' disabled: {error}");
        }
        else
        {
            _localProviderRegistered = true;
        }
        return ok;
    }

    private void EnsureRemoteProvidersRegistered()
    {
        if (_manager == null || !SettingModuleHub.IsActiveHost(this)) return;
        foreach (object other in SettingModuleHub.GetOtherHosts(this))
        {
            if (_registeredRemoteHosts.Contains(other)) continue;
            string? metadata = SettingModuleHub.Invoke<string>(other, "GetProviderMetadataJson");
            if (string.IsNullOrWhiteSpace(metadata)) continue;
            _registeredRemoteHosts.Add(other);
            try
            {
                var adapter = new RemoteProviderAdapter(other, metadata);
                if (!_manager.RegisterProvider(adapter, out string? error))
                {
                    SettingLog.Write("Settings", $"Remote provider '{adapter.ModId}' disabled: {error}");
                }
            }
            catch (Exception ex)
            {
                SettingLog.Write("Settings", $"Could not register remote provider: {ex.Message}");
            }
        }
    }

    private SettingsWorkspace? GetLocalWorkspace(string modId)
    {
        if (_manager == null || !_manager.IsProviderActive(modId)) return null;
        if (_capi != null)
        {
            if (_clientWorkspaces.TryGetValue(modId, out SettingsWorkspace? existing)) return existing;
            string worldId = ResolveWorldId(_capi.World);
            bool isSingle = _capi.IsSinglePlayer;
            bool admin = isSingle || (_capi.World.Player?.HasPrivilege(Privilege.controlserver) ?? false);
            if (_pendingSnapshots.TryGetValue(modId, out PendingSnapshot? pending)) admin = pending.IsAdmin;
            SettingsWorkspace? created = isSingle
                ? _manager.OpenSingleplayer(modId, worldId, true)
                : _manager.OpenMultiplayerClient(modId, worldId, admin);
            if (created == null) return null;
            _clientWorkspaces[modId] = created;
            if (pending != null)
            {
                created.ApplyServerSnapshot(pending.Json, pending.Version);
                _pendingSnapshots.Remove(modId);
            }
            return created;
        }
        if (_sapi != null)
        {
            if (_serverWorkspaces.TryGetValue(modId, out SettingsWorkspace? existing)) return existing;
            if (_sapi.Server.IsDedicated && _manager.GetSchema(modId) == null) return null;
            SettingsWorkspace? created = _sapi.Server.IsDedicated
                ? _manager.OpenMultiplayerServer(modId, ResolveWorldId(_sapi.World), true)
                : _manager.OpenSingleplayer(modId, ResolveWorldId(_sapi.World), true);
            if (created != null) _serverWorkspaces[modId] = created;
            return created;
        }
        return null;
    }

    public SettingsWorkspace? GetWorkspace(string modId)
    {
        if (!SettingModuleHub.IsActiveHost(this)) return null;
        EnsureRemoteProvidersRegistered();
        return GetLocalWorkspace(modId);
    }

    public JObject? ExportEffectiveJson(string modId)
    {
        if (SettingModuleHub.IsActiveHost(this))
        {
            EnsureRemoteProvidersRegistered();
            return GetLocalWorkspace(modId)?.ExportEffectiveJson();
        }
        object? host = SettingModuleHub.GetActiveHost(this);
        string? json = SettingModuleHub.Invoke<string>(host, "BridgeGetEffectiveJson", modId);
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            return JObject.Parse(json);
        }
        catch
        {
            return null;
        }
    }

    public SettingCommitResult SetValuesAndSave(string modId, params (string Key, SettingRawValue Value)[] values)
    {
        if (SettingModuleHub.IsActiveHost(this))
        {
            EnsureRemoteProvidersRegistered();
            return SetValuesAndSaveLocal(modId, values);
        }
        object? host = SettingModuleHub.GetActiveHost(this);
        if (host == null) return new SettingCommitResult { Success = false, Error = "No active settings host." };
        var payload = new JObject();
        foreach ((string key, SettingRawValue value) in values)
        {
            payload[key] = value.Token?.DeepClone() ?? JValue.CreateNull();
        }
        string? json = SettingModuleHub.Invoke<string>(host, "BridgeSetValuesAndSave", modId, JsonConvert.SerializeObject(payload, Formatting.None));
        return ParseCommitResult(json);
    }

    private SettingCommitResult SetValuesAndSaveLocal(string modId, (string Key, SettingRawValue Value)[] values)
    {
        SettingsWorkspace? workspace = GetLocalWorkspace(modId);
        if (workspace == null) return new SettingCommitResult { Success = false, Error = "Provider is not active." };
        SettingsDraft draft = workspace.CreateDraft(track: false);
        foreach ((string key, SettingRawValue value) in values)
        {
            SettingDescriptor? descriptor = workspace.AllDescriptors
                .FirstOrDefault(d => string.Equals(d.EffectiveId, key, StringComparison.OrdinalIgnoreCase) ||
                                     string.Equals(d.JsonKey, key, StringComparison.OrdinalIgnoreCase));
            if (descriptor == null)
            {
                return new SettingCommitResult { Success = false, Error = $"Unknown setting '{key}'." };
            }
            if (!draft.SetValueInternal(descriptor.EffectiveId, value))
            {
                return new SettingCommitResult { Success = false, Error = $"Invalid value for '{key}'." };
            }
        }
        return SaveDraftAndSync(draft);
    }

    public SettingCommitResult SaveDraftAndSync(SettingsDraft draft)
    {
        SettingCommitResult result = draft.Save();
        if (result.Success && result.ServerNeedsCommit && result.ServerSnapshotJson != null)
        {
            if (_capi == null || _capi.IsSinglePlayer || _clientChannel == null)
                return new SettingCommitResult { Error = "Server connection unavailable." };
            _clientChannel.SendPacket(new SettingsCommitRequestPacket
            {
                ModId = draft.Workspace.ModId,
                Json = JsonConvert.SerializeObject(result.ServerSnapshotJson, Formatting.None)
            });
        }
        SettingsChanged?.Invoke();
        return result;
    }

    public void OpenSettings()
    {
        if (_capi == null || _dialog == null) return;
        if (_dialog.IsOpened())
        {
            _dialog.Close();
            return;
        }
        _dialog.PrepareToOpen();
        _dialog.Open();
    }

    public void StartServerSide(ICoreServerAPI api)
    {
        _sapi = api;
        _sideName = api.Side.ToString();
        RegisterCandidate();
        VsSettingsStorage.SingleplayerServerApi = api;
        if (!SettingModuleHub.IsActiveHost(this)) return;
        EnsureRemoteProvidersRegistered();
        if (!api.Server.IsDedicated) return;

        _serverChannel = api.Network.RegisterChannel(ChannelName)
            .RegisterMessageType<SettingsSnapshotPacket>()
            .RegisterMessageType<SettingsCommitRequestPacket>()
            .RegisterMessageType<SettingsCommitResultPacket>()
            .RegisterMessageType<SettingsSyncRequestPacket>()
            .SetMessageHandler<SettingsCommitRequestPacket>(OnServerCommitRequest)
            .SetMessageHandler<SettingsSyncRequestPacket>(OnServerSyncRequest);

        _onPlayerNowPlaying = player => SendAllSnapshots(player);
        api.Event.PlayerNowPlaying += _onPlayerNowPlaying;
    }

    public void StartClientSide(ICoreClientAPI api)
    {
        _capi = api;
        _sideName = api.Side.ToString();
        RegisterCandidate();
        if (!SettingModuleHub.IsActiveHost(this)) return;
        EnsureRemoteProvidersRegistered();
        _clientChannel = api.Network.RegisterChannel(ChannelName)
            .RegisterMessageType<SettingsSnapshotPacket>()
            .RegisterMessageType<SettingsCommitRequestPacket>()
            .RegisterMessageType<SettingsCommitResultPacket>()
            .RegisterMessageType<SettingsSyncRequestPacket>()
            .SetMessageHandler<SettingsSnapshotPacket>(OnClientSnapshot)
            .SetMessageHandler<SettingsCommitResultPacket>(OnClientCommitResult);

        _onLevelFinalize = () =>
        {
            if (!api.IsSinglePlayer) _clientChannel?.SendPacket(new SettingsSyncRequestPacket());
        };
        api.Event.LevelFinalize += _onLevelFinalize;

        _dialog = new GuiDialogSettings(api, this);
        api.Input.RegisterHotKey(OpenHotkeyCode, SettingLocalization.Get("seraphsettinglib", "hotkey-open"), GlKeys.O, HotkeyType.GUIOrOtherControls, ctrlPressed: true, altPressed: true);
        api.Input.SetHotKeyHandler(OpenHotkeyCode, _ =>
        {
            OpenSettings();
            return true;
        });
    }

    private void SendAllSnapshots(IServerPlayer player)
    {
        if (_manager == null || _sapi == null || _serverChannel == null) return;
        EnsureRemoteProvidersRegistered();
        bool isAdmin = player.HasPrivilege(Privilege.controlserver);
        foreach (ISettingsProvider provider in _manager.Providers)
        {
            SettingsWorkspace? workspace = GetLocalWorkspace(provider.ModId);
            if (workspace == null) continue;
            JObject snapshot = workspace.ExportServerSnapshotJson();
            _serverChannel.SendPacket(new SettingsSnapshotPacket
            {
                ModId = provider.ModId,
                Json = JsonConvert.SerializeObject(snapshot, Formatting.None),
                Version = workspace.ServerVersion,
                IsAdmin = isAdmin
            }, player);
        }
    }

    private void OnServerSyncRequest(IServerPlayer player, SettingsSyncRequestPacket packet)
    {
        SendAllSnapshots(player);
    }

    private void OnServerCommitRequest(IServerPlayer player, SettingsCommitRequestPacket packet)
    {
        if (_serverChannel == null || _manager == null) return;
        if (!player.HasPrivilege(Privilege.controlserver))
        {
            _serverChannel.SendPacket(new SettingsCommitResultPacket
            {
                ModId = packet.ModId,
                Success = false,
                Error = "Privilege.controlserver required."
            }, player);
            return;
        }
        SettingsWorkspace? workspace = GetLocalWorkspace(packet.ModId);
        if (workspace == null)
        {
            _serverChannel.SendPacket(new SettingsCommitResultPacket { ModId = packet.ModId, Success = false, Error = "Provider is not active." }, player);
            return;
        }
        try
        {
            JObject proposed = JObject.Parse(packet.Json);
            SettingCommitResult result = workspace.CommitServerSettings(proposed, isAdmin: true);
            _serverChannel.SendPacket(new SettingsCommitResultPacket
            {
                ModId = packet.ModId,
                Success = result.Success,
                Error = result.Error ?? string.Empty
            }, player);
            if (!result.Success) return;

            JObject snapshot = workspace.ExportServerSnapshotJson();
            string json = JsonConvert.SerializeObject(snapshot, Formatting.None);
            foreach (IPlayer online in _sapi!.World.AllOnlinePlayers)
            {
                if (online is not IServerPlayer serverPlayer) continue;
                _serverChannel.SendPacket(new SettingsSnapshotPacket
                {
                    ModId = packet.ModId,
                    Json = json,
                    Version = workspace.ServerVersion,
                    IsAdmin = serverPlayer.HasPrivilege(Privilege.controlserver)
                }, serverPlayer);
            }
        }
        catch (Exception ex)
        {
            SettingLog.Write("Settings", $"Rejected commit for '{packet.ModId}': {ex.Message}");
            _serverChannel.SendPacket(new SettingsCommitResultPacket { ModId = packet.ModId, Success = false, Error = ex.Message }, player);
        }
    }

    private void OnClientSnapshot(SettingsSnapshotPacket packet)
    {
        if (_manager == null || _capi == null) return;
        if (!_manager.IsProviderActive(packet.ModId)) return;
        JObject json;
        try
        {
            json = JObject.Parse(packet.Json);
        }
        catch (JsonException ex)
        {
            SettingLog.Write("Settings", $"Ignored invalid snapshot for '{packet.ModId}': {ex.Message}");
            return;
        }
        if (_clientWorkspaces.TryGetValue(packet.ModId, out SettingsWorkspace? workspace))
        {
            bool changed = workspace.ApplyServerSnapshot(json, packet.Version, packet.IsAdmin);
            if (changed)
            {
                SettingsChanged?.Invoke();
                if (_dialog != null && _dialog.IsOpened() && _dialog.SelectedModId == packet.ModId)
                {
                    _capi.Event.EnqueueMainThreadTask(() => _dialog?.RefreshFromExternal(), "seraphsettinglib-refresh");
                }
            }
            return;
        }
        _pendingSnapshots[packet.ModId] = new PendingSnapshot(json, packet.Version, packet.IsAdmin);
        if (_dialog != null && _dialog.IsOpened() && _dialog.SelectedModId == packet.ModId)
        {
            _capi.Event.EnqueueMainThreadTask(() => _dialog?.RefreshFromExternal(), "seraphsettinglib-refresh");
        }
    }

    private void OnClientCommitResult(SettingsCommitResultPacket packet)
    {
        if (!packet.Success)
        {
            SettingLog.Write("Settings", $"Server rejected settings for '{packet.ModId}': {packet.Error}");
            _capi?.Event.EnqueueMainThreadTask(() => _dialog?.ShowRejection(packet.ModId), "settings-rejected");
        }
        SettingsChanged?.Invoke();
    }

    private void OnAnyCommitted(SettingCommittedEventArgs args)
    {
        if (_capi != null && _dialog != null && _dialog.IsOpened())
        {
            _capi.Event.EnqueueMainThreadTask(() => _dialog?.RefreshFromExternal(), "seraphsettinglib-refresh");
        }
        if (!SettingModuleHub.IsActiveHost(this)) return;
        string effectiveJson = JsonConvert.SerializeObject(args.EffectiveJson, Formatting.None);
        string contextJson = SettingProviderBridge.CommitContextJson(args.Context);
        foreach (object other in SettingModuleHub.GetOtherHosts(this))
        {
            SettingModuleHub.Invoke(other, "BridgeRaiseCommitted", args.ModId, args.Authority.ToString(), effectiveJson, contextJson);
        }
    }

    private static string ResolveWorldId(Vintagestory.API.Common.IWorldAccessor world)
    {
        string? id = world.SavegameIdentifier;
        return string.IsNullOrWhiteSpace(id) ? "local" : id;
    }

    // ---- Cross-assembly bridge methods (only BCL/JSON types in signatures) ----

    public string GetProviderMetadataJson() => _localProviderBridge?.GetMetadataJson() ?? string.Empty;

    public string GetProviderSchemaJson() => _localProviderBridge?.GetSchemaJson() ?? string.Empty;

    public string TryNormalizeDescriptorJson(string descriptorId, string? rawJson, bool hasToken) =>
        _localProviderBridge?.TryNormalizeDescriptorJson(descriptorId, rawJson, hasToken) ?? "{\"success\":false}";

    public string NormalizeProviderJson(string fullJson, string? changedKey, bool hasChangedKey, string authorityName, string contextJson) =>
        _localProviderBridge?.NormalizeProviderJson(fullJson, changedKey, hasChangedKey, authorityName, contextJson) ?? fullJson;

    public string MigrateProviderLayerJson(string json, int fromVersion, int toVersion, string authorityName) =>
        _localProviderBridge?.MigrateProviderLayerJson(json, fromVersion, toVersion, authorityName) ?? json;

    public void OnProviderCommittedJson(string json, string authorityName, string contextJson)
    {
        _localProviderBridge?.OnProviderCommittedJson(json, authorityName, contextJson);
    }

    public string BridgeGetEffectiveJson(string modId)
    {
        if (!SettingModuleHub.IsActiveHost(this))
        {
            object? host = SettingModuleHub.GetActiveHost(this);
            return SettingModuleHub.Invoke<string>(host, "BridgeGetEffectiveJson", modId) ?? string.Empty;
        }
        EnsureRemoteProvidersRegistered();
        JObject? json = GetLocalWorkspace(modId)?.ExportEffectiveJson();
        return json == null ? string.Empty : JsonConvert.SerializeObject(json, Formatting.None);
    }

    public string BridgeSetValuesAndSave(string modId, string valuesJson)
    {
        if (!SettingModuleHub.IsActiveHost(this))
        {
            object? host = SettingModuleHub.GetActiveHost(this);
            return SettingModuleHub.Invoke<string>(host, "BridgeSetValuesAndSave", modId, valuesJson) ?? string.Empty;
        }
        EnsureRemoteProvidersRegistered();
        var values = new List<(string Key, SettingRawValue Value)>();
        try
        {
            JObject payload = JObject.Parse(valuesJson);
            foreach (JProperty property in payload.Properties())
            {
                values.Add((property.Name, SettingRawValue.From(property.Value)));
            }
        }
        catch (Exception ex)
        {
            return SerializeCommitResult(new SettingCommitResult { Success = false, Error = ex.Message });
        }
        return SerializeCommitResult(SetValuesAndSaveLocal(modId, values.ToArray()));
    }

    public void BridgeRaiseCommitted(string modId, string authorityName, string effectiveJson, string contextJson)
    {
        SettingAuthority authority = Enum.TryParse(authorityName, ignoreCase: true, out SettingAuthority parsedAuthority)
            ? parsedAuthority
            : SettingAuthority.Server;
        SettingCommitContext context = SettingProviderBridge.ParseCommitContext(contextJson);
        JObject effective;
        try
        {
            effective = JObject.Parse(effectiveJson);
        }
        catch
        {
            effective = new JObject();
        }
        SettingsEvents.Raise(new SettingCommittedEventArgs
        {
            ModId = modId,
            Authority = authority,
            Context = context,
            EffectiveJson = effective
        });
    }

    private static string SerializeCommitResult(SettingCommitResult result)
    {
        return JsonConvert.SerializeObject(new JObject
        {
            ["success"] = result.Success,
            ["error"] = result.Error,
            ["version"] = result.Version,
            ["serverNeedsCommit"] = result.ServerNeedsCommit
        }, Formatting.None);
    }

    private static SettingCommitResult ParseCommitResult(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return new SettingCommitResult { Success = false, Error = "No response from active settings host." };
        }
        try
        {
            JObject obj = JObject.Parse(json);
            return new SettingCommitResult
            {
                Success = obj.Value<bool?>("success") ?? false,
                Error = obj.Value<string>("error"),
                Version = obj.Value<long?>("version") ?? 0,
                ServerNeedsCommit = obj.Value<bool?>("serverNeedsCommit") ?? false
            };
        }
        catch (Exception ex)
        {
            return new SettingCommitResult { Success = false, Error = ex.Message };
        }
    }

    public void Dispose()
    {
        SettingModuleHub.UnregisterCandidate(this);
        if (_onCommitted != null) SettingsEvents.Committed -= _onCommitted;
        if (_sapi != null && _onPlayerNowPlaying != null) _sapi.Event.PlayerNowPlaying -= _onPlayerNowPlaying;
        if (_capi != null && _onLevelFinalize != null) _capi.Event.LevelFinalize -= _onLevelFinalize;
        _dialog?.Dispose();
    }
}
