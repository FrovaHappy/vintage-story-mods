using Newtonsoft.Json.Linq;

namespace Modules.Setting;

public sealed partial class SettingsWorkspace
{
    internal bool Replica { get; set; }
    internal bool RefreshPending { get; private set; }
    internal SettingApplication[] ConfirmedActions { get; private set; } = [];
    private readonly Dictionary<string, JToken> _deferredValues = new(StringComparer.OrdinalIgnoreCase);
    internal SettingRawValue Effective(string id) => SettingRawValue.From(_deferredValues.GetValueOrDefault(id) ?? _values[id]);

    private void Confirm(IEnumerable<string> ids)
    {
        ConfirmedActions = ids.Select(id => Field(id)?.Applies).OfType<SettingApplication>()
            .Where(mode => mode != SettingApplication.Save).Distinct().ToArray();
    }
    internal bool Ready => ClientOnly || _receivedSnapshot;
    internal bool Blocked { get; private set; }
    internal int SchemaVersion => _runtime.Provider.SchemaVersion;
    internal Func<SettingsDraft, string, bool>? PromoteRequest { get; set; }
    internal Func<JObject, long, SettingsApplication>? Prepare { get; set; }
    internal JObject? Sent { get; set; }
    internal bool Tracks(SettingsDraft draft) => ReferenceEquals(_activeDraft, draft);
    private bool _saving;

    internal SettingCommitResult Proposal(SettingsDraft draft, string? promote = null)
    {
        var patch = new JObject();
        foreach (string key in promote == null ? draft.DirtyKeys : new[] { promote })
        {
            var d = _runtime.Descriptors[key];
            if (IsMultiplayer && d.Authority == SettingAuthority.Client) continue;
            if (draft.Conflicts.Contains(key)) return new() { Error = "conflict" };
            patch[d.JsonKey] = promote == null && draft.Inherited.Contains(key)
                ? JValue.CreateNull() : draft.Values[key].DeepClone();
        }
        return new() { Success = true, ServerNeedsCommit = patch.Count > 0, ServerSnapshotJson = patch,
            Version = draft.BaseRevision, ChangedKeys = draft.DirtyKeys };
    }

    private void Rebase(SettingsDraft draft)
    {
        draft.ClearHistory();
        foreach (var d in AllDescriptors)
        {
            if (IsMultiplayer && d.Authority == SettingAuthority.Client) continue;
            string id = d.EffectiveId;
            var current = _values[id];
            var sent = Sent?[d.JsonKey];
            bool acknowledged = sent != null && (sent.Type == JTokenType.Null
                ? draft.Inherited.Contains(id) : JToken.DeepEquals(sent, draft.Values[id]));
            if (sent == null && !draft.IsPending(id) || acknowledged || JToken.DeepEquals(current, draft.Values[id]))
            {
                draft.Values[id] = current.DeepClone();
                draft.Inherited.Remove(id);
                draft.Conflicts.Remove(id);
            }
            else if (sent == null && !JToken.DeepEquals(current, draft.Baseline[id]))
                draft.Conflicts.Add(id);
            else if (sent != null) draft.Conflicts.Remove(id);
            draft.Baseline[id] = current.DeepClone();
        }
        draft.BaseRevision = _serverVersion;
    }

    private JObject? ReadWorld() => ClientOnly
        ? _manager.Storage.LoadIsolatedClient(ModId, "sp:" + WorldId)
        : _manager.Storage.LoadWorldOverride(WorldId, ModId);

    private void WriteWorld(JObject data)
    {
        if (ClientOnly) _manager.Storage.SaveIsolatedClient(ModId, "sp:" + WorldId, data);
        else _manager.Storage.SaveWorldOverride(WorldId, ModId, data);
    }

    private JObject? Recover(JObject? previous)
    {
        if (previous?["__intent"] == null) return previous;
        var store = _manager.Storage;
        try
        {
            if (!IsMultiplayer && previous["__rollbackGlobal"] is JObject backup
                && previous["__proposedGlobal"] is JObject proposed
                && Enum.TryParse<SettingAuthority>(previous.Value<string>("__rollbackSide"), out var side)
                && (!ClientOnly || side == SettingAuthority.Client))
            {
                var current = store.LoadGlobal(ModId, side) ?? new JObject();
                if (JToken.DeepEquals(current, proposed)) WriteGlobal(side, backup);
                else if (!JToken.DeepEquals(current, backup)) throw new IOException("Global file changed during recovery");
            }
            foreach (var name in new[] { "__intent", "__rollbackGlobal", "__rollbackSide", "__proposedGlobal" })
                previous.Remove(name);
            if (IsMultiplayer) store.SaveServerConfig(ModId, WorldId, previous);
            else WriteWorld(previous);
        }
        catch (Exception ex)
        {
            Blocked = true;
            SettingLog.Write("Settings", $"Recovery blocked for {ModId}: {ex.GetType().Name}");
        }
        return previous;
    }

    private void WriteGlobal(SettingAuthority side, JObject data)
    {
        _manager.Storage.SaveGlobal(ModId, side, data);
        if (!JToken.DeepEquals(_manager.Storage.LoadGlobal(ModId, side), data))
            throw new IOException("Global settings verification failed.");
    }

    // The last committed document remains readable until a single final StoreData replaces it.
    private void Persist(SettingsDraft draft, JObject document, bool policy,
        SettingAuthority? promotion = null, JObject? global = null)
    {
        if (_saving || Blocked) throw new IOException("Settings unavailable.");
        long revision = checked(_serverVersion + (policy ? 1 : 0));
        document["__revision"] = revision;
        document.Remove("__intent");
        var store = _manager.Storage;
        JObject? Read() => IsMultiplayer ? store.LoadServerConfig(ModId, WorldId) : ReadWorld();
        void Write(JObject data)
        {
            if (IsMultiplayer) store.SaveServerConfig(ModId, WorldId, data);
            else WriteWorld(data);
        }
        var previous = Read() ?? new JObject();
        previous.Remove("__intent");
        if ((previous.Value<long?>("__revision") ?? _serverVersion) != _serverVersion)
            throw new IOException("conflict");
        var app = policy ? Prepare?.Invoke(BuildFullJson(SettingAuthority.Server, draft.Values, new()), revision) : null;
        var intent = (JObject)previous.DeepClone();
        intent["__intent"] = Guid.NewGuid().ToString("N");
        if (promotion is { } side)
        {
            intent["__rollbackSide"] = side.ToString();
            intent["__rollbackGlobal"] = store.LoadGlobal(ModId, side) ?? new JObject();
            intent["__proposedGlobal"] = global;
        }
        bool applied = false;
        bool promoted = false;
        _saving = true;
        try
        {
            Write(intent);
            if (!JToken.DeepEquals(Read(), intent)) throw new IOException("Intent verification failed.");
            if (promotion.HasValue)
            {
                promoted = true;
                WriteGlobal(promotion.Value, global!);
            }
            applied = true;
            app?.Apply();
            Write(document);
            if (!JToken.DeepEquals(Read(), document)) throw new IOException("Settings verification failed.");
            draft.BaseRevision = _serverVersion = revision;
        }
        catch
        {
            try { if (applied) app?.Restore(); }
            catch { Blocked = true; }
            try
            {
                if (promoted) WriteGlobal(promotion!.Value, (JObject)intent["__rollbackGlobal"]!);
                if (!JToken.DeepEquals(Read() ?? new JObject(), previous)) Write(previous);
                if (!JToken.DeepEquals(Read() ?? new JObject(), previous)) Blocked = true;
            }
            catch { Blocked = true; }
            throw;
        }
        finally { _saving = false; }
    }
}

public sealed record SettingsApplication(Action Apply, Action Restore)
{
    // Only bounded localization keys may leave the server. Never relay exception details.
    internal static string PublicError(string? key) =>
        key is { Length: > 15 and <= 80 } && key.StartsWith("settings-error-", StringComparison.Ordinal)
        && key.All(c => c is >= 'a' and <= 'z' or >= '0' and <= '9' or '-') ? key : "failed";

    public static SettingsApplication Combine(params SettingsApplication[] steps)
    {
        int started = 0;
        void ApplyAll()
        {
            // Include a step that throws after partially modifying its own state.
            while (started < steps.Length) steps[started++].Apply();
        }
        void RestoreAll()
        {
            List<Exception>? errors = null;
            while (started > 0)
            {
                try { steps[--started].Restore(); }
                catch (Exception ex) { (errors ??= []).Add(ex); }
            }
            if (errors != null) throw new AggregateException(errors);
        }
        return new(ApplyAll, RestoreAll);
    }
}
