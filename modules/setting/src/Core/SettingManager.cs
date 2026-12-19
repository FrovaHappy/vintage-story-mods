using Newtonsoft.Json.Linq;

namespace Modules.Setting;

public enum SettingsEnvironment
{
    Singleplayer,
    MultiplayerClient,
    MultiplayerServer
}

public static class SettingsVersion
{
    public static readonly Version ApiVersion = new(1, 0, 0);
    public static readonly Version ImplementationVersion = new(1, 1, 0);
    public const string ApiVersionString = "1.0.0";
    public const string ImplementationVersionString = "1.1.0";

    public static bool IsCompatible(string requiredApiRange, Version? apiVersion = null)
    {
        Version api = apiVersion ?? ApiVersion;
        if (string.IsNullOrWhiteSpace(requiredApiRange)) return false;
        string range = requiredApiRange.Trim();

        if (range.StartsWith('[') || range.StartsWith('('))
        {
            int close = range.IndexOfAny([']', ')']);
            if (close < 0) return false;
            bool includeMin = range[0] == '[';
            bool includeMax = range[close] == ']';
            string[] parts = range[1..close].Split(',');
            Version? min = null, max = null;
            if (parts.Length > 0 && !string.IsNullOrWhiteSpace(parts[0]) && Version.TryParse(parts[0].Trim(), out Version? parsedMin)) min = parsedMin;
            if (parts.Length > 1 && !string.IsNullOrWhiteSpace(parts[1]) && Version.TryParse(parts[1].Trim(), out Version? parsedMax)) max = parsedMax;
            if (min == null && max == null) return false;
            if (min != null)
            {
                int cmp = api.CompareTo(min);
                if (cmp < 0 || (cmp == 0 && !includeMin)) return false;
            }
            if (max != null)
            {
                int cmp = api.CompareTo(max);
                if (cmp > 0 || (cmp == 0 && !includeMax)) return false;
            }
            return true;
        }

        if (range.Contains(".."))
        {
            string[] parts = range.Split("..", 2);
            if (!Version.TryParse(parts[0].Trim(), out Version? min)) return false;
            if (api < min) return false;
            if (!string.IsNullOrWhiteSpace(parts[1]) && Version.TryParse(parts[1].Trim(), out Version? max))
            {
                return api <= max;
            }
            return true;
        }

        return Version.TryParse(range, out Version? exact) && api == exact;
    }
}

public sealed class SettingCommitResult
{
    public bool Success { get; init; }
    public string? Error { get; init; }
    public long Version { get; init; }
    public JObject? ServerSnapshotJson { get; init; }
    public bool ServerNeedsCommit { get; init; }
    public IReadOnlyList<string> ChangedKeys { get; init; } = Array.Empty<string>();
}

internal sealed class LayerDocument
{
    public Dictionary<string, JToken> Values { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public JObject Extras { get; set; } = new();
    public int SchemaVersion { get; set; }
}

internal sealed class ProviderRuntime
{
    public required ISettingsProvider Provider { get; init; }
    public required SettingRegistry Registry { get; init; }
    public Dictionary<string, SettingDescriptor> Descriptors { get; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, SettingDescriptor> VisibleDescriptors { get; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, SettingDescriptor> ByJsonKey { get; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, JToken> Defaults { get; } = new(StringComparer.OrdinalIgnoreCase);

    public void BuildDefaults()
    {
        foreach (SettingDescriptor descriptor in Registry.Descriptors)
        {
            Descriptors[descriptor.EffectiveId] = descriptor;
            if (descriptor.IsVisible) VisibleDescriptors[descriptor.EffectiveId] = descriptor;
            if (!ByJsonKey.ContainsKey(descriptor.JsonKey)) ByJsonKey[descriptor.JsonKey] = descriptor;
            Defaults[descriptor.EffectiveId] = descriptor.DefaultRaw.Token ?? JValue.CreateNull();
        }
    }
}

public sealed class SettingManager
{
    private readonly ISettingsStorage _storage;
    private readonly Dictionary<string, ProviderRuntime> _providers = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<string> _disabledProviders = new();

    public ISettingsStorage Storage => _storage;
    public IReadOnlyList<string> DisabledProviders => _disabledProviders;

    public SettingManager(ISettingsStorage storage)
    {
        _storage = storage;
    }

    public bool RegisterProvider(ISettingsProvider provider, out string? error)
    {
        error = null;
        if (_providers.ContainsKey(provider.ModId))
        {
            error = $"Provider '{provider.ModId}' is already registered.";
            SettingLog.Write("Settings", error);
            return false;
        }
        if (!SettingsVersion.IsCompatible(provider.RequiredApiRange, SettingsVersion.ApiVersion))
        {
            error = $"Provider '{provider.ModId}' requires API {provider.RequiredApiRange}, library API is {SettingsVersion.ApiVersionString}.";
            _disabledProviders.Add(provider.ModId);
            SettingLog.Write("Settings", error);
            return false;
        }

        var registry = new SettingRegistry();
        provider.Register(registry);
        var runtime = new ProviderRuntime { Provider = provider, Registry = registry };
        runtime.BuildDefaults();
        _providers[provider.ModId] = runtime;
        return true;
    }

    public bool IsProviderActive(string modId) => _providers.ContainsKey(modId);

    public IReadOnlyList<ISettingsProvider> Providers =>
        _providers.Values.OrderBy(p => p.Provider.DisplayName, StringComparer.OrdinalIgnoreCase).Select(p => p.Provider).ToList();

    public SettingRegistry? GetSchema(string modId) =>
        _providers.TryGetValue(modId, out ProviderRuntime? runtime) ? runtime.Registry : null;

    internal ProviderRuntime GetRuntime(string modId) =>
        _providers.TryGetValue(modId, out ProviderRuntime? runtime)
            ? runtime
            : throw new InvalidOperationException($"Provider '{modId}' is not registered.");

    public SettingsWorkspace? OpenSingleplayer(string modId, string worldId, bool isAdmin = true)
    {
        if (!_providers.TryGetValue(modId, out ProviderRuntime? runtime)) return null;
        return SettingsWorkspace.OpenSingleplayer(this, runtime, worldId, isAdmin);
    }

    public SettingsWorkspace? OpenMultiplayerServer(string modId, string worldId, bool isAdmin)
    {
        if (!_providers.TryGetValue(modId, out ProviderRuntime? runtime)) return null;
        return SettingsWorkspace.OpenMultiplayerServer(this, runtime, worldId, isAdmin);
    }

    public SettingsWorkspace? OpenMultiplayerClient(string modId, string worldId, bool isAdmin)
    {
        if (!_providers.TryGetValue(modId, out ProviderRuntime? runtime)) return null;
        return SettingsWorkspace.OpenMultiplayerClient(this, runtime, worldId, isAdmin);
    }
}

public sealed class SettingsWorkspace
{
    private const string SchemaVersionKey = "__schemaVersion";
    private readonly SettingManager _manager;
    private readonly ProviderRuntime _runtime;
    private readonly Dictionary<string, JToken> _values = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, JToken> _baseline = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, JToken> _defaults = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, JToken> _globalClient = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, JToken> _globalServer = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, JToken> _worldOverrides = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, JToken> _serverValues = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, JToken> _isolatedClient = new(StringComparer.OrdinalIgnoreCase);
    private JObject _globalClientExtras = new();
    private JObject _globalServerExtras = new();
    private JObject _worldExtras = new();
    private JObject _serverExtras = new();
    private JObject _isolatedClientExtras = new();
    private long _serverVersion;
    private bool _receivedSnapshot;
    private Dictionary<string, JToken>? _effectiveGlobal;
    private SettingsDraft? _activeDraft;

    public string ModId => _runtime.Provider.ModId;
    public string DisplayName => _runtime.Provider.DisplayName;
    public string LogoAsset => _runtime.Provider.LogoAsset;
    public string WorldId { get; }
    public SettingsEnvironment Environment { get; }
    public bool IsAdmin { get; private set; }
    public bool IsMultiplayer => Environment != SettingsEnvironment.Singleplayer;
    public long ServerVersion => _serverVersion;
    public SettingRegistry Schema => _runtime.Registry;
    public IReadOnlyList<SettingDescriptor> VisibleDescriptors =>
        _runtime.VisibleDescriptors.Values.OrderBy(d => d.Order).ToList();
    public IReadOnlyList<SettingDescriptor> AllDescriptors => _runtime.Registry.Descriptors;

    private SettingsWorkspace(SettingManager manager, ProviderRuntime runtime, SettingsEnvironment environment, string worldId, bool isAdmin)
    {
        _manager = manager;
        _runtime = runtime;
        Environment = environment;
        WorldId = worldId;
        IsAdmin = isAdmin;
        foreach (KeyValuePair<string, JToken> pair in runtime.Defaults)
        {
            _defaults[pair.Key] = pair.Value.DeepClone();
        }
    }

    internal static SettingsWorkspace OpenSingleplayer(SettingManager manager, ProviderRuntime runtime, string worldId, bool isAdmin)
    {
        var ws = new SettingsWorkspace(manager, runtime, SettingsEnvironment.Singleplayer, worldId, isAdmin);
        ws.LoadSingleplayer();
        return ws;
    }

    internal static SettingsWorkspace OpenMultiplayerServer(SettingManager manager, ProviderRuntime runtime, string worldId, bool isAdmin)
    {
        var ws = new SettingsWorkspace(manager, runtime, SettingsEnvironment.MultiplayerServer, worldId, isAdmin);
        ws.LoadMultiplayerServer();
        return ws;
    }

    internal static SettingsWorkspace OpenMultiplayerClient(SettingManager manager, ProviderRuntime runtime, string worldId, bool isAdmin)
    {
        var ws = new SettingsWorkspace(manager, runtime, SettingsEnvironment.MultiplayerClient, worldId, isAdmin);
        ws.LoadMultiplayerClient();
        return ws;
    }

    private void LoadSingleplayer()
    {
        JObject? clientRaw = _manager.Storage.LoadGlobal(ModId, SettingAuthority.Client);
        JObject? serverRaw = _manager.Storage.LoadGlobal(ModId, SettingAuthority.Server);
        bool clientChanged = false, serverChanged = false;

        // Migración genérica del formato combinado legado: mover claves de servidor al archivo de servidor.
        if (clientRaw != null)
        {
            JObject server = serverRaw ?? new JObject();
            foreach (SettingDescriptor descriptor in _runtime.Registry.Descriptors.Where(d => d.Authority == SettingAuthority.Server))
            {
                JProperty? prop = FindProperty(clientRaw, descriptor.JsonKey);
                if (prop == null) continue;
                if (FindProperty(server, descriptor.JsonKey) == null)
                {
                    server[descriptor.JsonKey] = prop.Value.DeepClone();
                    serverChanged = true;
                }
                prop.Remove();
                clientChanged = true;
            }
            serverRaw = server;
        }

        LayerDocument clientDoc = ParseLayer(clientRaw, SettingAuthority.Client, ref clientChanged);
        LayerDocument serverDoc = ParseLayer(serverRaw, SettingAuthority.Server, ref serverChanged);
        if (clientChanged && clientRaw != null) SaveGlobalFile(SettingAuthority.Client, clientDoc);
        if (serverChanged && serverRaw != null) SaveGlobalFile(SettingAuthority.Server, serverDoc);

        _globalClient.Clear(); CopyInto(_globalClient, clientDoc.Values);
        _globalServer.Clear(); CopyInto(_globalServer, serverDoc.Values);
        _globalClientExtras = (JObject)clientDoc.Extras.DeepClone();
        _globalServerExtras = (JObject)serverDoc.Extras.DeepClone();

        JObject? worldRaw = _manager.Storage.LoadWorldOverride(WorldId, ModId);
        bool worldChanged = false;
        LayerDocument worldDoc = ParseLayer(worldRaw, null, ref worldChanged);
        _worldOverrides.Clear(); CopyInto(_worldOverrides, worldDoc.Values);
        _worldExtras = (JObject)worldDoc.Extras.DeepClone();

        RebuildEffectiveSingleplayer();
        NormalizeValues(_values, null);
        UpdateBaselineFromValues();
    }

    private void LoadMultiplayerServer()
    {
        JObject? raw = _manager.Storage.LoadServerConfig(ModId, WorldId);
        bool changed = false;
        LayerDocument doc = ParseLayer(raw, SettingAuthority.Server, ref changed);
        _serverValues.Clear(); CopyInto(_serverValues, doc.Values);
        _serverExtras = (JObject)doc.Extras.DeepClone();
        _serverVersion = _manager.Storage.LoadServerVersion(ModId, WorldId);

        _values.Clear();
        CopyInto(_values, _defaults);
        ApplyLayer(_values, _serverValues);
        NormalizeValues(_values, null);
        UpdateBaselineFromValues();
    }

    private void LoadMultiplayerClient()
    {
        JObject? raw = _manager.Storage.LoadIsolatedClient(ModId, WorldId);
        bool changed = false;
        LayerDocument doc = ParseLayer(raw, SettingAuthority.Client, ref changed);
        _isolatedClient.Clear(); CopyInto(_isolatedClient, doc.Values);
        _isolatedClientExtras = (JObject)doc.Extras.DeepClone();

        _serverVersion = _manager.Storage.LoadServerVersion(ModId, WorldId);
        _values.Clear();
        CopyInto(_values, _defaults);
        ApplyLayer(_values, _isolatedClient);
        NormalizeValues(_values, null);
        UpdateBaselineFromValues();
    }

    private JObject SaveGlobalFile(SettingAuthority authority, LayerDocument doc)
    {
        JObject file = BuildFullJson(authority, doc.Values, doc.Extras);
        _manager.Storage.SaveGlobal(ModId, authority, file);
        return file;
    }

    private LayerDocument ParseLayer(JObject? raw, SettingAuthority? authority, ref bool changed)
    {
        var doc = new LayerDocument();
        if (raw == null) return doc;

        JObject working = (JObject)raw.DeepClone();
        JProperty? versionProp = FindProperty(working, SchemaVersionKey);
        if (versionProp != null)
        {
            doc.SchemaVersion = versionProp.Value.Value<int?>() ?? 0;
            versionProp.Remove();
        }

        foreach (SettingDescriptor descriptor in _runtime.Registry.Descriptors)
        {
            if (authority.HasValue && descriptor.Authority != authority.Value) continue;
            JProperty? prop = FindProperty(working, descriptor.JsonKey);
            if (prop == null) continue;
            if (descriptor.TryNormalize(SettingRawValue.From(prop.Value), out SettingRawValue normalized) && normalized.Token != null)
            {
                doc.Values[descriptor.EffectiveId] = normalized.Token;
            }
            else
            {
                SettingLog.Write("Settings", $"Valor inválido descartado en '{ModId}.{descriptor.JsonKey}'.");
            }
            prop.Remove();
        }

        doc.Extras = working;
        int currentVersion = _runtime.Provider.SchemaVersion;
        if (doc.SchemaVersion < currentVersion)
        {
            JObject migrated = new JObject();
            foreach (KeyValuePair<string, JToken> pair in doc.Values) migrated[pair.Key] = pair.Value.DeepClone();
            foreach (JProperty extra in doc.Extras.Properties()) migrated[extra.Name] = extra.Value.DeepClone();
            foreach (ISettingHook hook in _runtime.Registry.Hooks)
            {
                migrated = hook.MigrateLayer(migrated, doc.SchemaVersion, currentVersion, authority ?? SettingAuthority.Client);
            }
            doc.Values.Clear();
            JObject extras = (JObject)migrated.DeepClone();
            JProperty? version = FindProperty(extras, SchemaVersionKey);
            version?.Remove();
            foreach (SettingDescriptor descriptor in _runtime.Registry.Descriptors)
            {
                if (authority.HasValue && descriptor.Authority != authority.Value) continue;
                JProperty? prop = FindProperty(extras, descriptor.JsonKey);
                if (prop == null) continue;
                if (descriptor.TryNormalize(SettingRawValue.From(prop.Value), out SettingRawValue normalized) && normalized.Token != null)
                {
                    doc.Values[descriptor.EffectiveId] = normalized.Token;
                }
                prop.Remove();
            }
            doc.Extras = extras;
            doc.SchemaVersion = currentVersion;
            changed = true;
        }

        return doc;
    }

    private static JProperty? FindProperty(JObject obj, string name)
    {
        return obj.Properties().FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
    }

    private static void CopyInto(Dictionary<string, JToken> target, Dictionary<string, JToken> source)
    {
        foreach (KeyValuePair<string, JToken> pair in source) target[pair.Key] = pair.Value.DeepClone();
    }

    private static void ApplyLayer(Dictionary<string, JToken> target, Dictionary<string, JToken> layer)
    {
        foreach (KeyValuePair<string, JToken> pair in layer)
        {
            if (target.ContainsKey(pair.Key)) target[pair.Key] = pair.Value.DeepClone();
        }
    }

    private void RebuildEffectiveSingleplayer()
    {
        _values.Clear();
        CopyInto(_values, _defaults);
        ApplyLayer(_values, _globalClient);
        ApplyLayer(_values, _globalServer);
        foreach (KeyValuePair<string, JToken> pair in _worldOverrides)
        {
            if (_runtime.Descriptors.TryGetValue(pair.Key, out SettingDescriptor? descriptor) && descriptor.SupportsWorldOverride)
            {
                _values[pair.Key] = pair.Value.DeepClone();
            }
        }
    }

    private void UpdateBaselineFromValues()
    {
        _baseline.Clear();
        CopyInto(_baseline, _values);
    }

    private Dictionary<string, JToken> ResolveGlobalEffective()
    {
        if (_effectiveGlobal != null) return _effectiveGlobal;
        var global = new Dictionary<string, JToken>(StringComparer.OrdinalIgnoreCase);
        CopyInto(global, _defaults);
        ApplyLayer(global, _globalClient);
        ApplyLayer(global, _globalServer);
        NormalizeValues(global, null);
        return _effectiveGlobal = global;
    }

    private void NormalizeValues(Dictionary<string, JToken> values, string? changedKey)
    {
        NormalizeAuthorityValues(values, SettingAuthority.Client, changedKey, always: Environment == SettingsEnvironment.Singleplayer || Environment == SettingsEnvironment.MultiplayerClient);
        NormalizeAuthorityValues(values, SettingAuthority.Server, changedKey, always: Environment != SettingsEnvironment.MultiplayerClient);
    }

    private void NormalizeAuthorityValues(Dictionary<string, JToken> values, SettingAuthority authority, string? changedKey, bool always)
    {
        if (!always)
        {
            bool hasAuthority = _runtime.Registry.Descriptors.Any(d => d.Authority == authority && d.ConfigType != null);
            if (!hasAuthority) return;
        }

        var tree = new JObject();
        foreach (SettingDescriptor descriptor in _runtime.Registry.Descriptors.Where(d => d.Authority == authority))
        {
            JToken token = values.TryGetValue(descriptor.EffectiveId, out JToken? v)
                ? v.DeepClone()
                : descriptor.DefaultRaw.Token?.DeepClone() ?? JValue.CreateNull();
            tree[descriptor.JsonKey] = token;
        }

        if (tree.Count == 0) return;
        var context = new SettingHookContext { ModId = ModId, IsMultiplayer = IsMultiplayer, IsAdmin = IsAdmin, WorldId = WorldId, IsServer = Environment != SettingsEnvironment.MultiplayerClient };
        foreach (ISettingHook hook in _runtime.Registry.Hooks)
        {
            tree = hook.Normalize(tree, changedKey, authority, context);
        }
        foreach (SettingDescriptor descriptor in _runtime.Registry.Descriptors.Where(d => d.Authority == authority))
        {
            if (FindProperty(tree, descriptor.JsonKey) is JProperty prop &&
                descriptor.TryNormalize(SettingRawValue.From(prop.Value), out SettingRawValue normalized) &&
                normalized.Token != null)
            {
                values[descriptor.EffectiveId] = normalized.Token;
            }
        }
    }

    private JObject BuildFullJson(SettingAuthority authority, Dictionary<string, JToken> values, JObject extras, long? version = null)
    {
        var result = new JObject();
        foreach (SettingDescriptor descriptor in _runtime.Registry.Descriptors.Where(d => d.Authority == authority))
        {
            JToken token = values.TryGetValue(descriptor.EffectiveId, out JToken? v)
                ? v.DeepClone()
                : descriptor.DefaultRaw.Token?.DeepClone() ?? JValue.CreateNull();
            result[descriptor.JsonKey] = token;
        }
        foreach (JProperty property in extras.Properties())
        {
            if (FindProperty(result, property.Name) == null) result[property.Name] = property.Value.DeepClone();
        }
        result[SchemaVersionKey] = version ?? _runtime.Provider.SchemaVersion;
        return result;
    }

    private JObject BuildSparseJson(Dictionary<string, JToken> overrides)
    {
        var result = new JObject();
        foreach (KeyValuePair<string, JToken> pair in overrides.OrderBy(p => p.Key, StringComparer.OrdinalIgnoreCase))
        {
            if (_runtime.Descriptors.TryGetValue(pair.Key, out SettingDescriptor? descriptor))
            {
                result[descriptor.JsonKey] = pair.Value.DeepClone();
            }
        }
        return result;
    }

    public SettingRawValue GetValue(string id)
    {
        return _values.TryGetValue(id, out JToken? token) ? new SettingRawValue(token.DeepClone()) : SettingRawValue.Null;
    }

    public JObject ExportEffectiveJson()
    {
        var result = new JObject();
        foreach (SettingDescriptor descriptor in _runtime.Registry.Descriptors)
        {
            if (_values.TryGetValue(descriptor.EffectiveId, out JToken? token)) result[descriptor.JsonKey] = token.DeepClone();
        }
        return result;
    }

    public bool IsSettingReadOnly(SettingDescriptor descriptor)
    {
        if (Environment == SettingsEnvironment.Singleplayer)
        {
            return !descriptor.IsVisible || !descriptor.SupportsWorldOverride;
        }
        if (Environment == SettingsEnvironment.MultiplayerServer)
        {
            return descriptor.Authority != SettingAuthority.Server || !IsAdmin;
        }
        if (descriptor.Authority == SettingAuthority.Server) return !IsAdmin;
        return false;
    }

    public SettingsDraft CreateDraft() => CreateDraft(track: true);

    internal SettingsDraft CreateDraft(bool track)
    {
        var draft = new SettingsDraft(this);
        foreach (SettingDescriptor descriptor in _runtime.Registry.Descriptors)
        {
            JToken token = _values.TryGetValue(descriptor.EffectiveId, out JToken? v)
                ? v.DeepClone()
                : descriptor.DefaultRaw.Token?.DeepClone() ?? JValue.CreateNull();
            draft.Values[descriptor.EffectiveId] = token;
            JToken baseToken = _baseline.TryGetValue(descriptor.EffectiveId, out JToken? b)
                ? b.DeepClone()
                : token.DeepClone();
            draft.Baseline[descriptor.EffectiveId] = baseToken;
        }
        if (track) _activeDraft = draft;
        return draft;
    }

    public SettingRawValue GetDefaultValue(string id)
    {
        return _runtime.Descriptors.TryGetValue(id, out SettingDescriptor? descriptor) ? descriptor.DefaultRaw : SettingRawValue.Null;
    }

    internal bool TryNormalizeForDescriptor(string id, SettingRawValue raw, out SettingRawValue normalized)
    {
        if (_runtime.Descriptors.TryGetValue(id, out SettingDescriptor? descriptor) &&
            descriptor.TryNormalize(raw, out normalized))
        {
            normalized = new SettingRawValue(normalized.Token?.DeepClone());
            return true;
        }
        normalized = default;
        return false;
    }

    internal void NormalizeDraft(SettingsDraft draft, string? changedKey)
    {
        NormalizeValues(draft.Values, changedKey);
    }

    internal SettingState Describe(SettingsDraft draft, string id)
    {
        var descriptor = _runtime.Descriptors[id];
        var origin = descriptor.Authority == SettingAuthority.Client ? SettingOrigin.Local : SettingOrigin.Server;
        JToken? global = null, world = null;
        if (!IsMultiplayer)
        {
            global = ResolveGlobalEffective()[id];
            if (descriptor.SupportsWorldOverride) _worldOverrides.TryGetValue(id, out world);
            origin = world != null ? SettingOrigin.World :
                _globalClient.ContainsKey(id) || _globalServer.ContainsKey(id) ? SettingOrigin.Global : SettingOrigin.Default;
        }
        return new SettingState(origin, draft.IsPending(id), !JToken.DeepEquals(draft.Baseline[id], _defaults[id]),
            IsSettingReadOnly(descriptor), SettingRawValue.From(global), SettingRawValue.From(world));
    }

    public JObject ExportServerSnapshotJson()
    {
        return BuildFullJson(SettingAuthority.Server, _serverValues, _serverExtras, _serverVersion);
    }

    public SettingCommitResult SaveDraft(SettingsDraft draft)
    {
        try
        {
            return Environment switch
            {
                SettingsEnvironment.Singleplayer => SaveSingleplayer(draft),
                SettingsEnvironment.MultiplayerServer => SaveMultiplayerServer(draft),
                _ => SaveMultiplayerClient(draft)
            };
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            SettingLog.Write("Settings", $"Could not save {ModId}: {ex.Message}");
            return new SettingCommitResult { Error = ex.Message };
        }
    }

    private List<string> ChangedIds(SettingsDraft draft)
    {
        return draft.DirtyKeys.ToList();
    }

    private SettingCommitResult SaveSingleplayer(SettingsDraft draft)
    {
        NormalizeValues(draft.Values, null);
        List<string> changed = ChangedIds(draft);

        Dictionary<string, JToken> global = ResolveGlobalEffective();
        var newOverrides = new Dictionary<string, JToken>(StringComparer.OrdinalIgnoreCase);
        foreach (SettingDescriptor descriptor in _runtime.Registry.Descriptors)
        {
            if (!descriptor.SupportsWorldOverride) continue;
            if (!draft.Values.TryGetValue(descriptor.EffectiveId, out JToken? value)) continue;
            if (!draft.IsPending(descriptor.EffectiveId))
            {
                if (_worldOverrides.TryGetValue(descriptor.EffectiveId, out var existing))
                    newOverrides[descriptor.EffectiveId] = existing.DeepClone();
            }
            else if (!global.TryGetValue(descriptor.EffectiveId, out JToken? inherited) || !JToken.DeepEquals(value, inherited))
            {
                newOverrides[descriptor.EffectiveId] = value.DeepClone();
            }
        }

        JObject sparse = BuildSparseJson(newOverrides);
        sparse[SchemaVersionKey] = _runtime.Provider.SchemaVersion;
        _manager.Storage.SaveWorldOverride(WorldId, ModId, sparse);

        _worldOverrides.Clear(); CopyInto(_worldOverrides, newOverrides);
        draft.Inherited.Clear();
        RebuildEffectiveSingleplayer();
        NormalizeValues(_values, null);
        UpdateBaselineFromValues();
        CopyInto(draft.Values, _values);
        CopyInto(draft.Baseline, _values);

        var ctx = new SettingCommitContext { ModId = ModId, IsMultiplayer = false, IsServer = true, IsAdmin = IsAdmin, ChangedKey = changed.Count == 1 ? changed[0] : null };
        InvokeCommitted(draft.Values, SettingAuthority.Client, ctx);
        InvokeCommitted(draft.Values, SettingAuthority.Server, ctx);
        return new SettingCommitResult { Success = true, Version = 0, ChangedKeys = changed };
    }

    private SettingCommitResult SaveMultiplayerServer(SettingsDraft draft)
    {
        if (!IsAdmin) return new SettingCommitResult { Success = false, Error = "Privilege.controlserver required." };
        NormalizeValues(draft.Values, null);
        List<string> changed = ChangedIds(draft);

        var serverValues = new Dictionary<string, JToken>(StringComparer.OrdinalIgnoreCase);
        foreach (SettingDescriptor descriptor in _runtime.Registry.Descriptors.Where(d => d.Authority == SettingAuthority.Server))
        {
            if (draft.Values.TryGetValue(descriptor.EffectiveId, out JToken? token)) serverValues[descriptor.EffectiveId] = token.DeepClone();
        }
        _serverVersion++;
        JObject snapshot = BuildFullJson(SettingAuthority.Server, serverValues, _serverExtras, _serverVersion);
        _manager.Storage.SaveServerConfig(ModId, WorldId, snapshot);
        _manager.Storage.SaveServerVersion(ModId, WorldId, _serverVersion);

        _serverValues.Clear(); CopyInto(_serverValues, serverValues);
        _values.Clear(); CopyInto(_values, _defaults); ApplyLayer(_values, _serverValues);
        NormalizeValues(_values, null);
        UpdateBaselineFromValues();
        CopyInto(draft.Values, _values);
        CopyInto(draft.Baseline, _values);

        InvokeCommitted(_values, SettingAuthority.Server, new SettingCommitContext
        {
            ModId = ModId, IsMultiplayer = true, IsServer = true, IsAdmin = IsAdmin,
            ChangedKey = changed.Count == 1 ? changed[0] : null
        });
        return new SettingCommitResult { Success = true, Version = _serverVersion, ServerSnapshotJson = snapshot, ChangedKeys = changed };
    }

    private SettingCommitResult SaveMultiplayerClient(SettingsDraft draft)
    {
        NormalizeValues(draft.Values, null);
        List<string> changed = ChangedIds(draft);

        var clientValues = new Dictionary<string, JToken>(StringComparer.OrdinalIgnoreCase);
        foreach (SettingDescriptor descriptor in _runtime.Registry.Descriptors.Where(d => d.Authority == SettingAuthority.Client))
        {
            if (draft.Values.TryGetValue(descriptor.EffectiveId, out JToken? token)) clientValues[descriptor.EffectiveId] = token.DeepClone();
        }
        JObject isolated = BuildFullJson(SettingAuthority.Client, clientValues, _isolatedClientExtras);
        _manager.Storage.SaveIsolatedClient(ModId, WorldId, isolated);
        _isolatedClient.Clear(); CopyInto(_isolatedClient, clientValues);
        _values.Clear(); CopyInto(_values, _defaults);
        ApplyLayer(_values, _isolatedClient);
        ApplyLayer(_values, _serverValues);
        NormalizeValues(_values, null);

        bool serverChanged = changed.Any(id => _runtime.Descriptors.TryGetValue(id, out SettingDescriptor? d) && d.Authority == SettingAuthority.Server);
        if (IsAdmin && serverChanged)
        {
            JObject proposed = BuildProposedServerJson(draft.Values);
            // Only the isolated client file has been committed. Wait for the authoritative snapshot.
            UpdateBaselineFromValues();
            CopyInto(draft.Baseline, _baseline);
            InvokeCommitted(_values, SettingAuthority.Client, new SettingCommitContext
            {
                ModId = ModId, IsMultiplayer = true, IsServer = false, IsAdmin = IsAdmin,
                ChangedKey = changed.Count == 1 ? changed[0] : null
            });
            return new SettingCommitResult
            {
                Success = true,
                Version = _serverVersion,
                ServerNeedsCommit = true,
                ServerSnapshotJson = proposed,
                ChangedKeys = changed
            };
        }

        // Los settings de servidor no se persisten localmente. Se restauran desde el snapshot vigente.
        foreach (SettingDescriptor descriptor in _runtime.Registry.Descriptors.Where(d => d.Authority == SettingAuthority.Server))
        {
            if (draft.Values.TryGetValue(descriptor.EffectiveId, out JToken? current))
            {
                if (_values.TryGetValue(descriptor.EffectiveId, out JToken? serverEffective)) draft.Values[descriptor.EffectiveId] = serverEffective.DeepClone();
            }
        }
        UpdateBaselineFromValues();
        CopyInto(draft.Baseline, _baseline);
        InvokeCommitted(_values, SettingAuthority.Client, new SettingCommitContext
        {
            ModId = ModId, IsMultiplayer = true, IsServer = false, IsAdmin = IsAdmin,
            ChangedKey = changed.Count == 1 ? changed[0] : null
        });
        return new SettingCommitResult { Success = true, Version = _serverVersion, ChangedKeys = changed };
    }

    private JObject BuildProposedServerJson(Dictionary<string, JToken> values)
    {
        var serverValues = new Dictionary<string, JToken>(StringComparer.OrdinalIgnoreCase);
        foreach (SettingDescriptor descriptor in _runtime.Registry.Descriptors.Where(d => d.Authority == SettingAuthority.Server))
        {
            if (values.TryGetValue(descriptor.EffectiveId, out JToken? token)) serverValues[descriptor.EffectiveId] = token.DeepClone();
        }
        return BuildFullJson(SettingAuthority.Server, serverValues, _serverExtras, _serverVersion);
    }

    public SettingCommitResult CommitServerSettings(JObject proposedJson, bool isAdmin)
    {
        if (Environment == SettingsEnvironment.Singleplayer || Environment == SettingsEnvironment.MultiplayerClient)
        {
            return new SettingCommitResult { Success = false, Error = "Server commit is only valid on the server workspace." };
        }
        if (!isAdmin || !IsAdmin) return new SettingCommitResult { Success = false, Error = "Privilege.controlserver required." };

        var proposedValues = new Dictionary<string, JToken>(StringComparer.OrdinalIgnoreCase);
        foreach (SettingDescriptor descriptor in _runtime.Registry.Descriptors.Where(d => d.Authority == SettingAuthority.Server))
        {
            JProperty? prop = FindProperty(proposedJson, descriptor.JsonKey);
            if (prop == null) continue;
            if (!descriptor.TryNormalize(SettingRawValue.From(prop.Value), out SettingRawValue normalized) || normalized.Token == null)
            {
                return new SettingCommitResult { Success = false, Error = $"Invalid value for '{descriptor.JsonKey}'." };
            }
            proposedValues[descriptor.EffectiveId] = normalized.Token;
        }

        var full = new Dictionary<string, JToken>(StringComparer.OrdinalIgnoreCase);
        CopyInto(full, _defaults);
        ApplyLayer(full, _serverValues);
        ApplyLayer(full, proposedValues);
        NormalizeValues(full, null);

        var serverValues = new Dictionary<string, JToken>(StringComparer.OrdinalIgnoreCase);
        foreach (SettingDescriptor descriptor in _runtime.Registry.Descriptors.Where(d => d.Authority == SettingAuthority.Server))
        {
            if (full.TryGetValue(descriptor.EffectiveId, out JToken? token)) serverValues[descriptor.EffectiveId] = token.DeepClone();
        }
        _serverVersion++;
        JObject snapshot = BuildFullJson(SettingAuthority.Server, serverValues, _serverExtras, _serverVersion);
        _manager.Storage.SaveServerConfig(ModId, WorldId, snapshot);
        _manager.Storage.SaveServerVersion(ModId, WorldId, _serverVersion);
        _serverValues.Clear(); CopyInto(_serverValues, serverValues);
        _values.Clear(); CopyInto(_values, _defaults); ApplyLayer(_values, _serverValues);
        NormalizeValues(_values, null);
        UpdateBaselineFromValues();
        if (_activeDraft != null)
        {
            CopyInto(_activeDraft.Values, _values);
            CopyInto(_activeDraft.Baseline, _values);
        }
        InvokeCommitted(_values, SettingAuthority.Server, new SettingCommitContext
        {
            ModId = ModId, IsMultiplayer = true, IsServer = true, IsAdmin = true
        });
        return new SettingCommitResult { Success = true, Version = _serverVersion, ServerSnapshotJson = snapshot };
    }

    public bool ApplyServerSnapshot(JObject snapshot, long version, bool? isAdmin = null)
    {
        if (Environment != SettingsEnvironment.MultiplayerClient) return false;
        if (version < 0 || (_receivedSnapshot && version < _serverVersion)) return false;
        bool permissionsChanged = isAdmin.HasValue && IsAdmin != isAdmin.Value;
        if (isAdmin.HasValue) IsAdmin = isAdmin.Value;
        if (_receivedSnapshot && version == _serverVersion && !permissionsChanged) return false;
        _receivedSnapshot = true;

        bool snapshotChanged = false;
        LayerDocument doc = ParseLayer(snapshot, SettingAuthority.Server, ref snapshotChanged);
        var newServer = new Dictionary<string, JToken>(StringComparer.OrdinalIgnoreCase);
        foreach (SettingDescriptor descriptor in _runtime.Registry.Descriptors.Where(d => d.Authority == SettingAuthority.Server))
        {
            JProperty? prop = FindProperty(snapshot, descriptor.JsonKey);
            if (prop == null) continue;
            if (!descriptor.TryNormalize(SettingRawValue.From(prop.Value), out SettingRawValue normalized) || normalized.Token == null) continue;
            newServer[descriptor.EffectiveId] = normalized.Token;
        }
        _serverValues.Clear(); CopyInto(_serverValues, newServer);
        _serverExtras = doc.Extras;
        _serverVersion = version;
        _values.Clear(); CopyInto(_values, _defaults);
        ApplyLayer(_values, _isolatedClient);
        ApplyLayer(_values, _serverValues);
        NormalizeValues(_values, null);
        UpdateBaselineFromValues();
        if (_activeDraft != null)
        {
            foreach (SettingDescriptor descriptor in _runtime.Registry.Descriptors.Where(d => d.Authority == SettingAuthority.Server))
            {
                if (_values.TryGetValue(descriptor.EffectiveId, out JToken? token))
                {
                    if (!IsAdmin || !_activeDraft.IsPending(descriptor.EffectiveId))
                        _activeDraft.Values[descriptor.EffectiveId] = token.DeepClone();
                    _activeDraft.Baseline[descriptor.EffectiveId] = token.DeepClone();
                }
            }
        }
        InvokeCommitted(_values, SettingAuthority.Server, new SettingCommitContext
        {
            ModId = ModId, IsMultiplayer = true, IsServer = false, IsAdmin = IsAdmin
        });
        return true;
    }

    public bool PromoteToGlobal(SettingsDraft draft, string id)
    {
        if (Environment != SettingsEnvironment.Singleplayer) return false;
        if (!_runtime.Descriptors.TryGetValue(id, out SettingDescriptor? descriptor)) return false;
        if (!descriptor.IsVisible || IsSettingReadOnly(descriptor)) return false;
        if (!draft.Values.TryGetValue(id, out JToken? current)) return false;

        Dictionary<string, JToken> inheritedBefore = ResolveGlobalEffective();
        var candidate = new Dictionary<string, JToken>(StringComparer.OrdinalIgnoreCase);
        CopyInto(candidate, inheritedBefore);
        candidate[id] = current.DeepClone();
        NormalizeAuthorityValues(candidate, descriptor.Authority, descriptor.JsonKey, always: true);

        var newGlobalLayer = new Dictionary<string, JToken>(StringComparer.OrdinalIgnoreCase);
        foreach (SettingDescriptor authDescriptor in _runtime.Registry.Descriptors.Where(d => d.Authority == descriptor.Authority))
        {
            if (candidate.TryGetValue(authDescriptor.EffectiveId, out JToken? token)) newGlobalLayer[authDescriptor.EffectiveId] = token.DeepClone();
        }
        bool client = descriptor.Authority == SettingAuthority.Client;
        var layer = client ? _globalClient : _globalServer;
        var extras = client ? _globalClientExtras : _globalServerExtras;
        var remaining = new Dictionary<string, JToken>(_worldOverrides, StringComparer.OrdinalIgnoreCase);
        var changedIds = new List<string>();
        foreach (SettingDescriptor authDescriptor in _runtime.Registry.Descriptors.Where(d => d.Authority == descriptor.Authority))
        {
            if (!candidate.TryGetValue(authDescriptor.EffectiveId, out JToken? newValue)) continue;
            bool differedFromBefore = !inheritedBefore.TryGetValue(authDescriptor.EffectiveId, out JToken? oldValue) || !JToken.DeepEquals(oldValue, newValue);
            if (!differedFromBefore && !string.Equals(authDescriptor.EffectiveId, id, StringComparison.OrdinalIgnoreCase)) continue;
            remaining.Remove(authDescriptor.EffectiveId);
            changedIds.Add(authDescriptor.EffectiveId);
        }

        JObject sparse = BuildSparseJson(remaining);
        sparse[SchemaVersionKey] = _runtime.Provider.SchemaVersion;
        SaveGlobalFile(descriptor.Authority, new LayerDocument { Values = newGlobalLayer, Extras = extras });
        try
        {
            _manager.Storage.SaveWorldOverride(WorldId, ModId, sparse);
        }
        catch
        {
            SaveGlobalFile(descriptor.Authority, new LayerDocument { Values = layer, Extras = extras });
            throw;
        }
        layer.Clear(); CopyInto(layer, newGlobalLayer);
        _worldOverrides.Clear(); CopyInto(_worldOverrides, remaining);
        _effectiveGlobal = null;

        // Recalcular estado efectivo preservando overrides no relacionados.
        Dictionary<string, JToken> inheritedAfter = ResolveGlobalEffective();
        _values.Clear(); CopyInto(_values, inheritedAfter);
        foreach (KeyValuePair<string, JToken> pair in _worldOverrides)
        {
            if (_runtime.Descriptors.TryGetValue(pair.Key, out SettingDescriptor? d) && d.SupportsWorldOverride)
            {
                _values[pair.Key] = pair.Value.DeepClone();
            }
        }
        NormalizeValues(_values, null);
        UpdateBaselineFromValues();
        foreach (string changedId in changedIds)
        {
            if (_values.TryGetValue(changedId, out JToken? saved))
            {
                if (!draft.IsPending(changedId) || string.Equals(changedId, id, StringComparison.OrdinalIgnoreCase))
                {
                    draft.Values[changedId] = saved.DeepClone();
                    draft.Inherited.Remove(changedId);
                }
                draft.Baseline[changedId] = saved.DeepClone();
            }
        }

        InvokeCommitted(_values, descriptor.Authority, new SettingCommitContext
        {
            ModId = ModId, IsMultiplayer = false, IsServer = true, IsAdmin = IsAdmin,
            IsGlobalPromotion = true, ChangedKey = descriptor.JsonKey
        });
        return true;
    }

    public bool ResetWorldOverridesForMod()
    {
        if (Environment != SettingsEnvironment.Singleplayer) return false;
        _worldOverrides.Clear();
        var sparse = new JObject { [SchemaVersionKey] = _runtime.Provider.SchemaVersion };
        _manager.Storage.SaveWorldOverride(WorldId, ModId, sparse);
        RebuildEffectiveSingleplayer();
        NormalizeValues(_values, null);
        UpdateBaselineFromValues();
        return true;
    }

    private void InvokeCommitted(Dictionary<string, JToken> values, SettingAuthority authority, SettingCommitContext context)
    {
        var tree = new JObject();
        foreach (SettingDescriptor descriptor in _runtime.Registry.Descriptors.Where(d => d.Authority == authority))
        {
            if (values.TryGetValue(descriptor.EffectiveId, out JToken? token)) tree[descriptor.JsonKey] = token.DeepClone();
        }
        foreach (ISettingHook hook in _runtime.Registry.Hooks)
        {
            hook.OnCommitted((JObject)tree.DeepClone(), authority, context);
        }
        SettingsEvents.Raise(new SettingCommittedEventArgs
        {
            ModId = ModId,
            Authority = authority,
            Context = context,
            EffectiveJson = ExportEffectiveJson()
        });
    }
}

public enum SettingOrigin { Default, Global, World, Local, Server }

public sealed record SettingState(SettingOrigin Origin, bool Pending, bool SavedNonDefault, bool ReadOnly,
    SettingRawValue Global, SettingRawValue World);

public sealed record GlobalActionPreview(SettingDescriptor Descriptor, SettingRawValue Global, SettingRawValue Value);

public sealed class SettingsDraft
{
    internal Dictionary<string, JToken> Values { get; } = new(StringComparer.OrdinalIgnoreCase);
    internal Dictionary<string, JToken> Baseline { get; } = new(StringComparer.OrdinalIgnoreCase);
    private readonly SettingsWorkspace _workspace;

    internal SettingsDraft(SettingsWorkspace workspace)
    {
        _workspace = workspace;
    }

    public SettingsWorkspace Workspace => _workspace;

    public SettingRawValue GetValue(string id)
    {
        return Values.TryGetValue(id, out JToken? token) ? new SettingRawValue(token.DeepClone()) : SettingRawValue.Null;
    }

    internal HashSet<string> Inherited { get; } = new(StringComparer.OrdinalIgnoreCase);

    public SettingState GetState(string id) => _workspace.Describe(this, id);

    internal bool IsPending(string id) => Inherited.Contains(id) || !JToken.DeepEquals(Values[id], Baseline[id]);

    public int PendingCount(string? tab = null, string? subTab = null, string? section = null) =>
        _workspace.AllDescriptors.Count(d => d.IsVisible
            && (tab == null || string.Equals(tab, d.TabId, StringComparison.OrdinalIgnoreCase))
            && (subTab == null || string.Equals(subTab, d.SubTabId, StringComparison.OrdinalIgnoreCase))
            && (section == null || string.Equals(section, d.SectionId, StringComparison.OrdinalIgnoreCase))
            && IsPending(d.EffectiveId));

    public bool IsDirty => Values.Keys.Any(IsPending);

    public IReadOnlyList<string> DirtyKeys => Values.Keys
        .Where(IsPending)
        .OrderBy(k => k, StringComparer.OrdinalIgnoreCase)
        .ToList();

    public bool IsReadOnly(string id)
    {
        SettingDescriptor? descriptor = _workspace.AllDescriptors.FirstOrDefault(d => d.EffectiveId == id);
        return descriptor == null || _workspace.IsSettingReadOnly(descriptor);
    }

    public bool SetValue(string id, SettingRawValue raw)
    {
        SettingDescriptor? descriptor = _workspace.AllDescriptors.FirstOrDefault(d => string.Equals(d.EffectiveId, id, StringComparison.OrdinalIgnoreCase));
        if (descriptor == null || _workspace.IsSettingReadOnly(descriptor)) return false;
        return ApplyDraftValue(descriptor, raw);
    }

    /// <summary>Allows mod-owned internal/legacy settings (hidden fields, migration flags) to be persisted.</summary>
    internal bool SetValueInternal(string id, SettingRawValue raw)
    {
        SettingDescriptor? descriptor = _workspace.AllDescriptors.FirstOrDefault(d => string.Equals(d.EffectiveId, id, StringComparison.OrdinalIgnoreCase));
        if (descriptor == null) return false;
        if (descriptor.Authority == SettingAuthority.Server && _workspace.Environment != SettingsEnvironment.Singleplayer && !_workspace.IsAdmin) return false;
        return ApplyDraftValue(descriptor, raw);
    }

    private bool ApplyDraftValue(SettingDescriptor descriptor, SettingRawValue raw)
    {
        if (!_workspace.TryNormalizeForDescriptor(descriptor.EffectiveId, raw, out SettingRawValue normalized) || normalized.Token == null) return false;
        Values[descriptor.EffectiveId] = normalized.Token;
        Inherited.Remove(descriptor.EffectiveId);
        _workspace.NormalizeDraft(this, descriptor.JsonKey);
        return true;
    }

    public GlobalActionPreview? PrepareGlobalAction(string id)
    {
        if (_workspace.IsMultiplayer) return null;
        var descriptor = _workspace.VisibleDescriptors.FirstOrDefault(d => d.EffectiveId == id);
        if (descriptor == null || _workspace.IsSettingReadOnly(descriptor)) return null;
        return new GlobalActionPreview(descriptor, GetState(id).Global, GetValue(id));
    }

    public bool InheritGlobal(string id)
    {
        if (_workspace.IsMultiplayer || IsReadOnly(id)) return false;
        var state = GetState(id);
        var candidate = new SettingsDraft(_workspace);
        foreach (var pair in Values) candidate.Values[pair.Key] = pair.Value.DeepClone();
        if (!candidate.SetValue(id, state.Global) || !JToken.DeepEquals(candidate.Values[id], state.Global.Token)) return false;
        foreach (var pair in candidate.Values) Values[pair.Key] = pair.Value;
        if (state.Origin == SettingOrigin.World) Inherited.Add(id);
        return true;
    }

    public bool InheritGlobalGroup(IReadOnlyList<string> ids)
    {
        if (_workspace.IsMultiplayer || ids.Count == 0 || ids.Any(IsReadOnly)) return false;
        var candidate = new SettingsDraft(_workspace);
        foreach (var pair in Values) candidate.Values[pair.Key] = pair.Value.DeepClone();
        var states = ids.Select(id => (Id: id, State: GetState(id))).ToArray();
        foreach (var (id, state) in states)
            candidate.Values[id] = state.Global.Token!.DeepClone();

        // Normalize once so dependent settings see the whole group together.
        _workspace.NormalizeDraft(candidate, null);
        if (states.Any(s => !JToken.DeepEquals(candidate.Values[s.Id], s.State.Global.Token))) return false;
        foreach (var pair in candidate.Values) Values[pair.Key] = pair.Value;
        foreach (var (id, state) in states)
            if (state.Origin == SettingOrigin.World) Inherited.Add(id);
        return true;
    }

    public bool ResetToDefault(string id) => SetValue(id, _workspace.GetDefaultValue(id));

    public bool ResetAll()
    {
        Inherited.Clear();
        foreach (SettingDescriptor descriptor in _workspace.VisibleDescriptors)
        {
            if (_workspace.IsSettingReadOnly(descriptor)) continue;
            if (_workspace.TryNormalizeForDescriptor(descriptor.EffectiveId, descriptor.DefaultRaw, out SettingRawValue normalized) && normalized.Token != null)
            {
                Values[descriptor.EffectiveId] = normalized.Token;
            }
        }
        _workspace.NormalizeDraft(this, null);
        return true;
    }

    public bool IsResetActive(string id) => Values.TryGetValue(id, out var value)
        && !JToken.DeepEquals(value, _workspace.GetDefaultValue(id).Token);

    public bool IsGlobeActive(string id) => !_workspace.IsMultiplayer && Values.TryGetValue(id, out var value)
        && JToken.DeepEquals(value, GetState(id).Global.Token);

    public bool PromoteToGlobal(string id) => _workspace.PromoteToGlobal(this, id);

    public SettingCommitResult Save() => _workspace.SaveDraft(this);
}

