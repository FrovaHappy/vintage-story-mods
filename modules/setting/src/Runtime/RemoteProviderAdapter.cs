using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Modules.Setting;

/// <summary>
/// Host-side adapter that exposes a provider from another mod assembly copy of the shared module
/// through the same ISettingsProvider/ISettingHook contracts as a local provider.
/// </summary>
public sealed class RemoteProviderAdapter : ISettingsProvider, ISettingHook
{
    private readonly object _remoteHost;
    private readonly string _modId;
    private readonly string _displayName;
    private readonly string _logoAsset;
    private readonly string _requiredApiRange;
    private readonly int _schemaVersion;

    public RemoteProviderAdapter(object remoteHost, string metadataJson)
    {
        _remoteHost = remoteHost;
        JObject meta = JObject.Parse(metadataJson);
        _modId = meta.Value<string>("modId") ?? throw new InvalidOperationException("Remote provider has no mod id.");
        _displayName = meta.Value<string>("displayName") ?? _modId;
        _logoAsset = meta.Value<string>("logoAsset") ?? string.Empty;
        _requiredApiRange = meta.Value<string>("requiredApiRange") ?? "[1.0,2.0)";
        _schemaVersion = meta.Value<int?>("schemaVersion") ?? 1;
        ClientOnly = meta.Value<bool?>("clientOnly") ?? false;
        LocalWorldOverrides = meta.Value<bool?>("localWorldOverrides") ?? false;
    }

    public string ModId => _modId;
    public string DisplayName => _displayName;
    public string LogoAsset => _logoAsset;
    public string RequiredApiRange => _requiredApiRange;
    public int SchemaVersion => _schemaVersion;
    public bool ClientOnly { get; }
    public bool LocalWorldOverrides { get; }

    public void Register(ISettingRegistry registry)
    {
        string schemaJson = SettingModuleHub.Invoke<string>(_remoteHost, "GetProviderSchemaJson") ?? string.Empty;
        if (string.IsNullOrWhiteSpace(schemaJson)) return;
        JObject schema = JObject.Parse(schemaJson);
        foreach (JObject tab in (schema["tabs"] as JArray ?? []).OfType<JObject>())
        {
            registry.AddTab(tab.Value<string>("id") ?? string.Empty, tab.Value<string>("labelKey") ?? string.Empty, tab.Value<int?>("order") ?? 0);
        }
        foreach (JObject subTab in (schema["subTabs"] as JArray ?? []).OfType<JObject>())
        {
            registry.AddSubTab(
                subTab.Value<string>("tabId") ?? string.Empty,
                subTab.Value<string>("id") ?? string.Empty,
                subTab.Value<string>("labelKey") ?? string.Empty,
                subTab.Value<int?>("order") ?? 0);
        }
        foreach (JObject section in (schema["sections"] as JArray ?? []).OfType<JObject>())
        {
            registry.AddSection(
                section.Value<string>("tabId") ?? string.Empty,
                section.Value<string>("subTabId") ?? string.Empty,
                section.Value<string>("id") ?? string.Empty,
                section.Value<string>("labelKey") ?? string.Empty,
                section.Value<int?>("order") ?? 0);
        }
        foreach (JObject descriptorJson in (schema["descriptors"] as JArray ?? []).OfType<JObject>())
        {
            registry.AddDescriptor(CreateDescriptor(descriptorJson));
        }
        registry.AddHook(this);
    }

    private RemoteSettingDescriptor CreateDescriptor(JObject json)
    {
        SettingConstraints constraints = ParseConstraints(json["constraints"] as JObject);
        SettingPrimitiveKind kind = Enum.TryParse(json.Value<string>("primitiveKind"), ignoreCase: true, out SettingPrimitiveKind parsedKind)
            ? parsedKind
            : SettingPrimitiveKind.String;
        JToken defaultToken = json["defaultToken"]?.DeepClone() ?? JValue.CreateNull();
        string? gridKey = json.Value<string>("gridKey");
        string id = json.Value<string>("id") ?? string.Empty;
        return new RemoteSettingDescriptor(_remoteHost, kind, constraints, defaultToken)
        {
            Id = id,
            CardRow = json.Value<int?>("cardRow") ?? 0,
            GridKey = gridKey ?? "",
            AutomaticText = json.Value<string>("automaticText") ?? "",
            Editor = JsonField.Read(json["editor"]),
            Requires = json.Value<string>("requires"),
            Advanced = json.Value<bool>("advanced"),
            Applies = Enum.TryParse<SettingApplication>(json.Value<string>("applies"), out var mode) ? mode : null,
            Unit = json.Value<string>("unit"),
            Example = json.Value<bool?>("example") == true ? value =>
                SettingModuleHub.Invoke<string>(_remoteHost, "GetSettingExample", id, value) ?? "" : null,
            OverrideId = json.Value<string>("overrideId") ?? "",
            Grid = gridKey == null ? null : () => JsonConvert.DeserializeObject<SettingGridChoice[]>(
                SettingModuleHub.Invoke<string>(_remoteHost, "GetSettingGridJson", id) ?? "[]") ?? [],
            JsonKey = json.Value<string>("jsonKey") ?? string.Empty,
            TabId = json.Value<string>("tabId") ?? string.Empty,
            SubTabId = json.Value<string>("subTabId") ?? string.Empty,
            SectionId = json.Value<string>("sectionId") ?? string.Empty,
            Authority = Enum.TryParse(json.Value<string>("authority"), ignoreCase: true, out SettingAuthority authority)
                ? authority
                : SettingAuthority.Server,
            SupportsWorldOverride = json.Value<bool?>("supportsWorldOverride") ?? true,
            Order = json.Value<int?>("order") ?? 0,
            LabelKey = json.Value<string>("labelKey") ?? string.Empty,
            HelpKey = json.Value<string>("helpKey") ?? string.Empty,
            SectionActivator = json.Value<bool?>("sectionActivator") ?? false,
            IsVisible = json.Value<bool?>("isVisible") ?? true
        };
    }

    private static SettingConstraints ParseConstraints(JObject? json)
    {
        if (json == null) return SettingConstraints.None;
        var choices = (json["choices"] as JArray)?.Values<string>().Where(c => c != null).Select(c => c!).ToArray();
        if (choices is { Length: > 0 }) return SettingConstraints.Choice(choices);
        double? min = json.Value<double?>("min");
        double? max = json.Value<double?>("max");
        if (min.HasValue && max.HasValue)
        {
            return SettingConstraints.Range(min.Value, max.Value, json.Value<double?>("step"));
        }
        return SettingConstraints.None;
    }

    public JObject Normalize(JObject fullJson, string? changedKey, SettingAuthority authority, SettingHookContext context)
    {
        string? result = SettingModuleHub.Invoke<string>(
            _remoteHost,
            "NormalizeProviderJson",
            JsonConvert.SerializeObject(fullJson, Formatting.None),
            changedKey,
            changedKey != null,
            authority.ToString(),
            SettingProviderBridge.HookContextJson(context));
        if (string.IsNullOrWhiteSpace(result)) return fullJson;
        try
        {
            return JObject.Parse(result);
        }
        catch
        {
            return fullJson;
        }
    }

    public JObject MigrateLayer(JObject json, int fromVersion, int toVersion, SettingAuthority authority)
    {
        string? result = SettingModuleHub.Invoke<string>(
            _remoteHost,
            "MigrateProviderLayerJson",
            JsonConvert.SerializeObject(json, Formatting.None),
            fromVersion,
            toVersion,
            authority.ToString());
        if (string.IsNullOrWhiteSpace(result)) return json;
        try
        {
            return JObject.Parse(result);
        }
        catch
        {
            return json;
        }
    }

    public void OnCommitted(JObject fullJson, SettingAuthority authority, SettingCommitContext context)
    {
        SettingModuleHub.Invoke(
            _remoteHost,
            "OnProviderCommittedJson",
            JsonConvert.SerializeObject(fullJson, Formatting.None),
            authority.ToString(),
            SettingProviderBridge.CommitContextJson(context));
    }
}

public sealed class RemoteSettingDescriptor : SettingDescriptor
{
    private readonly object _remoteHost;
    private readonly SettingPrimitiveKind _kind;
    private readonly SettingConstraints _constraints;
    private readonly JToken _defaultToken;

    public RemoteSettingDescriptor(object remoteHost, SettingPrimitiveKind kind, SettingConstraints constraints, JToken defaultToken)
    {
        _remoteHost = remoteHost;
        _kind = kind;
        _constraints = constraints;
        _defaultToken = defaultToken;
    }

    public override Type ConfigType => typeof(JObject);
    public override SettingPrimitiveKind PrimitiveKind => _kind;
    public override SettingConstraints PrimitiveConstraints => _constraints;
    public override SettingRawValue DefaultRaw => SettingRawValue.From(_defaultToken.DeepClone());

    public override bool TryNormalize(SettingRawValue raw, out SettingRawValue normalized)
    {
        string? rawJson = raw.Token == null ? null : JsonConvert.SerializeObject(raw.Token, Formatting.None);
        string? result = SettingModuleHub.Invoke<string>(
            _remoteHost,
            "TryNormalizeDescriptorJson",
            EffectiveId,
            rawJson,
            raw.Token != null);
        if (string.IsNullOrWhiteSpace(result))
        {
            normalized = default;
            return false;
        }
        try
        {
            JObject response = JObject.Parse(result);
            if (response.Value<bool?>("success") != true)
            {
                normalized = default;
                return false;
            }
            bool hasToken = response.Value<bool?>("hasToken") ?? false;
            if (!hasToken)
            {
                normalized = SettingRawValue.Null;
                return true;
            }
            JToken token = response["normalizedToken"] ?? JValue.CreateNull();
            normalized = SettingRawValue.From(token);
            return true;
        }
        catch
        {
            normalized = default;
            return false;
        }
    }

    public override void ApplyToConfig(object config, SettingRawValue raw)
    {
        if (config is JObject obj && raw.Token != null)
        {
            obj[JsonKey] = raw.Token.DeepClone();
        }
    }

    public override SettingRawValue ExtractFromConfig(object config)
    {
        if (config is JObject obj && obj.TryGetValue(JsonKey, StringComparison.OrdinalIgnoreCase, out JToken? token))
        {
            return SettingRawValue.From(token);
        }
        return DefaultRaw;
    }

    public override JToken SerializeDefaultToken() => _defaultToken.DeepClone();
}
