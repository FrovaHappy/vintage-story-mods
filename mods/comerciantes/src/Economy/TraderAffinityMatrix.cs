using Newtonsoft.Json;
using Vintagestory.API.Common;

namespace Comerciantes;

public sealed class TraderAffinitiesFile
{
    [JsonProperty("defaultMultiplier")]
    public double DefaultMultiplier { get; set; } = 1.0;

    [JsonProperty("archetypes")]
    public Dictionary<string, Dictionary<string, double>> Archetypes { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

/// <summary>
/// Resuelve el multiplicador de afinidad entre un arquetipo de comerciante y un item.
/// </summary>
public sealed class TraderAffinityMatrix
{
    private double _defaultMultiplier = 1.0;
    private readonly Dictionary<string, Dictionary<string, double>> _archetypes = new(StringComparer.OrdinalIgnoreCase);

    public void LoadFromAssets(ICoreAPI api)
    {
        IAsset? asset = api.Assets.TryGet(new AssetLocation("tradersoverhaul", "config/trader_affinities.json"));
        if (asset == null)
        {
            api.Logger.Warning("[TradersOverhaul] Missing config/trader_affinities.json.");
            return;
        }

        TraderAffinitiesFile? parsed = asset.ToObject<TraderAffinitiesFile>();
        if (parsed != null)
        {
            Load(parsed);
        }
    }

    public void Load(TraderAffinitiesFile parsed)
    {
        _defaultMultiplier = parsed.DefaultMultiplier is >= 0 and <= 10 ? parsed.DefaultMultiplier : 1;
        _archetypes.Clear();
        foreach ((string archetype, Dictionary<string, double> map) in parsed.Archetypes ?? [])
        {
            if (map == null || string.IsNullOrWhiteSpace(archetype)) continue;
            var entries = _archetypes[archetype] = new(StringComparer.OrdinalIgnoreCase);
            foreach (var (category, multiplier) in map)
                if (multiplier is >= 0 and <= 10) entries[category] = multiplier;
        }
    }

    internal void Set(string job, string category, double value)
    {
        if (!_archetypes.TryGetValue(job, out var entries)) _archetypes[job] = entries = new(StringComparer.OrdinalIgnoreCase);
        entries[category] = value;
    }

    public double Affinity(string traderArchetype, string category, string? fallback = null)
    {
        if (!_archetypes.TryGetValue(traderArchetype, out Dictionary<string, double>? categories))
        {
            return _defaultMultiplier;
        }

        return categories.TryGetValue(category, out double mult) ? mult :
            fallback != null ? categories.GetValueOrDefault(fallback, _defaultMultiplier) : _defaultMultiplier;
    }

    public static string ClassifyItemCategory(CollectibleObject collectible) => ClassifyPath(collectible.Code?.Path ?? "");

    public static string ClassifyPath(string path)
    {
        if (path is "firewood" or "agedfirewood" or "charcoal" or "peatbrick" or "coke" or "coal-contaminated"
            or "ore-lignite" or "ore-bituminouscoal" or "ore-anthracite") return "fuel";
        if (path is "ore-alum" or "ore-lapislazuli" or "ore-corundum" or "ore-borax" or "ore-cinnabar"
            or "ore-sylvite" or "ore-quartz" or "ore-olivine" or "ore-sulfur" or "ore-fluorite"
            or "ore-graphite" or "ore-kernite" or "ore-phosphorite" or "saltpeter" or "flint"
            || path.StartsWith("powder-", StringComparison.Ordinal) || path.StartsWith("crushed-", StringComparison.Ordinal))
            return "artisan_raw";
        if (path.StartsWith("grain-", StringComparison.Ordinal)) return "grain";
        if (path.StartsWith("jewelry-", StringComparison.Ordinal)) return "jewelry";

        if (path.StartsWith("axe-", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("knife-", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("cleaver-", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("bow-", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("arrow-", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("backpack-", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("lantern-", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("oillamp-", StringComparison.OrdinalIgnoreCase)
            || path.Equals("linensack", StringComparison.OrdinalIgnoreCase))
        {
            return "field_gear";
        }

        if (path.StartsWith("chandelier-", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("paperlantern-", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("chest-", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("bed-", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("glass-", StringComparison.OrdinalIgnoreCase))
        {
            return "furniture_glass";
        }

        if (path.StartsWith("ingot-", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("nugget-", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("metalplate-", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("metalbit-", StringComparison.OrdinalIgnoreCase)
            || path is "ironbloom" or "stone-meteorite-iron"
            || path.StartsWith("anvil-", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("ore-", StringComparison.OrdinalIgnoreCase))
        {
            return path.Contains("gold", StringComparison.OrdinalIgnoreCase)
                || path.Contains("silver", StringComparison.OrdinalIgnoreCase)
                ? "luxuries_relics"
                : "base_metals";
        }

        if (path.StartsWith("blade-", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("sword-", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("spear-", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("pickaxe-", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("prospectingpick-", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("shovel-", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("snowshovel-", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("shield-", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("roundshield-", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("armor-", StringComparison.OrdinalIgnoreCase))
        {
            return "weapons_mining";
        }

        if (path.StartsWith("saw-", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("hammer-", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("chisel-", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("shears-", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("wrench-", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("tongs", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("crowbar-", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("solderingiron-", StringComparison.OrdinalIgnoreCase))
        {
            return "crafting_tools";
        }

        if (path.StartsWith("hoe-", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("scythe-", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("seeds-", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("legume-", StringComparison.OrdinalIgnoreCase))
        {
            return "farming";
        }

        if (path.StartsWith("bread-", StringComparison.OrdinalIgnoreCase)
            || path.Contains("cooked", StringComparison.OrdinalIgnoreCase))
        {
            return "food";
        }

        if (path.StartsWith("leather-", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("hide-", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("cloth-", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("linen-", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("flaxtwine", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("pelt-", StringComparison.OrdinalIgnoreCase))
        {
            return "pelts_textiles";
        }

        if (path.StartsWith("clothes-", StringComparison.OrdinalIgnoreCase))
        {
            return path.Contains("noble", StringComparison.OrdinalIgnoreCase)
                || path.Contains("prince", StringComparison.OrdinalIgnoreCase)
                || path.Contains("aristocrat", StringComparison.OrdinalIgnoreCase)
                || path.Contains("royal", StringComparison.OrdinalIgnoreCase)
                ? "noble_clothing"
                : "work_clothing";
        }

        if (path.StartsWith("gem-", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("painting-", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("lore-", StringComparison.OrdinalIgnoreCase))
        {
            return "luxuries_relics";
        }

        if (path.StartsWith("clay-", StringComparison.OrdinalIgnoreCase)
            || path.Equals("fat", StringComparison.OrdinalIgnoreCase)
            || path.Equals("beeswax", StringComparison.OrdinalIgnoreCase))
        {
            return "artisan_raw";
        }

        return "building_materials";
    }
}
