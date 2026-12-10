using System.Reflection;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using SeraphQoL.Policy;

namespace SeraphQoL.Config;

/// <summary>
/// One-way bridge between ConfigLib events and the canonical settings owner.
/// </summary>
public static class ConfigLibAdapter
{
    public static bool TryReadSetting(IAttribute? data, out string? key, out IAttribute? value)
    {
        if (data is ITreeAttribute tree)
        {
            key = tree.GetString("setting");
            value = tree["value"];
            return !string.IsNullOrWhiteSpace(key) && value != null;
        }

        key = null;
        value = null;
        return false;
    }

    public static bool IsPresetKey(string? key) =>
        key is nameof(SeraphQoLServerConfig.FaunaPreset)
            or nameof(SeraphQoLServerConfig.StackSizePreset)
            or nameof(SeraphQoLServerConfig.BackpackPreset);

    public static string SerializeServerConfig(SeraphQoLServerConfig config) =>
        JsonConvert.SerializeObject(config);

    public static SeraphQoLServerConfig? DeserializeServerConfig(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            SeraphQoLServerConfig? config = JsonConvert.DeserializeObject<SeraphQoLServerConfig>(json);
            config?.Normalize();
            return config;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public static bool ApplyServerPreview(ICoreAPI api, string? json)
    {
        SeraphQoLServerConfig? config = DeserializeServerConfig(json);
        return config != null && SeedServerSettings(api, config, writeToFile: false);
    }

    /// <summary>
    /// Seeds ConfigLib's server-side values from the canonical config once, before clients connect.
    /// Without this, ConfigLib's client sync sees defaults and echoes them back as user changes.
    /// </summary>
    public static bool SeedServerSettings(ICoreAPI api, SeraphQoLServerConfig config, bool writeToFile = true)
    {
        ModSystem? configLib = api.ModLoader.GetModSystem("ConfigLib.ConfigLibModSystem");
        if (configLib == null) return false;

        MethodInfo? getConfig = configLib.GetType().GetMethod("GetConfig", [typeof(string)]);
        object? modConfig = getConfig?.Invoke(configLib, [SeraphQoLLang.Domain]);
        if (modConfig == null) return false;

        MethodInfo? getSetting = modConfig.GetType().GetMethod("GetSetting", [typeof(string)]);
        if (getSetting == null) return false;

        foreach (PropertyInfo property in typeof(SeraphQoLServerConfig).GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (!property.CanWrite) continue;

            object? setting = getSetting.Invoke(modConfig, [property.Name]);
            PropertyInfo? valueProperty = setting?.GetType().GetProperty("Value");
            if (valueProperty is not { CanWrite: true }) continue;

            object? value = property.GetValue(config);
            object configLibValue = value is Enum ? value.ToString()! : value ?? string.Empty;
            valueProperty.SetValue(setting, new JsonObject(JToken.FromObject(configLibValue)));
        }

        if (writeToFile)
        {
            modConfig.GetType().GetMethod("WriteToFile")?.Invoke(modConfig, null);
        }
        return true;
    }

    public static SeraphQoLClientConfig? LoadClientConfig(ICoreClientAPI api, string fileName)
    {
        SeraphQoLClientConfig? loaded = api.LoadModConfig<SeraphQoLClientConfig>(fileName);
        loaded?.Normalize();
        return loaded;
    }
}
