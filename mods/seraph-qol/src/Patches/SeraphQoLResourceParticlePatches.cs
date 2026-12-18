using HarmonyLib;
using SeraphQoL.Config;
using SeraphQoL.Visuals;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

namespace SeraphQoL.Patches;

/// <summary>
/// Limita las particulas de cofre arruinado a las variantes que comparten un mismo codigo de bloque.
/// </summary>
[HarmonyPatch(typeof(Block), nameof(Block.ShouldReceiveClientParticleTicks))]
public static class SeraphQoLResourceParticlePatches
{
    [HarmonyPostfix]
    public static void Postfix(Block __instance, IWorldAccessor world, BlockPos pos, ref bool __result)
    {
        if (!__result) return;
        if (world.Side != EnumAppSide.Client) return;
        if (__instance is not (BlockGenericTypedContainer or BlockClutter)) return;

        if (PatchBindings.Client?.ClientConfig is not SeraphQoLClientConfig cfg) return;
        if (!cfg.EnableResourceParticles || !cfg.HighlightRuinedChestParticles) return;

        __result = ResourceParticlesPositionPolicy.ShouldEmitRuinedChestParticles(
            __instance,
            world.BlockAccessor,
            pos);
    }
}
