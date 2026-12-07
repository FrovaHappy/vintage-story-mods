using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

namespace SeraphQoL.Visuals;

public enum ResourceCategory
{
    None,
    Resin,
    TerraPreta,
    MeteoricIron,
    RuinedChest,
    CrackedVessel,
    BonySoil
}

public sealed record ResourceParticlesOptions(
    bool Resin,
    bool TerraPreta,
    bool MeteoricIron,
    bool RuinedChest = false,
    bool CrackedVessel = false,
    bool BonySoil = false);

public sealed record ResourceParticleRule(
    ResourceCategory Category,
    string Wildcard,
    System.Func<string, bool> Matches,
    System.Func<ResourceParticlesOptions, bool> IsEnabled);

/// <summary>
/// Reglas compartidas por el clasificador y el servicio de particulas para evitar desincronizacion.
/// </summary>
public static class ResourceParticleRules
{
    public static readonly IReadOnlyList<ResourceParticleRule> All =
    [
        new(
            ResourceCategory.Resin,
            "log-resin-*",
            path => path.StartsWith("log-resin-", StringComparison.OrdinalIgnoreCase),
            options => options.Resin),
        new(
            ResourceCategory.TerraPreta,
            "soil-compost-*",
            path => path.StartsWith("soil-compost-", StringComparison.OrdinalIgnoreCase),
            options => options.TerraPreta),
        new(
            ResourceCategory.MeteoricIron,
            "meteorite-*",
            path => path.StartsWith("meteorite-", StringComparison.OrdinalIgnoreCase)
                || path.Contains("meteoriciron", StringComparison.OrdinalIgnoreCase),
            options => options.MeteoricIron),
        new(
            ResourceCategory.CrackedVessel,
            "lootvessel-*",
            path => path.StartsWith("lootvessel-", StringComparison.OrdinalIgnoreCase),
            options => options.CrackedVessel),
        new(
            ResourceCategory.BonySoil,
            "bonysoil*",
            path => path.Equals("bonysoil", StringComparison.OrdinalIgnoreCase),
            options => options.BonySoil)
    ];
}

/// <summary>
/// Decide, por posicion, si un contenedor compartido debe emitir las particulas de loot arruinado.
/// </summary>
public static class ResourceParticlesPositionPolicy
{
    public static readonly IReadOnlyList<string> RuinedChestWildcards =
    [
        "chest-*",
        "stationarybasket-*",
        "clutter"
    ];

    public static bool IsRuinedChestType(string? type)
    {
        return type is "collapsed1" or "collapsed2" or "collapsed3" or "collapsed4"
            or "aged" or "aged2" or "chestrubble";
    }

    public static bool ShouldEmitRuinedChestParticles(Block block, IBlockAccessor blockAccessor, BlockPos pos)
    {
        if (block is BlockGenericTypedContainer)
        {
            var container = blockAccessor.GetBlockEntity(pos) as BlockEntityGenericTypedContainer;
            return IsRuinedChestType(container?.type);
        }

        if (block is BlockClutter)
        {
            BEBehaviorShapeFromAttributes? behavior = blockAccessor.GetBlockEntity(pos)
                ?.GetBehavior<BEBehaviorShapeFromAttributes>();
            return IsRuinedChestType(behavior?.Type);
        }

        return false;
    }
}

/// <summary>
/// Clasifica bloques clave de exploracion (resina, Terra Preta, hierro meteorico, loot enterrado)
/// para particulas nativas.
/// </summary>
public static class ResourceBlockClassifier
{
    public static ResourceCategory Classify(string? blockCode, ResourceParticlesOptions options)
    {
        if (string.IsNullOrWhiteSpace(blockCode)) return ResourceCategory.None;

        string path = blockCode;
        int colon = path.IndexOf(':');
        if (colon >= 0) path = path[(colon + 1)..];

        foreach (ResourceParticleRule rule in ResourceParticleRules.All)
        {
            if (rule.IsEnabled(options) && rule.Matches(path))
            {
                return rule.Category;
            }
        }

        return ResourceCategory.None;
    }
}
