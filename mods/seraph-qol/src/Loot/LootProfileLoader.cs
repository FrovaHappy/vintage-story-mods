using Newtonsoft.Json;
using Vintagestory.API.Common;

namespace SeraphQoL.Loot;

/// <summary>
/// Loads and validates JSON loot profiles from the mod assets.
/// </summary>
public static class LootProfileLoader
{
    public const string AssetFolder = "config/loot-profiles";
    public const string DefaultProfileId = "betterloot-inspired";

    public static LootProfileDefinition? Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;

        try
        {
            LootProfileDefinition? profile = JsonConvert.DeserializeObject<LootProfileDefinition>(json);
            if (profile == null || string.IsNullOrWhiteSpace(profile.Id)) return null;

            var entities = new List<LootEntityRule>();
            foreach (LootEntityRule? entity in profile.Entities ?? [])
            {
                if (entity == null) continue;

                entity.EntityPatterns ??= new List<string>();

                var tiers = new List<LootTierRule>();
                foreach (LootTierRule? tier in entity.Tiers ?? [])
                {
                    if (tier == null) continue;

                    tier.TierPatterns ??= new List<string>();
                    tier.Drops = (tier.Drops ?? [])
                        .Where(drop => drop != null && !string.IsNullOrWhiteSpace(drop.Code))
                        .ToList();
                    foreach (LootDropDefinition drop in tier.Drops)
                    {
                        drop.Avg = NormalizeFinite(drop.Avg);
                        drop.Var = NormalizeFinite(drop.Var);
                    }
                    tiers.Add(tier);
                }
                entity.Tiers = tiers;

                if (tiers.Count > 0)
                {
                    entities.Add(entity);
                }
            }

            profile.Entities = entities;
            return entities.Count == 0 ? null : profile;
        }
        catch (Exception)
        {
            // Profile JSON is external asset input; malformed data must not fail server load.
            return null;
        }
    }

    private static double NormalizeFinite(double value) =>
        double.IsNaN(value) || double.IsInfinity(value) ? 0.0 : Math.Max(0.0, value);

    public static LootProfileDefinition? Load(IAssetManager assets, string? profileId)
    {
        string safeId = SanitizeId(profileId);
        AssetLocation location = new(SeraphQoL.Config.SeraphQoLLang.Domain, $"{AssetFolder}/{safeId}.json");
        IAsset? asset = assets.TryGet(location);
        return Parse(asset?.ToText());
    }

    public static string SanitizeId(string? profileId)
    {
        if (string.IsNullOrWhiteSpace(profileId)) return DefaultProfileId;

        var builder = new System.Text.StringBuilder(profileId.Length);
        foreach (char c in profileId.Trim())
        {
            if (char.IsLetterOrDigit(c) || c is '-' or '_')
            {
                builder.Append(char.ToLowerInvariant(c));
            }
        }

        return builder.Length == 0 ? DefaultProfileId : builder.ToString();
    }
}
