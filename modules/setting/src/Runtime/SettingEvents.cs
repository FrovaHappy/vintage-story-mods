using Newtonsoft.Json.Linq;

namespace Modules.Setting;

public sealed class SettingCommittedEventArgs : EventArgs
{
    public required string ModId { get; init; }
    public required SettingAuthority Authority { get; init; }
    public required SettingCommitContext Context { get; init; }
    public required JObject EffectiveJson { get; init; }
}

public static class SettingsEvents
{
    public static event Action<SettingCommittedEventArgs>? Committed;

    internal static bool Raise(SettingCommittedEventArgs args)
    {
        if (Committed is not { } handlers) return true;
        bool refreshed = true;
        foreach (Action<SettingCommittedEventArgs> handler in handlers.GetInvocationList())
        {
            try
            {
                handler(new() { ModId = args.ModId, Context = args.Context, Authority = args.Authority,
                    EffectiveJson = (JObject)args.EffectiveJson.DeepClone() });
            }
            catch (Exception ex)
            {
                refreshed = false;
                SettingLog.Write("Settings", $"Notification failed: {ex.GetType().Name}");
            }
        }
        return refreshed;
    }
}

public static class SettingConfigMapper
{
    public static TConfig Parse<TConfig>(
        JObject json,
        SettingRegistry schema,
        Func<TConfig> factory,
        SettingAuthority? authority = null) where TConfig : class
    {
        TConfig config = factory();
        Apply(json, schema, config, authority);
        return config;
    }

    public static void Apply<TConfig>(JObject json, SettingRegistry schema, TConfig config, SettingAuthority? authority = null) where TConfig : class
    {
        foreach (SettingDescriptor descriptor in schema.Descriptors)
        {
            if (descriptor.ConfigType != typeof(TConfig)) continue;
            if (authority.HasValue && descriptor.Authority != authority.Value) continue;
            if (json.TryGetValue(descriptor.JsonKey, StringComparison.OrdinalIgnoreCase, out JToken? token))
            {
                descriptor.ApplyToConfig(config, SettingRawValue.From(token));
            }
        }
    }

    public static JObject Write<TConfig>(JObject json, SettingRegistry schema, TConfig config, SettingAuthority? authority = null) where TConfig : class
    {
        foreach (SettingDescriptor descriptor in schema.Descriptors)
        {
            if (descriptor.ConfigType != typeof(TConfig)) continue;
            if (authority.HasValue && descriptor.Authority != authority.Value) continue;
            JToken? token = descriptor.ExtractFromConfig(config).Token;
            if (token != null) json[descriptor.JsonKey] = token;
        }
        return json;
    }
}

