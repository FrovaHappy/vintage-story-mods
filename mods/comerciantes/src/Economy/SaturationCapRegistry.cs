using Newtonsoft.Json;
using Vintagestory.API.Common;

namespace Comerciantes;

public sealed class SaturationCapOverride
{
    public int? MaxUnits { get; set; }
    public double? MaxVolumeGev { get; set; }
}

public sealed class SaturationCapsFile
{
    [JsonProperty("caps")]
    public Dictionary<string, SaturationCapOverride> Caps { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

public readonly record struct SaturationCapLimits(
    int MaxUnits,
    double MaxVolumeGev,
    bool HasExplicitVolumeCap);

/// <summary>
/// Resuelve los limites de unidades y GEV por item o patron. Los overrides del ModConfig
/// pisan al asset; la coincidencia exacta gana sobre la wildcard mas larga.
/// </summary>
public sealed class SaturationCapRegistry
{
    private Dictionary<string, SaturationCapOverride> _assetCaps = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, SaturationCapOverride> _configCaps = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, SaturationCapOverride> _exact = new(StringComparer.OrdinalIgnoreCase);
    private List<(string Prefix, SaturationCapOverride Override)> _wildcards = [];

    public void LoadFromAssets(ICoreAPI api)
    {
        IAsset? asset = api.Assets.TryGet(new AssetLocation("tradersoverhaul", "config/saturation_caps.json"));
        if (asset == null)
        {
            ApplyAssetCaps(null);
            return;
        }

        SaturationCapsFile? parsed = asset.ToObject<SaturationCapsFile>();
        ApplyAssetCaps(parsed?.Caps);
    }

    public void ApplyAssetCaps(IReadOnlyDictionary<string, SaturationCapOverride>? caps)
    {
        _assetCaps = NormalizeCaps(caps);
        Rebuild();
    }

    public void ApplyConfigCaps(IReadOnlyDictionary<string, SaturationCapOverride>? caps)
    {
        _configCaps = NormalizeCaps(caps);
        Rebuild();
    }

    public SaturationCapLimits Resolve(string? itemCode, ComerciantesConfig config)
    {
        int defaultUnits = Math.Max(0, config.SaturationMaxUnits);
        var fallback = new SaturationCapLimits(defaultUnits, 0, false);
        if (string.IsNullOrWhiteSpace(itemCode)) return fallback;

        SaturationCapOverride? matched = null;
        if (_exact.TryGetValue(itemCode, out SaturationCapOverride? exact))
        {
            matched = exact;
        }
        else
        {
            foreach ((string prefix, SaturationCapOverride cap) in _wildcards)
            {
                if (itemCode.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    matched = cap;
                    break;
                }
            }
        }

        if (matched == null) return fallback;

        int maxUnits = matched.MaxUnits ?? defaultUnits;
        bool hasExplicitGev = matched.MaxVolumeGev.HasValue;
        double maxGev = hasExplicitGev ? matched.MaxVolumeGev!.Value : 0.0;
        return new SaturationCapLimits(Math.Max(0, maxUnits), Math.Max(0, maxGev), hasExplicitGev);
    }

    private void Rebuild()
    {
        _exact = new Dictionary<string, SaturationCapOverride>(StringComparer.OrdinalIgnoreCase);
        _wildcards = [];

        var combined = new Dictionary<string, SaturationCapOverride>(StringComparer.OrdinalIgnoreCase);
        foreach ((string pattern, SaturationCapOverride cap) in _assetCaps)
        {
            combined[pattern] = cap;
        }
        foreach ((string pattern, SaturationCapOverride cap) in _configCaps)
        {
            combined[pattern] = cap;
        }

        foreach ((string pattern, SaturationCapOverride cap) in combined)
        {
            if (pattern.EndsWith('*'))
            {
                _wildcards.Add((pattern[..^1], cap));
            }
            else
            {
                _exact[pattern] = cap;
            }
        }

        _wildcards.Sort(static (a, b) => b.Prefix.Length.CompareTo(a.Prefix.Length));
    }

    private static Dictionary<string, SaturationCapOverride> NormalizeCaps(
        IReadOnlyDictionary<string, SaturationCapOverride>? source)
    {
        var result = new Dictionary<string, SaturationCapOverride>(StringComparer.OrdinalIgnoreCase);
        if (source == null) return result;

        foreach ((string pattern, SaturationCapOverride cap) in source)
        {
            if (string.IsNullOrWhiteSpace(pattern) || cap == null) continue;

            int? maxUnits = null;
            if (cap.MaxUnits.HasValue && cap.MaxUnits.Value >= 0)
            {
                maxUnits = Math.Clamp(cap.MaxUnits.Value, 0, 20);
            }

            double? maxGev = null;
            if (cap.MaxVolumeGev.HasValue
                && !double.IsNaN(cap.MaxVolumeGev.Value)
                && !double.IsInfinity(cap.MaxVolumeGev.Value))
            {
                maxGev = Math.Clamp(cap.MaxVolumeGev.Value, 0.0, 1_000_000_000.0);
            }

            var clean = new SaturationCapOverride
            {
                MaxUnits = maxUnits,
                MaxVolumeGev = maxGev
            };

            if (clean.MaxUnits.HasValue || clean.MaxVolumeGev.HasValue)
            {
                result[pattern.Trim()] = clean;
            }
        }

        return result;
    }
}
