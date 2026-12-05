using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Vintagestory.API.Client;
using Vintagestory.Client.NoObf;

namespace SeraphQoL.Patches;

/// <summary>
/// Moves the vanilla block/entity info HUD down while the compass occupies the top of the screen.
/// The transpiler swaps a single <c>GuiStyle.DialogToScreenPadding</c> load for a configurable margin;
/// if another mod already patched the target, registration is skipped by <see cref="SeraphQoLModSystem"/>.
/// </summary>
[HarmonyPatch]
public static class SeraphQoLCompassPatches
{
    public static double CompassBlockInfoTopMargin = 10.0;

    private static readonly FieldInfo? DialogPaddingField =
        AccessTools.Field(typeof(GuiStyle), nameof(GuiStyle.DialogToScreenPadding));

    private static readonly FieldInfo? MarginField =
        AccessTools.Field(typeof(SeraphQoLCompassPatches), nameof(CompassBlockInfoTopMargin));

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(HudElementBlockAndEntityInfo), "ComposeBlockInfoHud")]
    public static IEnumerable<CodeInstruction> TranspileComposeBlockInfoHud(
        IEnumerable<CodeInstruction> instructions)
    {
        if (DialogPaddingField == null || MarginField == null)
        {
            foreach (CodeInstruction instruction in instructions)
            {
                yield return instruction;
            }
            yield break;
        }

        bool replaced = false;
        foreach (CodeInstruction instruction in instructions)
        {
            if (!replaced
                && instruction.opcode == OpCodes.Ldsfld
                && Equals(instruction.operand, DialogPaddingField))
            {
                replaced = true;
                yield return new CodeInstruction(OpCodes.Ldsfld, MarginField)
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
