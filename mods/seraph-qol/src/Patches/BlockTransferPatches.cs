using System.Reflection;
using HarmonyLib;
using SeraphQoL.Bloomery;
using SeraphQoL.Client;
using Vintagestory.API.Common;
using Vintagestory.GameContent;

namespace SeraphQoL.Patches;

[HarmonyPatch]
internal static class BlockTransferPatches
{
    // Patch the actual receiver: both halves of a trough and stacked ground
    // storage can forward the interaction to another position.
    internal static IEnumerable<MethodBase> TargetMethods()
    {
        foreach (var type in AccessTools.GetTypesFromAssembly(typeof(BlockEntityCrate).Assembly))
        {
            if (!typeof(IBlockEntityContainer).IsAssignableFrom(type)
                && !typeof(BlockEntityItemPile).IsAssignableFrom(type)
                && !typeof(BEBehaviorContainer).IsAssignableFrom(type)
                && type != typeof(BlockEntityToolrack) && type != typeof(BEBehaviorMannequin)
                && type != typeof(BlockEntityBloomery)) continue;
            foreach (var method in type.GetMethods(BindingFlags.Instance | BindingFlags.DeclaredOnly
                | BindingFlags.Public | BindingFlags.NonPublic))
            {
                if (method.IsAbstract || method.ContainsGenericParameters) continue;
                if (method.Name is not ("OnInteract" or "Interact" or "OnPlayerInteract" or
                    "OnPlayerInteractStart" or "OnBlockInteractStart" or "TryAdd")) continue;
                if (method.GetParameters().Any(p => p.ParameterType == typeof(IPlayer))) yield return method;
            }
        }
    }

    [HarmonyPrefix, HarmonyPriority(Priority.First)]
    private static void Prefix(object __instance, object[] __args, out BlockTransfer? __state)
    {
        __state = null;
        var block = __instance as BlockEntity ?? (__instance as BlockEntityBehavior)?.Blockentity;
        if (block?.Api?.Side != EnumAppSide.Client || PatchBindings.Client?.ActivityMonitor is not { } monitor
            || __args.OfType<IPlayer>().FirstOrDefault() is not { } player) return;
        try
        {
            IInventory? inventory = __instance switch
            {
                BlockEntityBloomery bloomery => BloomeryBlockAccess.GetInventory(bloomery),
                BlockEntityItemPile pile => pile.inventory,
                BlockEntityToolrack rack => rack.inventory,
                BEBehaviorMannequin mannequin => mannequin.Inventory,
                BEBehaviorContainer behavior => behavior.Inventory,
                IBlockEntityContainer container => container.Inventory,
                _ => null
            };
            if (inventory == null) return;
            var pos = block.Pos;
            __state = monitor.BeginTransfer(player, inventory,
                $"{block.GetType().Name}:{pos.dimension}:{pos.X},{pos.Y},{pos.Z}",
                __instance.GetType() == typeof(BlockEntityTrough));
        }
        catch (Exception ex) { block.Api.Logger.Warning("[SeraphQoL] Block capture failed: {0}", ex.Message); }
    }

    [HarmonyFinalizer]
    private static void Finalizer(BlockTransfer? __state, Exception? __exception)
    {
        if (__state == null) return;
        try { __state.Monitor.EndTransfer(__state, __exception == null); }
        catch (Exception ex) { (__state.Inventory as InventoryBase)?.Api?.Logger.Warning("[SeraphQoL] Block delta failed: {0}", ex.Message); }
    }
}
