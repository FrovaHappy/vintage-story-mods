using HarmonyLib;
using SeraphQoL.Config;
using SeraphQoL.Handbook;
using SeraphQoL.Inventory.ItemEvents;
using SeraphQoL.Policy;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace SeraphQoL.Patches;

internal interface ICommonPatchHooks
{
    ISharedStateReader SharedState { get; }
    void OnHeldBagGetOrCreateSlots(ItemStack bagStack, int targetSlots, InventoryBase parentInv, IWorldAccessor world);
}

internal interface IServerPatchHooks : ICommonPatchHooks
{
    void TryAutoLootHarvestable(EntityBehaviorHarvestable behavior, IServerPlayer player);
}

internal interface IClientPatchHooks : ICommonPatchHooks
{
    Client.ItemTrackingMonitor? ActivityMonitor { get; }
    SeraphQoLClientConfig ClientConfig { get; }
    HandbookRecipeService? HandbookService { get; }
    bool ShouldSuppressCreatureContents(EntityBehaviorHarvestable behavior, EntityAgent byEntity, ItemSlot itemslot, Vec3d hitPosition);
    void OnBloomeryInteract(BlockPos pos);
    void OnRenderSlotItemBefore(IRenderAPI render, ItemSlot slot, double posX, double posY, float size);
    void OnSurvivalInventoryComposed(GuiComposer composer);
    void OnInventoryDialogClosed();
    void OnContainerOpened(GuiComposer composer, IInventory? containerInventory);
    void OnRenderSlotGrid(GuiElementItemSlotGridBase grid, IInventory inventory);
    bool TryHandleSpecialSlotClick(ICoreClientAPI capi, IInventory inventory, int slotIndex);
    bool TryToggleRadialToolModeMenu(out bool handledResult);
    void OnWaypointLayerRebuilt(WaypointMapLayer layer);
    void OnFirepitGuiOpened(GuiDialogBlockEntityFirepit dialog);
    void OnFirepitGuiClosed(GuiDialogBlockEntityFirepit dialog);
    void OnFirepitSlotModified(GuiDialogBlockEntityFirepit dialog);
    void RecordPlayerDrop(ItemKey item, int quantity, ItemEndpoint source);
}

// Harmony invokes static hooks. In single player both sides can share the same patch targets.
internal static class PatchBindings
{
    private const string CommonId = "seraphmods.seraphqol.common";
    private const string ClientId = "seraphmods.seraphqol.client";
    private static readonly object Gate = new();
    internal static IClientPatchHooks? Client { get; private set; }
    internal static IServerPatchHooks? Server { get; private set; }

    internal static ICommonPatchHooks? ForSide(EnumAppSide side) =>
        side == EnumAppSide.Server ? Server : Client;

    internal static void Bind<T>(ICoreAPI api, T hooks) where T : class, IClientPatchHooks, IServerPatchHooks
    {
        lock (Gate)
        {
            if (api.Side == EnumAppSide.Client) Client = hooks;
            else Server = hooks;

            if (!Harmony.HasAnyPatches(CommonId))
            {
                var common = new Harmony(CommonId);
                common.CreateClassProcessor(typeof(SeraphQoLCommonPatches)).Patch();
                common.CreateClassProcessor(typeof(BloomeryVanillaPatches)).Patch();
            }
            if (api.Side != EnumAppSide.Client || Harmony.HasAnyPatches(ClientId)) return;

            var client = new Harmony(ClientId);
            client.CreateClassProcessor(typeof(SeraphQoLClientPatches)).Patch();
            client.CreateClassProcessor(typeof(SeraphQoLHandbookPatches)).Patch();
            client.CreateClassProcessor(typeof(SeraphQoLItemActivityPatches)).Patch();
            client.CreateClassProcessor(typeof(BlockTransferPatches)).Patch();
            client.CreateClassProcessor(typeof(SeraphQoLResourceParticlePatches)).Patch();
            if (SeraphQoLCompassPatches.CanPatch(api))
            {
                client.CreateClassProcessor(typeof(SeraphQoLCompassPatches)).Patch();
            }
        }
    }

    internal static void Unbind(ICommonPatchHooks hooks)
    {
        lock (Gate)
        {
            if (ReferenceEquals(Client, hooks))
            {
                Client = null;
                new Harmony(ClientId).UnpatchAll(ClientId);
            }
            else if (ReferenceEquals(Server, hooks)) Server = null;
            else return;

            if (Client == null && Server == null) new Harmony(CommonId).UnpatchAll(CommonId);
        }
    }
}
