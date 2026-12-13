using SeraphQoL.Config;
using SeraphQoL.Network;
using System.Linq;
using SystemUI;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.Client.NoObf;
using Vintagestory.GameContent;

namespace SeraphQoL.Bloomery;

/// <summary>
/// Diálogo del bajo horno en etapa de preparación: dos casillas reales de mineral (la segunda
/// admite minerales equivalentes), el resultado previsto y una casilla real de combustible.
/// Sin botones: arrastrar y hacer clic funciona igual que en cualquier inventario vanilla.
/// </summary>
public sealed class GuiDialogBloomeryCalculator : UiDialogBase
{
    private static readonly double SlotSize = GuiElementPassiveItemSlot.unscaledSlotSize;
    private static readonly double SlotPadding = GuiElementItemSlotGridBase.unscaledSlotPadding;

    private readonly BloomeryService _service;
    private readonly InventoryGeneric _resultPreview;
    private readonly ItemSlot _resultSlot;

    private BlockPos? _pos;
    private bool _closingFromServer;
    private GuiDialog? _autoInventoryDialog;
    private long _liveTickListenerId;

    public GuiDialogBloomeryCalculator(ICoreClientAPI capi, BloomeryService service)
        : base(capi)
    {
        _service = service;
        _resultPreview = new InventoryGeneric(1, "seraphqol-bloomery-preview", capi, null);
        _resultSlot = _resultPreview[0];
    }

    protected override string ComposerKey => "seraphqol-bloomery";
    protected override string DialogTitle => SeraphQoLLang.Get("bloomery-ui-title");
    protected override double DialogWidth => 300;
    protected override double DialogHeight => 250;
    public override bool PrefersUngrabbedMouse => false;
    public override double DrawOrder => 0.25;

    public void RequestOpen(BlockPos pos)
    {
        if (!_service.IsEnabled || pos == null) return;
        if (IsOpened() && _pos != null && _pos.Equals(pos)) return;

        if (capi.World.BlockAccessor.GetBlockEntity(pos) is BlockEntityBloomery { IsBurning: true })
        {
            ShowError("bloomery-error-not-prepared");
            return;
        }

        _service.RequestScan(pos);
    }

    public void OnScanResult(BloomeryScanResultPacket packet)
    {
        _service.ApplySnapshot(packet);

        if (IsOpened() && _service.Menu != null && _service.MenuPos != null
            && _service.MenuPos.Equals(packet.Pos))
        {
            return;
        }

        if (!packet.FeatureEnabled)
        {
            if (IsOpened()) TryClose();
            return;
        }

        if (!packet.Valid || !string.IsNullOrEmpty(packet.MessageKey))
        {
            ShowError(string.IsNullOrEmpty(packet.MessageKey)
                ? "bloomery-error-block-missing"
                : packet.MessageKey);
            if (IsOpened()) TryClose();
            return;
        }

        if (!BloomeryCalculatorLogic.IsPreparationStage(packet.IsBurning, packet.HasOutput))
        {
            ShowError("bloomery-error-not-prepared");
            if (IsOpened()) TryClose();
            return;
        }

        _pos = packet.Pos.Copy();
        _service.OpenMenu(packet);

        if (!IsOpened()) TryOpen();
        EnsurePlayerInventoryVisible();
    }

    /// <summary>
    /// El diálogo solo tiene las casillas del horno. Para poder arrastrar desde el inventario del
    /// jugador se abre también el inventario vanilla, como hace cualquier contenedor.
    /// </summary>
    private void EnsurePlayerInventoryVisible()
    {
        if (_autoInventoryDialog?.IsOpened() == true) return;

        GuiDialogInventory? inventoryDialog = capi.Gui.LoadedGuis
            .OfType<GuiDialogInventory>()
            .FirstOrDefault();

        if (inventoryDialog == null || inventoryDialog.IsOpened()) return;
        if (inventoryDialog.TryOpen()) _autoInventoryDialog = inventoryDialog;
    }

    protected override ElementBounds CreateDialogBounds() =>
        ElementStdBounds.AutosizedMainDialog
            .WithAlignment(EnumDialogArea.RightMiddle)
            .WithFixedAlignmentOffset(-24, 0);

    protected override void ComposeContent(GuiComposer composer, ElementBounds contentBounds)
    {
        BloomeryMenuInventory? menu = _service.Menu;
        if (menu == null) return;

        double width = DialogWidth;
        double oreGridWidth = (SlotSize * 2) + SlotPadding;
        double rowWidth = (SlotSize * 3) + SlotPadding + 28;
        double startX = (width - rowWidth) * 0.5;
        double y = contentBounds.fixedY;

        composer.AddItemSlotGrid(
            menu,
            SendSlotPacket,
            2,
            new[] { BloomeryMenuInventory.OrePrimarySlotIndex, BloomeryMenuInventory.OreEquivalentSlotIndex },
            ElementBounds.Fixed(startX, y, oreGridWidth, SlotSize),
            "gridOre");

        composer.AddStaticText(
            "=",
            Theme.TitleFont(),
            EnumTextOrientation.Center,
            ElementBounds.Fixed(startX + oreGridWidth + 2, y, 24, SlotSize),
            "txtEquals");

        composer.AddPassiveItemSlot(
            ElementBounds.Fixed(startX + oreGridWidth + 28, y, SlotSize, SlotSize),
            _resultPreview,
            _resultSlot,
            true,
            "slotResult");

        y += SlotSize + 2;

        composer.AddDynamicText(
            string.Empty,
            Theme.MutedFont().WithFontSize(11).WithOrientation(EnumTextOrientation.Center),
            ElementBounds.Fixed(startX, y, oreGridWidth, 16),
            "txtOreCapacity");

        y += 22;

        composer.AddItemSlotGrid(
            menu,
            SendSlotPacket,
            1,
            new[] { BloomeryMenuInventory.FuelSlotIndex },
            ElementBounds.Fixed(startX, y, SlotSize, SlotSize),
            "gridFuel");

        y += SlotSize + 2;

        composer.AddDynamicText(
            string.Empty,
            Theme.MutedFont().WithFontSize(11).WithOrientation(EnumTextOrientation.Center),
            ElementBounds.Fixed(startX, y, SlotSize, 16),
            "txtFuelCapacity");

        y += 22;

        composer.AddDynamicText(
            string.Empty,
            Theme.BodyFont().WithOrientation(EnumTextOrientation.Center),
            ElementBounds.Fixed(0, y, width, 22),
            "txtStatus");

        y += 26;

        string hint = SeraphQoLLang.Get("bloomery-hint-inventory");
        if (menu.CapacityMultiplier > 1)
        {
            hint = $"{hint}  |  {SeraphQoLLang.Get("bloomery-capacity-multiplier", menu.CapacityMultiplier)}";
        }

        composer.AddStaticText(
            hint,
            Theme.MutedFont().WithFontSize(11),
            EnumTextOrientation.Center,
            ElementBounds.Fixed(0, y, width, 34),
            "txtBloomeryHint");
    }

    public override void OnGuiOpened()
    {
        base.OnGuiOpened();
        StartLiveUpdates();
        RefreshLiveViews();
    }

    public override void OnGuiClosed()
    {
        StopLiveUpdates();
        _service.CloseMenu(notifyServer: !_closingFromServer);
        _pos = null;

        if (_autoInventoryDialog?.IsOpened() == true) _autoInventoryDialog.TryClose();
        _autoInventoryDialog = null;

        base.OnGuiClosed();
    }

    /// <summary>Actualiza capacidad, resultado previsto y mensaje de encendido en vivo.</summary>
    private void RefreshLiveViews()
    {
        BloomeryMenuInventory? menu = _service.Menu;
        BloomeryScanResultPacket? snapshot = _service.Snapshot;
        if (menu == null || snapshot == null) return;

        SetDynamicText("txtOreCapacity", $"{menu.TotalOreCount}/{menu.OreCapacity}");
        SetDynamicText("txtFuelCapacity",
            $"{menu[BloomeryMenuInventory.FuelSlotIndex].StackSize}/{menu.FuelCapacity}");

        _resultSlot.Itemstack = BloomeryMaterialClassifier.DescribeResult(
            menu.CanonicalOreStack,
            capi.World,
            menu.TotalOreCount);

        BloomeryHeatStatus status = BloomeryCalculatorLogic.EvaluateHeatStatus(
            snapshot.IsBurning,
            snapshot.HasOutput,
            menu.TotalOreCount,
            menu[BloomeryMenuInventory.FuelSlotIndex].StackSize,
            menu.EffectiveRatio,
            snapshot.HasChimney);

        SetDynamicText("txtStatus", status == BloomeryHeatStatus.Ready
            ? SeraphQoLLang.Get("bloomery-status-ready")
            : string.Empty);
    }

    private void SetDynamicText(string key, string text)
    {
        GuiElementDynamicText? element = SingleComposer?.GetDynamicText(key);
        if (element != null && element.GetText() != text)
        {
            element.SetNewText(text);
        }
    }

    private void StartLiveUpdates()
    {
        if (_liveTickListenerId != 0) return;
        _liveTickListenerId = capi.Event.RegisterGameTickListener(_ =>
        {
            if (IsOpened()) RefreshLiveViews();
        }, 100);
    }

    private void StopLiveUpdates()
    {
        if (_liveTickListenerId == 0) return;
        capi.Event.UnregisterGameTickListener(_liveTickListenerId);
        _liveTickListenerId = 0;
    }

    private void SendSlotPacket(object packet)
    {
        capi.Network.SendPacketClient(packet);
    }

    private void ShowError(string key)
    {
        capi.TriggerIngameError(this, key, SeraphQoLLang.Get(key));
    }

    /// <summary>
    /// El servidor cierra el menú (por ejemplo antes de guardar el mundo). Se cierra en silencio
    /// para no volver a enviar el paquete de cierre.
    /// </summary>
    public void OnServerClose(BloomeryClosePacket packet)
    {
        if (_pos == null || packet.Pos == null || !_pos.Equals(packet.Pos)) return;

        _closingFromServer = true;
        try
        {
            if (IsOpened()) TryClose();
        }
        finally
        {
            _closingFromServer = false;
        }

        _pos = null;
    }

    public override void Dispose()
    {
        StopLiveUpdates();
        _service.Reset();
        base.Dispose();
    }
}
