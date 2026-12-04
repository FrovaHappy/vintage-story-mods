using Newtonsoft.Json;
using Vintagestory.API.Common;

namespace Comerciantes;

public sealed class SaturationGroupsFile
{
    [JsonProperty("groups")]
    public Dictionary<string, List<string>> Groups { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

/// <summary>
/// Resuelve que clave de saturacion comparte un item. Los grupos se definen con patrones
/// exactos o prefijos terminados en '*' y se combinan por id entre el asset y el ModConfig.
/// </summary>
public sealed class SaturationGroupRegistry
{
    private Dictionary<string, List<string>> _assetGroups = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, List<string>> _configGroups = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, string> _exact = new(StringComparer.OrdinalIgnoreCase);
    private List<(string Prefix, string GroupKey)> _wildcards = [];

    public static SaturationGroupRegistry Empty => new();

    public void LoadFromAssets(ICoreAPI api)
    {
        IAsset? asset = api.Assets.TryGet(new AssetLocation("tradersoverhaul", "config/saturation_groups.json"));
        if (asset == null)
        {
            _assetGroups = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            Rebuild();
            return;
        }

        SaturationGroupsFile? parsed = asset.ToObject<SaturationGroupsFile>();
        ApplyAssetGroups(parsed?.Groups);
    }

    public void ApplyAssetGroups(IReadOnlyDictionary<string, List<string>>? groups)
    {
        _assetGroups = NormalizeGroups(groups);
        Rebuild();
    }

    public void ApplyConfigGroups(IReadOnlyDictionary<string, List<string>>? groups)
    {
        _configGroups = NormalizeGroups(groups);
        Rebuild();
    }

    public string Resolve(string? itemCode)
    {
        if (string.IsNullOrWhiteSpace(itemCode)) return string.Empty;

        if (_exact.TryGetValue(itemCode, out string? exactGroup))
        {
            return exactGroup;
        }

        foreach ((string prefix, string groupKey) in _wildcards)
        {
            if (itemCode.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                return groupKey;
            }
        }

        return itemCode;
    }

    private void Rebuild()
    {
        _exact = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        _wildcards = [];

        var combined = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        foreach ((string id, List<string> patterns) in _assetGroups)
        {
            combined[id] = patterns;
        }
        foreach ((string id, List<string> patterns) in _configGroups)
        {
            combined[id] = patterns;
        }

        foreach ((string id, List<string> patterns) in combined)
        {
            string groupKey = $"group:{id}";
            foreach (string pattern in patterns)
            {
                if (pattern.EndsWith('*'))
                {
                    _wildcards.Add((pattern[..^1], groupKey));
                }
                else
                {
                    _exact[pattern] = groupKey;
                }
            }
        }

        _wildcards.Sort(static (a, b) =>
        {
            int length = b.Prefix.Length.CompareTo(a.Prefix.Length);
            return length != 0 ? length : string.Compare(a.GroupKey, b.GroupKey, StringComparison.OrdinalIgnoreCase);
        });
    }

    private static Dictionary<string, List<string>> NormalizeGroups(
        IReadOnlyDictionary<string, List<string>>? source)
    {
        var result = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        if (source == null) return result;

        foreach ((string id, List<string> patterns) in source)
        {
            if (string.IsNullOrWhiteSpace(id) || patterns == null) continue;

            List<string> clean = patterns
                .Where(pattern => !string.IsNullOrWhiteSpace(pattern))
                .Select(pattern => pattern.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Take(256)
                .ToList();

            if (clean.Count > 0)
            {
                result[id.Trim()] = clean;
            }
        }

        return result;
    }
}
