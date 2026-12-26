using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Modules.Setting;

/// <summary>
/// Serializes a provider's schema and hooks to a JSON protocol usable by another assembly copy
/// of the shared settings module. The provider's typed config classes stay in its owning mod.
/// </summary>
public sealed class SettingProviderBridge
{
    private readonly ISettingsProvider _provider;
    private readonly SettingRegistry _registry = new();

    public SettingProviderBridge(ISettingsProvider provider)
    {
        _provider = provider;
        provider.Register(_registry);
    }

    public string GetMetadataJson()
    {
        return JsonConvert.SerializeObject(new JObject
        {
            ["modId"] = _provider.ModId,
            ["displayName"] = _provider.DisplayName,
            ["logoAsset"] = _provider.LogoAsset,
            ["requiredApiRange"] = _provider.RequiredApiRange,
            ["schemaVersion"] = _provider.SchemaVersion,
            ["clientOnly"] = _provider.ClientOnly,
            ["localWorldOverrides"] = _provider.LocalWorldOverrides,
            ["implementationVersion"] = SettingsVersion.ImplementationVersionString
        }, Formatting.None);
    }

    public string GetSchemaJson()
    {
        var tabs = new JArray();
        foreach (SettingTab tab in _registry.Tabs)
        {
            tabs.Add(new JObject { ["id"] = tab.Id, ["labelKey"] = tab.LabelKey, ["order"] = tab.Order });
        }
        var subTabs = new JArray();
        foreach (SettingSubTab subTab in _registry.SubTabs)
        {
            subTabs.Add(new JObject
            {
                ["tabId"] = subTab.TabId,
                ["id"] = subTab.Id,
                ["labelKey"] = subTab.LabelKey,
                ["order"] = subTab.Order
            });
        }
        var sections = new JArray();
        foreach (SettingSection section in _registry.Sections)
        {
            sections.Add(new JObject
            {
                ["tabId"] = section.TabId,
                ["subTabId"] = section.SubTabId,
                ["id"] = section.Id,
                ["labelKey"] = section.LabelKey,
                ["order"] = section.Order
            });
        }
        var descriptors = new JArray();
        foreach (SettingDescriptor descriptor in _registry.Descriptors)
        {
            SettingConstraints constraints = descriptor.PrimitiveConstraints;
            var constraintsJson = new JObject
            {
                ["min"] = constraints.Min,
                ["max"] = constraints.Max,
                ["step"] = constraints.Step
            };
            if (constraints.Choices != null)
            {
                constraintsJson["choices"] = new JArray(constraints.Choices);
            }
            descriptors.Add(new JObject
            {
                ["id"] = descriptor.EffectiveId,
                ["jsonKey"] = descriptor.JsonKey,
                ["tabId"] = descriptor.TabId,
                ["subTabId"] = descriptor.SubTabId,
                ["sectionId"] = descriptor.SectionId,
                ["authority"] = descriptor.Authority.ToString(),
                ["supportsWorldOverride"] = descriptor.SupportsWorldOverride,
                ["order"] = descriptor.Order,
                ["labelKey"] = descriptor.LabelKey,
                ["helpKey"] = descriptor.HelpKey,
                ["sectionActivator"] = descriptor.SectionActivator,
                ["requires"] = descriptor.Requires,
                ["advanced"] = descriptor.Advanced,
                ["applies"] = descriptor.Applies?.ToString(),
                ["unit"] = descriptor.Unit,
                ["example"] = descriptor.Example != null,
                ["cardRow"] = descriptor.CardRow,
                ["gridKey"] = descriptor.Grid == null ? null : descriptor.GridKey,
                ["automaticText"] = descriptor.AutomaticText,
                ["editor"] = descriptor.Editor == null ? null : JToken.FromObject(descriptor.Editor),
                ["overrideId"] = descriptor.OverrideId,
                ["isVisible"] = descriptor.IsVisible,
                ["primitiveKind"] = descriptor.PrimitiveKind.ToString(),
                ["constraints"] = constraintsJson,
                ["defaultToken"] = descriptor.SerializeDefaultToken()
            });
        }
        return JsonConvert.SerializeObject(new JObject
        {
            ["tabs"] = tabs,
            ["subTabs"] = subTabs,
            ["sections"] = sections,
            ["descriptors"] = descriptors
        }, Formatting.None);
    }

    public string GetSettingExample(string id, double value) =>
        _registry.Descriptors.FirstOrDefault(d => d.EffectiveId == id)?.Example?.Invoke(value) ?? "";

    public string GetSettingGridJson(string id) => JsonConvert.SerializeObject(
        _registry.Descriptors.FirstOrDefault(d => d.EffectiveId == id)?.Grid?.Invoke() ?? []);

    public string TryNormalizeDescriptorJson(string descriptorId, string? rawJson, bool hasToken)
    {
        SettingDescriptor? descriptor = _registry.Descriptors
            .FirstOrDefault(d => string.Equals(d.EffectiveId, descriptorId, StringComparison.OrdinalIgnoreCase));
        if (descriptor == null) return "{\"success\":false}";
        SettingRawValue raw;
        if (!hasToken)
        {
            raw = SettingRawValue.Null;
        }
        else
        {
            try
            {
                raw = SettingRawValue.From(JToken.Parse(rawJson ?? "null"));
            }
            catch
            {
                return "{\"success\":false}";
            }
        }
        if (!descriptor.TryNormalize(raw, out SettingRawValue normalized))
        {
            return "{\"success\":false}";
        }
        return JsonConvert.SerializeObject(new JObject
        {
            ["success"] = true,
            ["hasToken"] = normalized.Token != null,
            ["normalizedToken"] = normalized.Token?.DeepClone()
        }, Formatting.None);
    }

    public string NormalizeProviderJson(string fullJson, string? changedKey, bool hasChangedKey, string authorityName, string contextJson)
    {
        JObject tree = ParseObject(fullJson);
        SettingAuthority authority = ParseAuthority(authorityName);
        SettingHookContext context = ParseHookContext(contextJson);
        foreach (ISettingHook hook in _registry.Hooks)
        {
            tree = hook.Normalize((JObject)tree.DeepClone(), hasChangedKey ? changedKey : null, authority, context);
        }
        return JsonConvert.SerializeObject(tree, Formatting.None);
    }

    public string MigrateProviderLayerJson(string json, int fromVersion, int toVersion, string authorityName)
    {
        JObject tree = ParseObject(json);
        SettingAuthority authority = ParseAuthority(authorityName);
        foreach (ISettingHook hook in _registry.Hooks)
        {
            tree = hook.MigrateLayer((JObject)tree.DeepClone(), fromVersion, toVersion, authority);
        }
        return JsonConvert.SerializeObject(tree, Formatting.None);
    }

    public void OnProviderCommittedJson(string json, string authorityName, string contextJson)
    {
        JObject tree = ParseObject(json);
        SettingAuthority authority = ParseAuthority(authorityName);
        SettingCommitContext context = ParseCommitContext(contextJson);
        foreach (ISettingHook hook in _registry.Hooks)
        {
            hook.OnCommitted((JObject)tree.DeepClone(), authority, context);
        }
    }

    private static JObject ParseObject(string json)
    {
        try
        {
            return JObject.Parse(json);
        }
        catch
        {
            return new JObject();
        }
    }

    private static SettingAuthority ParseAuthority(string name) =>
        Enum.TryParse(name, ignoreCase: true, out SettingAuthority authority) ? authority : SettingAuthority.Server;

    public static SettingHookContext ParseHookContext(string json)
    {
        JObject obj = ParseObject(json);
        return new SettingHookContext
        {
            ModId = obj.Value<string>("modId") ?? string.Empty,
            IsMultiplayer = obj.Value<bool?>("isMultiplayer") ?? false,
            IsServer = obj.Value<bool?>("isServer") ?? true,
            IsAdmin = obj.Value<bool?>("isAdmin") ?? false,
            WorldId = obj.Value<string>("worldId") ?? "local"
        };
    }

    public static SettingCommitContext ParseCommitContext(string json)
    {
        JObject obj = ParseObject(json);
        return new SettingCommitContext
        {
            ModId = obj.Value<string>("modId") ?? string.Empty,
            IsMultiplayer = obj.Value<bool?>("isMultiplayer") ?? false,
            IsServer = obj.Value<bool?>("isServer") ?? true,
            IsAdmin = obj.Value<bool?>("isAdmin") ?? false,
            IsGlobalPromotion = obj.Value<bool?>("isGlobalPromotion") ?? false,
            ChangedKey = obj.Value<string?>("changedKey"),
            ChangedKeys = obj["changedKeys"]?.ToObject<string[]>() ?? []
        };
    }

    public static string HookContextJson(SettingHookContext context)
    {
        return JsonConvert.SerializeObject(new JObject
        {
            ["modId"] = context.ModId,
            ["isMultiplayer"] = context.IsMultiplayer,
            ["isServer"] = context.IsServer,
            ["isAdmin"] = context.IsAdmin,
            ["worldId"] = context.WorldId
        }, Formatting.None);
    }

    public static string CommitContextJson(SettingCommitContext context)
    {
        return JsonConvert.SerializeObject(new JObject
        {
            ["modId"] = context.ModId,
            ["isMultiplayer"] = context.IsMultiplayer,
            ["isServer"] = context.IsServer,
            ["isAdmin"] = context.IsAdmin,
            ["isGlobalPromotion"] = context.IsGlobalPromotion,
            ["changedKey"] = context.ChangedKey,
            ["changedKeys"] = new JArray(context.ChangedKeys)
        }, Formatting.None);
    }
}
