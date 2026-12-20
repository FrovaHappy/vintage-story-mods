using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Server;

namespace Modules.Setting;

public interface ISettingsStorage
{
    JObject? LoadGlobal(string modId, SettingAuthority authority);
    void SaveGlobal(string modId, SettingAuthority authority, JObject data);
    JObject? LoadWorldOverride(string worldId, string modId);
    void SaveWorldOverride(string worldId, string modId, JObject data);
    JObject? LoadServerConfig(string modId, string worldId);
    void SaveServerConfig(string modId, string worldId, JObject data);
    long LoadServerVersion(string modId, string worldId);
    void SaveServerVersion(string modId, string worldId, long version);
    JObject? LoadIsolatedClient(string modId, string worldId);
    void SaveIsolatedClient(string modId, string worldId, JObject data);
}

public class InMemorySettingsStorage : ISettingsStorage
{
    private readonly Dictionary<string, JObject> _data = new(StringComparer.OrdinalIgnoreCase);

    private static string Key(string kind, string modId, string scope) => $"{kind}|{modId}|{scope}";

    public JObject? LoadGlobal(string modId, SettingAuthority authority) =>
        Get(Key("global", modId, authority.ToString()));

    public void SaveGlobal(string modId, SettingAuthority authority, JObject data) =>
        Set(Key("global", modId, authority.ToString()), data);

    public JObject? LoadWorldOverride(string worldId, string modId) =>
        Get(Key("world-override", modId, worldId));

    public virtual void SaveWorldOverride(string worldId, string modId, JObject data) =>
        Set(Key("world-override", modId, worldId), data);

    public JObject? LoadServerConfig(string modId, string worldId) =>
        Get(Key("server-config", modId, worldId));

    public void SaveServerConfig(string modId, string worldId, JObject data) =>
        Set(Key("server-config", modId, worldId), data);

    public long LoadServerVersion(string modId, string worldId) =>
        LoadServerConfig(modId, worldId)?.Value<long?>("__revision") ??
        (long.TryParse(GetRaw(Key("server-version", modId, worldId)) ?? "0", out long v) ? v : 0);

    public void SaveServerVersion(string modId, string worldId, long version) =>
        SetRaw(Key("server-version", modId, worldId), version.ToString());

    public JObject? LoadIsolatedClient(string modId, string worldId) =>
        Get(Key("isolated-client", modId, worldId));

    public void SaveIsolatedClient(string modId, string worldId, JObject data) =>
        Set(Key("isolated-client", modId, worldId), data);

    private readonly Dictionary<string, string> _raw = new(StringComparer.OrdinalIgnoreCase);

    private JObject? Get(string key) => _data.TryGetValue(key, out JObject? value) ? (JObject)value.DeepClone() : null;
    private void Set(string key, JObject value) => _data[key] = (JObject)value.DeepClone();
    private string? GetRaw(string key) => _raw.TryGetValue(key, out string? value) ? value : null;
    private void SetRaw(string key, string value) => _raw[key] = value;
}

/// <summary>
/// Vintage Story adapter. All JSON is persisted through ModConfig or SaveGame.StoreData.
/// </summary>
public sealed class VsSettingsStorage : ISettingsStorage
{
    private IWorldManagerAPI? WorldManager => (_api as ICoreServerAPI)?.WorldManager;
    private const string StorePrefix = "seraphsettinglib";
    private readonly ICoreAPI _api;

    public VsSettingsStorage(ICoreAPI api)
    {
        _api = api;
    }

    public static string GlobalFileName(string modId, SettingAuthority authority) =>
        authority == SettingAuthority.Server
            ? $"{modId}-server.json"
            : $"{modId}.json";

    public JObject? LoadGlobal(string modId, SettingAuthority authority) =>
        ReadModConfig(GlobalFileName(modId, authority));

    public void SaveGlobal(string modId, SettingAuthority authority, JObject data) =>
        _api.StoreModConfig(data, GlobalFileName(modId, authority));

    public JObject? LoadWorldOverride(string worldId, string modId) =>
        ReadStoreData($"{StorePrefix}:{modId}:world");

    public void SaveWorldOverride(string worldId, string modId, JObject data) =>
        WriteStoreData($"{StorePrefix}:{modId}:world", data);

    public JObject? LoadServerConfig(string modId, string worldId) =>
        ReadStoreData($"{StorePrefix}:{modId}:server");

    public void SaveServerConfig(string modId, string worldId, JObject data) =>
        WriteStoreData($"{StorePrefix}:{modId}:server", data);

    public long LoadServerVersion(string modId, string worldId) =>
        LoadServerConfig(modId, worldId)?.Value<long?>("__revision") ??
        ReadStoreData($"{StorePrefix}:{modId}:server-version")?.Value<long>("version") ?? 0;

    public void SaveServerVersion(string modId, string worldId, long version) =>
        WriteStoreData($"{StorePrefix}:{modId}:server-version", new JObject { ["version"] = version });

    public JObject? LoadIsolatedClient(string modId, string worldId)
    {
        JObject root = ReadModConfig("seraphsettinglib-client.json") ?? new JObject();
        return root[$"{modId}:{worldId}"] as JObject;
    }

    public void SaveIsolatedClient(string modId, string worldId, JObject data)
    {
        const string fileName = "seraphsettinglib-client.json";
        JObject root = ReadModConfig(fileName) ?? new JObject();
        root[$"{modId}:{worldId}"] = data.DeepClone();
        _api.StoreModConfig(root, fileName);
    }

    private JObject? ReadModConfig(string fileName)
    {
        try
        {
            string path = Path.Combine(GamePaths.ModConfig, fileName);
            if (!File.Exists(path)) return null;
            return JObject.Parse(File.ReadAllText(path));
        }
        catch (Exception ex)
        {
            SettingLog.Write("Settings", $"No se pudo leer {fileName}: {ex.Message}. Se usaran valores por defecto.");
            return null;
        }
    }

    private JObject? ReadStoreData(string key)
    {
        try
        {
            byte[]? raw = WorldManager?.SaveGame?.GetData(key);
            if (raw == null || raw.Length == 0) return null;
            return JObject.Parse(System.Text.Encoding.UTF8.GetString(raw));
        }
        catch (Exception ex)
        {
            SettingLog.Write("Settings", $"No se pudo leer StoreData {key}: {ex.Message}. Se usaran valores por defecto.");
            return null;
        }
    }

    private void WriteStoreData(string key, JObject data)
    {
        var save = WorldManager?.SaveGame ?? throw new IOException("World storage is unavailable.");
        save.StoreData(key, System.Text.Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(data, Formatting.None)));
    }
}

