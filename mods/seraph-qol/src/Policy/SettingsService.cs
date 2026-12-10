using System.Reflection;
using SeraphQoL.Config;
using Vintagestory.API.Datastructures;

namespace SeraphQoL.Policy;

/// <summary>
/// Sole server-side mutator of the canonical server configuration and its shared policy snapshot.
/// Live ConfigLib edits mutate a draft; only an explicit commit publishes game-visible changes.
/// </summary>
public sealed class SettingsService
{
    private static readonly Lazy<HashSet<string>> ServerSettingKeys = new(CreateServerSettingKeys);

    private readonly Action<SeraphQoLServerConfig>? _persist;
    private uint _version;
    private bool _autoLootBlocked;
    private bool _draftDirty;

    public SettingsService(
        SeraphQoLServerConfig config,
        Action<SeraphQoLServerConfig>? persist = null,
        uint initialVersion = 0)
    {
        Config = config;
        Config.Normalize();
        Draft = new SeraphQoLServerConfig();
        Draft.SyncConfigSettingsFrom(Config);
        _persist = persist;
        _version = initialVersion;
        CurrentPolicy = BuildPolicy();
    }

    public SeraphQoLServerConfig Config { get; }
    public SeraphQoLServerConfig Draft { get; }
    public bool HasDraftChanges => _draftDirty;
    public SharedPolicy CurrentPolicy { get; private set; }
    public event Action<SharedPolicy>? PolicyChanged;

    /// <summary>
    /// Applies a ConfigLib edit to the draft only. Nothing is persisted or published.
    /// </summary>
    public bool TryPreview(string? key, IAttribute? value)
    {
        if (!IsServerSettingKey(key) || value == null)
        {
            return false;
        }

        if (!Draft.ApplySetting(key, value))
        {
            return false;
        }

        _draftDirty = true;
        return true;
    }

    /// <summary>
    /// Commits the draft to the canonical config, persists it and publishes one policy snapshot.
    /// </summary>
    public bool CommitDraft()
    {
        if (!_draftDirty)
        {
            return false;
        }

        Config.SyncConfigSettingsFrom(Draft);
        Config.Normalize();
        Draft.SyncConfigSettingsFrom(Config);
        _draftDirty = false;
        _version++;
        CurrentPolicy = BuildPolicy();
        Persist();
        PolicyChanged?.Invoke(CurrentPolicy);
        return true;
    }

    /// <summary>
    /// Drops pending preview edits and restores the draft from the canonical config.
    /// </summary>
    public void ResetDraft()
    {
        Draft.SyncConfigSettingsFrom(Config);
        _draftDirty = false;
    }

    public void SetAutoLootBlocked(bool blocked)
    {
        _autoLootBlocked = blocked;
        CurrentPolicy = BuildPolicy();
    }

    public void Persist() => _persist?.Invoke(Config);

    public static bool IsServerSettingKey(string? key) =>
        !string.IsNullOrWhiteSpace(key) && ServerSettingKeys.Value.Contains(key);

    private SharedPolicy BuildPolicy()
    {
        SharedPolicy policy = PolicyBuilder.Build(Config, _version);
        return _autoLootBlocked
            ? policy with { AutoLoot = policy.AutoLoot with { Enabled = false } }
            : policy;
    }

    private static HashSet<string> CreateServerSettingKeys()
    {
        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (PropertyInfo property in typeof(SeraphQoLServerConfig).GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (property.CanWrite)
            {
                keys.Add(property.Name);
            }
        }
        return keys;
    }
}
