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
            if (profile == null || string.IsNullOrWhiteSpace(profile.Id) || profile.Entities == null || profile.Entities.Count == 0) return null;

            foreach (LootEntityRule entity in profile.Entities)
            {
                entity.EntityPatterns ??= new List<string>();
                entity.Tiers ??= new List<LootTierRule>();
                foreach (LootTierRule tier in entity.Tiers)
                {
                    tier.TierPatterns ??= new List<string>();
                    tier.Drops ??= new List<LootDropDefinition>();
                }
            }

            return profile;
        }
        catch (JsonException)
        {
            return null;
        }
    }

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
