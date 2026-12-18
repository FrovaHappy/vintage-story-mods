using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using SeraphQoL.Compass;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.Client.NoObf;

namespace SeraphQoL.Patches;

/// <summary>
/// Moves the vanilla block/entity info HUD down while the compass occupies the top of the screen.
/// The transpiler swaps a single <c>GuiStyle.DialogToScreenPadding</c> load for a configurable margin;
/// if another mod already transpiles the target, registration is skipped.
/// </summary>
[HarmonyPatch]
public static class SeraphQoLCompassPatches
{
    private static readonly FieldInfo? DialogPaddingField =
        AccessTools.Field(typeof(GuiStyle), nameof(GuiStyle.DialogToScreenPadding));

    private static readonly MethodInfo? MarginMethod =
        AccessTools.Method(typeof(SeraphQoLCompassPatches), nameof(GetBlockInfoMargin));

    private static double GetBlockInfoMargin() =>
        PatchBindings.Client?.ClientConfig is { EnableCompass: true } cfg
            ? CompassGeometry.ComputeBlockInfoMargin(cfg.CompassVerticalOffset, cfg.CompassScale)
            : GuiStyle.DialogToScreenPadding;

    internal static bool CanPatch(ICoreAPI api)
    {
        MethodInfo? target = AccessTools.Method(typeof(HudElementBlockAndEntityInfo), "ComposeBlockInfoHud");
        if (target == null || DialogPaddingField?.FieldType != typeof(double) || MarginMethod == null)
        {
            api.Logger.Warning("[SeraphQoL] Compass HUD: incompatible block info layout; keeping the vanilla position.");
            return false;
        }
        if (Harmony.GetPatchInfo(target)?.Transpilers.Count > 0)
        {
            api.Logger.Warning("[SeraphQoL] Compass HUD: another mod already transpiles ComposeBlockInfoHud; the block info HUD will not be offset.");
            return false;
        }
        if (api.ModLoader.IsModEnabled("minimalcompass"))
        {
            api.Logger.Warning("[SeraphQoL] Compass HUD: MinimalCompass is loaded; both compass strips may overlap.");
        }
        return true;
    }

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(HudElementBlockAndEntityInfo), "ComposeBlockInfoHud")]
    public static IEnumerable<CodeInstruction> TranspileComposeBlockInfoHud(
        IEnumerable<CodeInstruction> instructions)
    {
        bool replaced = false;
        foreach (CodeInstruction instruction in instructions)
        {
            if (!replaced && MarginMethod != null && DialogPaddingField?.FieldType == typeof(double)
                && instruction.opcode == OpCodes.Ldsfld
                && Equals(instruction.operand, DialogPaddingField))
            {
                replaced = true;
                yield return new CodeInstruction(OpCodes.Call, MarginMethod)
                {
                    labels = instruction.labels,
                    blocks = instruction.blocks
                };
                continue;
            }

            yield return instruction;
        }
    }
}
