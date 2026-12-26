using Newtonsoft.Json.Linq;

namespace Modules.Setting;

public sealed class SettingTab
{
    public required string Id { get; init; }
    public required string LabelKey { get; init; }
    public int Order { get; init; }
}

public sealed class SettingSubTab
{
    public required string TabId { get; init; }
    public required string Id { get; init; }
    public required string LabelKey { get; init; }
    public int Order { get; init; }
}

public sealed class SettingSection
{
    public required string TabId { get; init; }
    public required string SubTabId { get; init; }
    public required string Id { get; init; }
    public required string LabelKey { get; init; }
    public int Order { get; init; }
}

public sealed class SettingHookContext
{
    public required string ModId { get; init; }
    public bool IsMultiplayer { get; init; }
    public bool IsServer { get; init; }
    public bool IsAdmin { get; init; }
    public string WorldId { get; init; } = "local";
}

public sealed class SettingCommitContext
{
    public required string ModId { get; init; }
    public bool IsMultiplayer { get; init; }
    public bool IsServer { get; init; }
    public bool IsAdmin { get; init; }
    public bool IsGlobalPromotion { get; init; }
    public string? ChangedKey { get; init; }
    public IReadOnlyList<string> ChangedKeys { get; init; } = [];
}

public interface ISettingHook
{
    JObject Normalize(JObject fullJson, string? changedKey, SettingAuthority authority, SettingHookContext context);
    JObject MigrateLayer(JObject json, int fromVersion, int toVersion, SettingAuthority authority);
    void OnCommitted(JObject fullJson, SettingAuthority authority, SettingCommitContext context);
}


public interface ISettingsProvider
{
    string ModId { get; }
    string DisplayName { get; }
    string LogoAsset { get; }
    string RequiredApiRange { get; }
    int SchemaVersion => 1;
    bool ClientOnly => false;
    bool LocalWorldOverrides => false;
    void Register(ISettingRegistry registry);
}

public interface ISettingRegistry
{
    void AddDescriptor(SettingDescriptor descriptor);
    void AddTab(string id, string labelKey, int order);
    void AddSubTab(string tabId, string id, string labelKey, int order);
    void AddSection(string tabId, string subTabId, string id, string labelKey, int order);
    void AddHook(ISettingHook hook);
}

public sealed class SettingRegistry : ISettingRegistry
{
    private readonly List<SettingDescriptor> _descriptors = new();
    private readonly List<SettingTab> _tabs = new();
    private readonly List<SettingSubTab> _subTabs = new();
    private readonly List<SettingSection> _sections = new();
    private readonly List<ISettingHook> _hooks = new();

    public IReadOnlyList<SettingDescriptor> Descriptors => _descriptors;
    public IReadOnlyList<SettingTab> Tabs => _tabs;
    public IReadOnlyList<SettingSubTab> SubTabs => _subTabs;
    public IReadOnlyList<SettingSection> Sections => _sections;
    public IReadOnlyList<ISettingHook> Hooks => _hooks;

    internal bool ValidateRequirements(out string? error)
    {
        var fields = _descriptors.ToDictionary(d => d.EffectiveId, StringComparer.OrdinalIgnoreCase);
        foreach (var field in _descriptors)
        {
            var seen = new HashSet<SettingDescriptor> { field };
            var current = field;
            while (current.Requires is { } id)
            {
                if (!fields.TryGetValue(id, out var parent) || !parent.IsVisible ||
                    parent.PrimitiveKind != SettingPrimitiveKind.Bool || !seen.Add(parent))
                {
                    error = $"Invalid or circular requirement '{id}' for '{field.EffectiveId}'.";
                    return false;
                }
                current = parent;
            }
        }
        error = null;
        return true;
    }

    public void AddDescriptor(SettingDescriptor descriptor)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        if (string.IsNullOrWhiteSpace(descriptor.JsonKey)) throw new ArgumentException("Descriptor requires a JSON key.", nameof(descriptor));
        string id = descriptor.EffectiveId;
        if (_descriptors.Any(d => string.Equals(d.EffectiveId, id, StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException($"Duplicate setting id '{id}'.");
        }
        _descriptors.Add(descriptor);
    }

    public void AddTab(string id, string labelKey, int order)
    {
        if (_tabs.Any(t => t.Id == id)) return;
        _tabs.Add(new SettingTab { Id = id, LabelKey = labelKey, Order = order });
    }

    public void AddSubTab(string tabId, string id, string labelKey, int order)
    {
        if (_subTabs.Any(t => t.TabId == tabId && t.Id == id)) return;
        _subTabs.Add(new SettingSubTab { TabId = tabId, Id = id, LabelKey = labelKey, Order = order });
    }

    public void AddSection(string tabId, string subTabId, string id, string labelKey, int order)
    {
        if (_sections.Any(s => s.TabId == tabId && s.SubTabId == subTabId && s.Id == id)) return;
        _sections.Add(new SettingSection { TabId = tabId, SubTabId = subTabId, Id = id, LabelKey = labelKey, Order = order });
    }

    public void AddHook(ISettingHook hook)
    {
        if (!_hooks.Contains(hook)) _hooks.Add(hook);
    }
}

public abstract class SettingsProvider<TConfig> : ISettingsProvider, ISettingHook where TConfig : class, new()
{
    protected ISettingRegistry Registry { get; private set; } = null!;

    public abstract string ModId { get; }
    public abstract string DisplayName { get; }
    public abstract string LogoAsset { get; }
    public virtual string RequiredApiRange => "[1.0,2.0)";
    public virtual int SchemaVersion => 1;

    public void Register(ISettingRegistry registry)
    {
        Registry = registry;
        RegisterDescriptors(registry);
        registry.AddHook(this);
    }

    protected abstract void RegisterDescriptors(ISettingRegistry registry);
    protected abstract TConfig CreateConfig();
    protected abstract void NormalizeConfig(TConfig config);
    protected virtual void ApplyDomainChange(string? changedKey, TConfig config, SettingAuthority authority) { }
    protected virtual void OnCommitted(TConfig config, SettingAuthority authority, SettingCommitContext context) { }
    protected virtual JObject MigrateLayer(JObject json, int fromVersion, int toVersion, SettingAuthority authority) => json;

    protected TConfig ParseConfig(JObject fullJson, SettingAuthority authority)
    {
        TConfig config = CreateConfig();
        if (Registry is not SettingRegistry concrete) return config;
        foreach (SettingDescriptor descriptor in concrete.Descriptors)
        {
            if (descriptor.ConfigType != typeof(TConfig) || descriptor.Authority != authority) continue;
            if (fullJson.TryGetValue(descriptor.JsonKey, StringComparison.OrdinalIgnoreCase, out JToken? token))
            {
                descriptor.ApplyToConfig(config, SettingRawValue.From(token));
            }
        }
        return config;
    }

    protected JObject WriteConfig(JObject fullJson, TConfig config, SettingAuthority authority)
    {
        if (Registry is not SettingRegistry concrete) return fullJson;
        foreach (SettingDescriptor descriptor in concrete.Descriptors)
        {
            if (descriptor.ConfigType != typeof(TConfig) || descriptor.Authority != authority) continue;
            fullJson[descriptor.JsonKey] = descriptor.ExtractFromConfig(config).Token ?? JValue.CreateNull();
        }
        return fullJson;
    }

    JObject ISettingHook.Normalize(JObject fullJson, string? changedKey, SettingAuthority authority, SettingHookContext context)
    {
        TConfig config = ParseConfig(fullJson, authority);
        ApplyDomainChange(changedKey, config, authority);
        NormalizeConfig(config);
        return WriteConfig(fullJson, config, authority);
    }

    JObject ISettingHook.MigrateLayer(JObject json, int fromVersion, int toVersion, SettingAuthority authority) =>
        MigrateLayer(json, fromVersion, toVersion, authority);

    void ISettingHook.OnCommitted(JObject fullJson, SettingAuthority authority, SettingCommitContext context)
    {
        TConfig config = ParseConfig(fullJson, authority);
        NormalizeConfig(config);
        OnCommitted(config, authority, context);
    }
}

