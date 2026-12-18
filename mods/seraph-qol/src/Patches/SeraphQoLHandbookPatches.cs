using System.Reflection;
using System.Reflection.Emit;
using System.Text;
using HarmonyLib;
using SeraphQoL.Handbook;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using Vintagestory.GameContent;

namespace SeraphQoL.Patches;

/// <summary>
/// Parches Harmony ligeros para las mejoras de recetas del Handbook (scroll de variantes,
/// auto-relleno de grilla, ícono de herramienta/durabilidad y tamaño máximo de stack).
/// </summary>
[HarmonyPatch]
public static class SeraphQoLHandbookPatches
{
    private static HandbookRecipeService? Handbook => PatchBindings.Client?.HandbookService;

    private static readonly MethodInfo? PointInsideMethod =
        AccessTools.Method(typeof(Rectangled), nameof(Rectangled.PointInside), [typeof(double), typeof(double)]);

    private static readonly MethodInfo? UpdateGridHookMethod =
        AccessTools.Method(typeof(SeraphQoLHandbookPatches), nameof(UpdateGridSlideshow));

    private static readonly MethodInfo? UpdateStackHookMethod =
        AccessTools.Method(typeof(SeraphQoLHandbookPatches), nameof(UpdateItemstackSlideshow));

    private static readonly MethodInfo? SetIngredientMethod =
        AccessTools.Method(typeof(SeraphQoLHandbookPatches), nameof(SetIngredient));

    private static void SetIngredient(CraftingRecipeIngredient? ingredient)
    {
        if (Handbook is { } service) service.CurrentIngredient = ingredient;
    }

    public static void UpdateGridSlideshow(
        bool mouseOver,
        ref int index,
        ref int secondCounter,
        RichTextComponentBase component)
    {
        Handbook?.UpdateSlideshowIndex(mouseOver, ref index, ref secondCounter, component);
    }

    public static void UpdateItemstackSlideshow(
        bool mouseOver,
        ref int index,
        RichTextComponentBase component)
    {
        int unused = 0;
        Handbook?.UpdateSlideshowIndex(mouseOver, ref index, ref unused, component);
    }

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(SlideshowGridRecipeTextComponent), nameof(SlideshowGridRecipeTextComponent.RenderInteractiveElements))]
    public static IEnumerable<CodeInstruction> TranspileSlideshowGrid(IEnumerable<CodeInstruction> instructions) =>
        TranspileSlideshow(instructions, typeof(SlideshowGridRecipeTextComponent), isGrid: true);

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(SlideshowItemstackTextComponent), nameof(SlideshowItemstackTextComponent.RenderInteractiveElements))]
    public static IEnumerable<CodeInstruction> TranspileSlideshowStack(IEnumerable<CodeInstruction> instructions) =>
        TranspileSlideshow(instructions, typeof(SlideshowItemstackTextComponent), isGrid: false);

    private static IEnumerable<CodeInstruction> TranspileSlideshow(
        IEnumerable<CodeInstruction> instructions,
        Type componentType,
        bool isGrid)
    {
        FieldInfo? indexField = AccessTools.Field(componentType, isGrid ? "currentItemIndex" : "curItemIndex");
        FieldInfo? secondCounterField = isGrid ? AccessTools.Field(componentType, "secondCounter") : null;
        MethodInfo? hook = isGrid ? UpdateGridHookMethod : UpdateStackHookMethod;

        bool lookForElement = isGrid;
        bool lookForPointInside = indexField != null && hook != null && (!isGrid || secondCounterField != null);

        foreach (CodeInstruction inst in instructions)
        {
            if (isGrid && inst.opcode == OpCodes.Ret && SetIngredientMethod != null)
            {
                yield return new CodeInstruction(OpCodes.Ldnull)
                {
                    labels = inst.labels,
                    blocks = inst.blocks
                };
                yield return new CodeInstruction(OpCodes.Call, SetIngredientMethod);
                yield return new CodeInstruction(OpCodes.Ret);
                lookForElement = false;
                continue;
            }

            yield return inst;

            if (lookForElement
                && SetIngredientMethod != null
                && inst.operand is MethodInfo called
                && typeof(CraftingRecipeIngredient).IsAssignableFrom(called.ReturnType)
                && called.Name == "GetElementInGrid")
            {
                yield return new CodeInstruction(OpCodes.Dup);
                yield return new CodeInstruction(OpCodes.Call, SetIngredientMethod);
                lookForElement = false;
            }

            if (lookForPointInside
                && PointInsideMethod != null
                && inst.Calls(PointInsideMethod))
            {
                yield return new CodeInstruction(OpCodes.Dup);
                yield return new CodeInstruction(OpCodes.Ldarg_0);
                yield return new CodeInstruction(OpCodes.Ldflda, indexField!);
                if (isGrid)
                {
                    yield return new CodeInstruction(OpCodes.Ldarg_0);
                    yield return new CodeInstruction(OpCodes.Ldflda, secondCounterField!);
                }
                yield return new CodeInstruction(OpCodes.Ldarg_0);
                yield return new CodeInstruction(OpCodes.Call, hook!);
                lookForPointInside = false;
            }
        }
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(GuiDialog), nameof(GuiDialog.OnMouseWheel))]
    public static void PrefixDialogMouseWheel(GuiDialog __instance, MouseWheelEventArgs args)
    {
        if (__instance is GuiDialogHandbook)
        {
            Handbook?.OnHandbookMouseWheel(args);
        }
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(GuiDialog), nameof(GuiDialog.OnMouseMove))]
    public static void PrefixDialogMouseMove(GuiDialog __instance)
    {
        if (__instance is GuiDialogHandbook)
        {
            Handbook?.OnHandbookMouseMove();
        }
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(GuiDialogHandbook), nameof(GuiDialogHandbook.OnRenderGUI))]
    public static void PrefixHandbookRenderGui()
    {
        Handbook?.OnHandbookRenderBegin();
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(GuiDialogHandbook), nameof(GuiDialogHandbook.OnGuiOpened))]
    public static void PostfixHandbookOpened()
    {
        Handbook?.RequestNearbyScanIfNeeded(force: true);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(CollectibleObject), nameof(CollectibleObject.OnHandbookRecipeRender))]
    public static void PostfixHandbookRecipeRender(CollectibleObject __instance, IRecipeBase? recipe, double x, double y, double size)
    {
        Handbook?.OnHandbookRecipeRender(__instance, recipe, x, y, size);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(CollectibleObject), nameof(CollectibleObject.GetHeldItemInfo))]
    public static void PostfixGetHeldItemInfo(CollectibleObject __instance, StringBuilder dsc)
    {
        Handbook?.OnGetHeldItemInfo(__instance, dsc);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(CollectibleBehaviorHandbookTextAndExtraInfo), "addCreatedByInfo")]
    public static void PostfixAddCreatedByInfo(List<RichTextComponentBase> components)
    {
        Handbook?.OnCreatedByInfo(components);
    }
}
