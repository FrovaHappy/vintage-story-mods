using SeraphQoL.Config;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;

namespace SeraphQoL.Visuals;

/// <summary>
/// Adjunta y actualiza AdvancedParticleProperties nativos directamente sobre bloques clave (patron Particles Plus).
/// </summary>
public sealed class ResourceParticlesService
{
    private readonly ICoreClientAPI _capi;
    private readonly SeraphQoLModSystem _modSystem;
    private readonly Dictionary<int, AdvancedParticleProperties[]?> _originalParticles = new();
    private bool _capturedOriginals;

    public ResourceParticlesService(ICoreClientAPI capi, SeraphQoLModSystem modSystem)
    {
        _capi = capi;
        _modSystem = modSystem;
    }

    public void ApplyConfiguredParticles()
    {
        if (_capi.World == null) return;

        SeraphQoLClientConfig cfg = _modSystem.ClientConfig;
        ResourceParticlesOptions options = _modSystem.BuildResourceParticlesOptions();

        if (!_capturedOriginals)
        {
            CaptureOriginals();
            _capturedOriginals = true;
        }

        foreach ((int blockId, AdvancedParticleProperties[]? orig) in _originalParticles)
        {
            Block? blk = _capi.World.GetBlock(blockId);
            if (blk != null)
            {
                blk.ParticleProperties = orig ?? Array.Empty<AdvancedParticleProperties>();
            }
        }

        if (!cfg.EnableResourceParticles) return;

        foreach (ResourceParticleRule rule in ResourceParticleRules.All)
        {
            if (rule.IsEnabled(options))
            {
                AttachToWildcard(rule.Wildcard, CreateParticles(rule.Category), rule.Matches);
            }
        }

        if (options.RuinedChest)
        {
            AdvancedParticleProperties[] ruinedChestParticles = CreateRuinedChestParticles();
            foreach (string wildcard in ResourceParticlesPositionPolicy.RuinedChestWildcards)
            {
                AttachToWildcard(wildcard, ruinedChestParticles);
            }
        }
    }

    private void CaptureOriginals()
    {
        foreach (ResourceParticleRule rule in ResourceParticleRules.All)
        {
            CaptureWildcard(rule.Wildcard);
        }

        foreach (string wildcard in ResourceParticlesPositionPolicy.RuinedChestWildcards)
        {
            CaptureWildcard(wildcard);
        }
    }

    private void CaptureWildcard(string wildcard)
    {
        Block[]? found = _capi.World.SearchBlocks(new AssetLocation("game", wildcard));
        if (_modSystem.Diagnostics.Enabled) _modSystem.Diagnostics.Log("ResourceParticles", "capture wildcard={0} matched={1}", wildcard, found?.Length ?? 0);
        if (found == null) return;
        foreach (Block blk in found)
        {
            if (blk == null || blk.Id == 0) continue;
            _originalParticles.TryAdd(blk.Id, blk.ParticleProperties);
        }
    }

    private void AttachToWildcard(string wildcard, AdvancedParticleProperties[] extra, System.Func<string, bool>? matches = null)
    {
        Block[]? blocks = _capi.World.SearchBlocks(new AssetLocation("game", wildcard));
        if (_modSystem.Diagnostics.Enabled) _modSystem.Diagnostics.Log("ResourceParticles", "attach wildcard={0} matched={1}", wildcard, blocks?.Length ?? 0);
        if (blocks == null) return;

        foreach (Block blk in blocks)
        {
            if (blk == null || blk.Id == 0) continue;
            if (matches != null && !matches(blk.Code.Path)) continue;

            AdvancedParticleProperties[]? orig = _originalParticles.TryGetValue(blk.Id, out AdvancedParticleProperties[]? saved)
                ? saved
                : blk.ParticleProperties;

            blk.ParticleProperties = (orig != null && orig.Length > 0)
                ? orig.Concat(extra).ToArray()
                : extra;
        }
    }

    private AdvancedParticleProperties[] CreateParticles(ResourceCategory category)
    {
        return category switch
        {
            ResourceCategory.Resin => CreateResinParticles(),
            ResourceCategory.TerraPreta => CreateSoilSmokeParticles(hue: 17f, sat: 195f, val: 42f),
            ResourceCategory.MeteoricIron => CreateMeteoricSparks(),
            ResourceCategory.RuinedChest => CreateRuinedChestParticles(),
            ResourceCategory.CrackedVessel => CreateCrackedVesselParticles(),
            ResourceCategory.BonySoil => CreateBonySoilParticles(),
            _ => Array.Empty<AdvancedParticleProperties>()
        };
    }

    private static AdvancedParticleProperties[] CreateResinParticles()
    {
        (float xOff, float zOff)[] sides =
        [
            (0f, 0.60f),
            (0f, -0.60f),
            (-0.60f, 0f),
            (0.60f, 0f)
        ];

        var list = new AdvancedParticleProperties[sides.Length];
        for (int i = 0; i < sides.Length; i++)
        {
            (float x, float z) = sides[i];
            list[i] = new AdvancedParticleProperties
            {
                HsvaColor =
                [
                    NatFloat.createUniform(22f, 3f),
                    NatFloat.createUniform(236f, 0f),
                    NatFloat.createUniform(252f, 0f),
                    NatFloat.createUniform(199f, 50f)
                ],
                PosOffset =
                [
                    NatFloat.createUniform(x, MathF.Abs(x) > 0.1f ? 0f : 0.2f),
                    NatFloat.createUniform(-0.5f, 0f),
                    NatFloat.createUniform(z, MathF.Abs(z) > 0.1f ? 0f : 0.2f)
                ],
                GravityEffect = NatFloat.createUniform(0.5f, 0f),
                LifeLength = NatFloat.createUniform(1.2f, 0f),
                Quantity = NatFloat.createUniform(0.05f, 0f),
                Size = NatFloat.createUniform(1.2f, 0.2f),
                SizeEvolve = new EvolvingNatFloat(EnumTransformFunction.LINEAR, 1.0f),
                Velocity =
                [
                    NatFloat.createUniform(0f, 0.5f),
                    NatFloat.createUniform(0f, 0.5f),
                    NatFloat.createUniform(0f, 0.5f)
                ],
                ParticleModel = EnumParticleModel.Cube,
                VertexFlags = 8192,
                TerrainCollision = true,
                WindAffectednes = 1.0f
            };
        }

        return list;
    }

    private static AdvancedParticleProperties[] CreateSoilSmokeParticles(float hue, float sat, float val)
    {
        var p = new AdvancedParticleProperties
        {
            HsvaColor =
            [
                NatFloat.createUniform(hue, 3f),
                NatFloat.createUniform(sat, 10f),
                NatFloat.createUniform(val, 12f),
                NatFloat.createUniform(175f, 40f)
            ],
            PosOffset =
            [
                NatFloat.createUniform(0f, 0.45f),
                NatFloat.createUniform(0.55f, 0.10f),
                NatFloat.createUniform(0f, 0.45f)
            ],
            OpacityEvolve = new EvolvingNatFloat(EnumTransformFunction.QUADRATIC, -16f),
            GravityEffect = NatFloat.createUniform(-0.025f, 0.008f),
            LifeLength = NatFloat.createUniform(0.75f, 0.15f),
            Quantity = NatFloat.createUniform(0.10f, 0.05f),
            Size = NatFloat.createUniform(0.32f, 0.08f),
            SizeEvolve = new EvolvingNatFloat(EnumTransformFunction.QUADRATIC, 1.1f),
            Velocity =
            [
                NatFloat.createUniform(0f, 0.04f),
                NatFloat.createUniform(0.05f, 0.08f),
                NatFloat.createUniform(0f, 0.04f)
            ],
            ParticleModel = EnumParticleModel.Quad,
            VertexFlags = 0,
            TerrainCollision = false,
            WindAffectednes = 0.8f
        };

        return [p];
    }

    private static AdvancedParticleProperties[] CreateMeteoricSparks()
    {
        // El hierro meteorico suele quedar enterrado 2-3 bloques: velocidad ascendente sin colision
        // para superar los 4 bloques de altura y permanecer visible desde la superficie.
        var p = new AdvancedParticleProperties
        {
            HsvaColor =
            [
                NatFloat.createUniform(15f, 5f),
                NatFloat.createUniform(185f, 30f),
                NatFloat.createUniform(205f, 35f),
                NatFloat.createUniform(225f, 35f)
            ],
            PosOffset =
            [
                NatFloat.createUniform(0f, 0.45f),
                NatFloat.createUniform(0.8f, 1.2f),
                NatFloat.createUniform(0f, 0.45f)
            ],
            OpacityEvolve = new EvolvingNatFloat(EnumTransformFunction.QUADRATIC, -18f),
            GravityEffect = NatFloat.createUniform(0f, 0f),
            LifeLength = NatFloat.createUniform(0.85f, 0.25f),
            Quantity = NatFloat.createUniform(0.55f, 0.25f),
            Size = NatFloat.createUniform(0.40f, 0.12f),
            Velocity =
            [
                NatFloat.createUniform(0f, 0.25f),
                NatFloat.createUniform(5.5f, 1.5f),
                NatFloat.createUniform(0f, 0.25f)
            ],
            ParticleModel = EnumParticleModel.Quad,
            VertexFlags = 110,
            TerrainCollision = false,
            DieInLiquid = false,
            WindAffectednes = 0.1f
        };

        return [p];
    }

    private AdvancedParticleProperties[] CreateRuinedChestParticles()
    {
        AdvancedParticleProperties dust = CreateRisingParticle(
            new ParticleTint(40f, 5f, 170f, 25f, 190f, 25f, 140f, 30f),
            quantity: 0.20f,
            quantityVariance: 0.05f,
            size: 0.18f,
            sizeVariance: 0.04f,
            model: EnumParticleModel.Quad,
            spread: 0.30f);

        AdvancedParticleProperties glint = CreateRisingParticle(
            new ParticleTint(45f, 5f, 60f, 30f, 240f, 15f, 200f, 30f),
            quantity: 0.025f,
            quantityVariance: 0.008f,
            size: 0.07f,
            sizeVariance: 0.015f,
            model: EnumParticleModel.Cube,
            vertexFlags: 110,
            spread: 0.20f);

        return [dust, glint];
    }

    private AdvancedParticleProperties[] CreateCrackedVesselParticles()
    {
        AdvancedParticleProperties dust = CreateRisingParticle(
            new ParticleTint(22f, 5f, 150f, 25f, 155f, 20f, 140f, 30f),
            quantity: 0.22f,
            quantityVariance: 0.05f,
            size: 0.19f,
            sizeVariance: 0.04f,
            model: EnumParticleModel.Quad,
            spread: 0.25f);

        AdvancedParticleProperties shards = CreateRisingParticle(
            new ParticleTint(32f, 8f, 90f, 25f, 190f, 25f, 180f, 30f),
            quantity: 0.04f,
            quantityVariance: 0.012f,
            size: 0.08f,
            sizeVariance: 0.02f,
            model: EnumParticleModel.Cube,
            gravity: 0.05f,
            shrink: true,
            spread: 0.20f);

        return [dust, shards];
    }

    private AdvancedParticleProperties[] CreateBonySoilParticles()
    {
        AdvancedParticleProperties dust = CreateRisingParticle(
            new ParticleTint(38f, 5f, 25f, 10f, 215f, 15f, 110f, 25f),
            quantity: 0.18f,
            quantityVariance: 0.04f,
            size: 0.18f,
            sizeVariance: 0.04f,
            model: EnumParticleModel.Quad,
            spread: 0.30f);

        AdvancedParticleProperties flecks = CreateRisingParticle(
            new ParticleTint(35f, 5f, 20f, 10f, 230f, 15f, 170f, 30f),
            quantity: 0.025f,
            quantityVariance: 0.008f,
            size: 0.07f,
            sizeVariance: 0.015f,
            model: EnumParticleModel.Cube,
            gravity: 0.02f,
            shrink: true,
            spread: 0.25f);

        return [dust, flecks];
    }

    private AdvancedParticleProperties CreateRisingParticle(
        ParticleTint tint,
        float quantity,
        float quantityVariance,
        float size,
        float sizeVariance,
        EnumParticleModel model,
        float gravity = 0f,
        bool shrink = false,
        int vertexFlags = 0,
        float spread = 0.28f)
    {
        float worstCaseRise = ResourceParticleRiseCap.WorstCaseEnvelopeRise(size, sizeVariance);
        if (!ResourceParticleRiseCap.IsWithinCap(worstCaseRise))
        {
            _modSystem.Diagnostics.LogWarning("ResourceParticles", "rising particle worst-case rise {0} exceeds cap {1}", worstCaseRise, ResourceParticleRiseCap.MaxRiseBlocks);
        }

        return new AdvancedParticleProperties
        {
            HsvaColor =
            [
                NatFloat.createUniform(tint.Hue, tint.HueVariance),
                NatFloat.createUniform(tint.Saturation, tint.SaturationVariance),
                NatFloat.createUniform(tint.Value, tint.ValueVariance),
                NatFloat.createUniform(tint.Alpha, tint.AlphaVariance)
            ],
            PosOffset =
            [
                NatFloat.createUniform(0f, spread),
                NatFloat.createUniform(ResourceParticleRiseCap.PosOffsetY, ResourceParticleRiseCap.PosOffsetYVariance),
                NatFloat.createUniform(0f, spread)
            ],
            OpacityEvolve = new EvolvingNatFloat(EnumTransformFunction.QUADRATIC, -14f),
            GravityEffect = NatFloat.createUniform(gravity, 0f),
            LifeLength = NatFloat.createUniform(ResourceParticleRiseCap.LifeLength, ResourceParticleRiseCap.LifeLengthVariance),
            Quantity = NatFloat.createUniform(quantity, quantityVariance),
            Size = NatFloat.createUniform(size, sizeVariance),
            SizeEvolve = new EvolvingNatFloat(
                shrink ? EnumTransformFunction.QUADRATIC : EnumTransformFunction.LINEAR,
                shrink ? 0.7f : 1.1f),
            Velocity =
            [
                NatFloat.createUniform(0f, 0.08f),
                NatFloat.createUniform(ResourceParticleRiseCap.VelocityY, ResourceParticleRiseCap.VelocityYVariance),
                NatFloat.createUniform(0f, 0.08f)
            ],
            ParticleModel = model,
            VertexFlags = vertexFlags,
            TerrainCollision = false,
            DieInLiquid = false,
            WindAffectednes = 0.15f
        };
    }

    private readonly record struct ParticleTint(
        float Hue,
        float HueVariance,
        float Saturation,
        float SaturationVariance,
        float Value,
        float ValueVariance,
        float Alpha,
        float AlphaVariance);
}
