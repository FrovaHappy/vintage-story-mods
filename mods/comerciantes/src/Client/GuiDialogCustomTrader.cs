using SystemUI;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.GameContent;

namespace Comerciantes;

/// <summary>
/// Ventana unificada de comercio basada en grillas y tarjetas enriquecidas sobre System UI.
/// </summary>
public sealed class GuiDialogCustomTrader : UiDialogBase
{
    private const int BuyOfferCols = 5;
    private const int BuyOfferRows = 5;
    private const int BuyOfferCount = BuyOfferCols * BuyOfferRows;
    private const int WantedSlotCount = 9;
    private const int CartSlotCount = 5;

    private readonly ITraderClientGateway _mod;
    private readonly InventoryGeneric _buyOfferInv;
    private readonly InventoryGeneric _buyCartInv;
    private readonly InventoryGeneric _wantedInv;
    private InventoryGeneric? _sellOfferInv;

    private readonly Dictionary<int, int> _buyCartPacks = new();
    private TraderStateSyncPacket? _state;
    private List<SellSlotValuationEntry> _sellQuotes = [];
    private string _statusMessage = string.Empty;
    private bool _lastStatusError;
    private ItemStack? _gearIconStack;

    public GuiDialogCustomTrader(ICoreClientAPI capi, ITraderClientGateway mod) : base(capi)
    {
        _mod = mod;

        _buyOfferInv = new InventoryGeneric(
            BuyOfferCount,
            "comerciantesbuy",
            "local",
            capi,
            (id, inv) => new DisplayOnlyItemSlot(inv, OnBuyOfferClicked, () => GetBuyOfferTooltip(id), () => IsBuyOfferOutOfStock(id)));

        _buyCartInv = new InventoryGeneric(
            CartSlotCount,
            "comerciantescart",
            "local",
            capi,
            (id, inv) => new DisplayOnlyItemSlot(inv, OnCartSlotClicked, () => GetCartSlotTooltip(id)));

        _wantedInv = new InventoryGeneric(
            WantedSlotCount,
            "comercianteswanted",
            "local",
            capi,
            (id, inv) => new DisplayOnlyItemSlot(inv, null, () => GetWantedTooltip(id)));
    }

    protected override string ComposerKey => "comerciantes_custom_trader";
    protected override string DialogTitle
    {
        get
        {
            if (_state == null) return ComerciantesLang.Get("gui-trade-title-fallback");
            string traderName = string.IsNullOrWhiteSpace(_state.TraderName)
                ? ComerciantesLang.Get("trader-default-name")
                : _state.TraderName;
            return $"{traderName} ({ComerciantesLang.GetArchetypeName(_state.Archetype)})";
        }
    }

    protected override double DialogWidth => 780;
    protected override double DialogHeight => 554;

    private InventoryGeneric EnsureSellInventory()
    {
        if (_sellOfferInv == null)
        {
            string uid = capi.World.Player?.PlayerUID ?? "local";
            _sellOfferInv = new InventoryGeneric(
                ComerciantesModSystem.SellSlotCount,
                ComerciantesModSystem.SellInventoryClass,
                uid,
                capi,
                (_, inv) => new SellOfferItemSlot(inv, GetSellSlotTooltip));
            _sellOfferInv.SlotModified += OnSellOfferSlotModified;
        }
        return _sellOfferInv;
    }

    private ItemStack? GetGearIconStack()
    {
        if (_gearIconStack == null)
        {
            Item? gear = capi.World.GetItem(new AssetLocation("game", "gear-rusty"));
            if (gear != null) _gearIconStack = new ItemStack(gear, 1);
        }
        return _gearIconStack;
    }

    public void UpdateState(TraderStateSyncPacket state, string? statusMessage = null, bool isError = false, bool completed = false)
    {
        if (completed || _state != null && (_state.EntityId != state.EntityId ||
            _state.CurrentTotalDays < _state.NextRefreshTotalDays && state.CurrentTotalDays >= _state.NextRefreshTotalDays))
        {
            _buyCartPacks.Clear();
        }

        _state = state;
        _sellQuotes = state.SellSlotQuotes ?? [];
        if (statusMessage != null)
        {
            _statusMessage = statusMessage;
            _lastStatusError = isError;
        }
        else
        {
            _statusMessage = string.Empty;
            _lastStatusError = false;
        }

        foreach (int slotIdx in _buyCartPacks.Keys.ToList())
        {
            StockOfferEntry? offer = _state.SellingOffers.FirstOrDefault(o => o.SellingSlotIndex == slotIdx);
            if (offer == null || offer.Stock <= 0)
            {
                _buyCartPacks.Remove(slotIdx);
            }
            else if (_buyCartPacks[slotIdx] > offer.Stock)
            {
                _buyCartPacks[slotIdx] = offer.Stock;
            }
        }

        EnsureSellInventory();
        PopulateDisplayGrids();

        if (IsOpened())
        {
            ComposeDialog();
        }
    }

    public void UpdateSellQuotes(long entityId, List<SellSlotValuationEntry> quotes)
    {
        if (_state == null || _state.EntityId != entityId) return;
        CancelReview();
        _sellQuotes = quotes;
        UpdateDynamicSummaries();
    }

    public void SetStatusMessage(string message, bool isError)
    {
        _statusMessage = message;
        _lastStatusError = isError;
        UpdateDynamicSummaries();
    }

    protected override void ComposeContent(GuiComposer composer, ElementBounds contentBounds)
    {
        if (_state == null)
        {
            composer.AddStaticText(ComerciantesLang.Get("gui-trade-loading"), Theme.BodyFont(), ElementBounds.Fixed(0, 0, DialogWidth, 30));
            return;
        }

        double topY = contentBounds.fixedY;
        double leftX = 0;
        double leftCardW = 280;
        double rightX = 290;
        double rightCardW = 490;

        composer.AddPanelCard(leftX, topY, leftCardW, 298, Theme);
        composer.AddStockSlotGridSection(
            ComerciantesLang.Get("gui-trade-section-buy"),
            _buyOfferInv,
            _ => { },
            BuyOfferCols,
            BuyOfferRows,
            leftX + 10,
            topY + 8,
            Theme,
            "buyGrid",
            out _,
            leftCardW - 20);

        // Tarjeta 2 (Izq): Carrito (5x1)
        double cartY = topY + 308;
        composer.AddPanelCard(leftX, cartY, leftCardW, 96, Theme);
        composer.AddStockSlotGridSection(
            ComerciantesLang.Get("gui-trade-section-cart"),
            _buyCartInv,
            _ => { },
            CartSlotCount,
            1,
            leftX + 10,
            cartY + 8,
            Theme,
            "cartGrid",
            out _,
            leftCardW - 20);

        // Tarjeta 3 (Der): Necesito (+X% mas) (9x1)
        composer.AddPanelCard(rightX, topY, rightCardW, 96, Theme);
        composer.AddRichTextBlock(
            BuildWantedHeaderRichText(),
            ElementBounds.Fixed(rightX + 10, topY + 8, rightCardW - 20, 22),
            "wantedHeader");
        composer.AddStockSlotGridOnly(
            _wantedInv,
            _ => { },
            WantedSlotCount,
            1,
            rightX + 10,
            topY + 32,
            "wantedGrid");

        // Tarjeta 4 (Der): Que te Compro? (5x1 + resumen compacto de 5 lineas)
        double sellY = topY + 106;
        composer.AddPanelCard(rightX, sellY, rightCardW, 248, Theme);
        composer.AddStockSlotGridSection(
            ComerciantesLang.Get("gui-trade-section-sell"),
            EnsureSellInventory(),
            p => capi.Network.SendPacketClient(p),
            ComerciantesModSystem.SellSlotCount,
            1,
            rightX + 10,
            sellY + 8,
            Theme,
            "sellGrid",
            out _,
            rightCardW - 20);

        composer.AddRichTextBlock(
            BuildSellRichText(),
            ElementBounds.Fixed(rightX + 10, sellY + 92, rightCardW - 20, 148),
            "sellSummary");

        // Pie de ventana en 3 columnas: info izquierda, resumen central, botones derecha
        if (_state.Progress is { } progress)
            composer.AddRichTextBlock(new UiRichTextBuilder(capi, Theme)
                .Muted(TraderUiHelpers.Progress(progress, _state.CurrentTotalDays)).Build(),
                ElementBounds.Fixed(rightX + 10, topY + 362, rightCardW - 20, 48), "progress");
        double footerY = topY + 416;

        composer.AddRichTextBlock(
            BuildHeaderRichText(),
            ElementBounds.Fixed(4, footerY + 8, 236, 88),
            "headerInfo");

        composer.AddPanelCard(248, footerY, 284, 100, Theme);
        composer.AddRichTextBlock(
            BuildBalanceRichText(),
            ElementBounds.Fixed(260, footerY + 8, 260, 84),
            "balanceBar");

        composer.AddIconActionButton(
            ComerciantesLang.Get("gui-trade-btn-directory"),
            new AssetLocation(ComerciantesLang.Domain, "textures/icons/directory.svg"),
            () =>
            {
                _mod.OpenDirectoryFromClient();
                return true;
            },
            ElementBounds.Fixed(548, footerY, 232, 28),
            Theme,
            "btnDirectory");

        composer.AddIconActionButton(
            ComerciantesLang.Get("gui-trade-btn-clear-cart"),
            new AssetLocation(ComerciantesLang.Domain, "textures/icons/clear-cart.svg"),
            () =>
            {
                _buyCartPacks.Clear();
                CancelReview();
                RefreshCartDisplay();
                UpdateDynamicSummaries();
                return true;
            },
            ElementBounds.Fixed(548, footerY + 36, 232, 28),
            Theme,
            "btnClearCart");

        composer.AddIconActionButton(
            ComerciantesLang.Get(_state.OperationId == 0 ? "gui-trade-btn-review" : "gui-trade-btn-trade"),
            new AssetLocation(ComerciantesLang.Domain, "textures/icons/close-deal.svg"),
            OnExecuteTradeClicked,
            ElementBounds.Fixed(548, footerY + 72, 232, 28),
            Theme,
            "btnTrade");

        composer.AddRichTextBlock(
            BuildStatusRichText(),
            ElementBounds.Fixed(4, footerY + 106, DialogWidth - 8, 22),
            "statusMsg");
    }

    private long _calendarListener;
    private double _lastRefreshRequest;

    public void RefreshCalendar(TraderStateSyncPacket state)
    {
        if (!IsOpened() || _state == null || _state.OperationId != 0 ||
            _state.EntityId != state.EntityId || state.CurrentTotalDays < _state.CurrentTotalDays) return;
        UpdateState(state);
    }

    public override void OnGuiOpened()
    {
        capi.World.Player.InventoryManager.OpenInventory(EnsureSellInventory());
        base.OnGuiOpened();
        _lastRefreshRequest = double.NegativeInfinity;
        _calendarListener = capi.Event.RegisterGameTickListener(_ =>
        {
            double day = capi.World.Calendar.TotalDays;
            if (_state == null || !_state.NeedsRefresh(day) || day - _lastRefreshRequest < .005) return;
            _lastRefreshRequest = day;
            _mod.RequestSellQuotes(_state.EntityId, true);
        }, 1000);
    }

    public override void OnGuiClosed()
    {
        capi.Event.UnregisterGameTickListener(_calendarListener);
        _buyCartPacks.Clear();
        if (_sellOfferInv != null)
        {
            capi.World.Player.InventoryManager.CloseInventory(_sellOfferInv);
        }

        long traderId = _state?.EntityId ?? 0;
        if (traderId > 0)
        {
            if (capi.World.GetEntityById(traderId) is EntityTradingHumanoid trader)
            {
                TraderEntityInterop.ClearInteractingPlayer(trader, null);
            }
            capi.Network.SendEntityPacket(traderId, 1212);
        }

        _mod.SendCloseTradeSession(traderId);
        base.OnGuiClosed();
    }

    private void OnSellOfferSlotModified(int _)
    {
        if (_state == null) return;
        CancelReview();
        _mod.RequestSellQuotes(_state.EntityId);
    }

    private void CancelReview()
    {
        if (_state == null || _state.OperationId == 0) return;
        _state.OperationId = 0;
        _statusMessage = "";
        if (IsOpened()) ComposeDialog();
    }

    private bool OnExecuteTradeClicked()
    {
        if (_state == null) return true;
        if (_state.Protocol != TradeReview.Protocol)
        {
            SetStatusMessage(ComerciantesLang.Get("msg-protocol"), true);
            return true;
        }

        List<BuyCartLine> lines = _buyCartPacks
            .Where(kv => kv.Value > 0)
            .Select(kv => new BuyCartLine { SellingSlotIndex = kv.Key, PackCount = kv.Value })
            .ToList();

        _mod.SendTradeRequest(new TradeRequestPacket
        {
            EntityId = _state.EntityId,
            Protocol = TradeReview.Protocol,
            OperationId = _state.OperationId,
            Revision = _state.Revision,
            BuyCart = lines
        });
        return true;
    }

    private void OnBuyOfferClicked(int slotIndex, EnumMouseButton button)
    {
        if (_state == null) return;
        StockOfferEntry? offer = _state.SellingOffers.ElementAtOrDefault(slotIndex);
        if (offer == null || offer.Stock <= 0) return;

        int key = offer.SellingSlotIndex;
        int current = _buyCartPacks.TryGetValue(key, out int existing) ? existing : 0;

        if (button == EnumMouseButton.Right)
        {
            if (current > 1) _buyCartPacks[key] = current - 1;
            else _buyCartPacks.Remove(key);
        }
        else
        {
            if (_buyCartPacks.Count >= CartSlotCount && !_buyCartPacks.ContainsKey(key))
            {
                _statusMessage = ComerciantesLang.Get("gui-trade-cart-limit", CartSlotCount);
                _lastStatusError = true;
                UpdateDynamicSummaries();
                return;
            }
            if (current < offer.Stock)
            {
                _buyCartPacks[key] = current + 1;
            }
        }

        CancelReview();
        RefreshCartDisplay();
        UpdateDynamicSummaries();
    }

    private void OnCartSlotClicked(int cartSlotIndex, EnumMouseButton button)
    {
        List<int> keys = _buyCartPacks.Keys.ToList();
        if (cartSlotIndex < 0 || cartSlotIndex >= keys.Count) return;

        int offerKey = keys[cartSlotIndex];
        if (button == EnumMouseButton.Right)
        {
            _buyCartPacks.Remove(offerKey);
        }
        else if (_buyCartPacks[offerKey] > 1)
        {
            _buyCartPacks[offerKey]--;
        }
        else
        {
            _buyCartPacks.Remove(offerKey);
        }

        CancelReview();
        RefreshCartDisplay();
        UpdateDynamicSummaries();
    }

    private void PopulateDisplayGrids()
    {
        EntityTradingHumanoid? liveTrader = _state != null
            ? capi.World.GetEntityById(_state.EntityId) as EntityTradingHumanoid
            : null;

        for (int i = 0; i < _buyOfferInv.Count; i++)
        {
            StockOfferEntry? offer = _state?.SellingOffers.ElementAtOrDefault(i);
            ItemStack? liveStack = offer != null && liveTrader?.Inventory?.SellingSlots != null
                && offer.SellingSlotIndex >= 0 && offer.SellingSlotIndex < liveTrader.Inventory.SellingSlots.Length
                ? liveTrader.Inventory.SellingSlots[offer.SellingSlotIndex]?.Itemstack?.Clone()
                : null;

            _buyOfferInv[i].Itemstack = liveStack ?? (offer != null ? TraderUiHelpers.ResolveStack(capi.World, offer.StackBytes, offer.ItemCode, offer.StackSize) : null);
            _buyOfferInv[i].MarkDirty();
        }

        for (int i = 0; i < _wantedInv.Count; i++)
        {
            WantedItemEntry? wanted = _state?.WantedItems.ElementAtOrDefault(i);
            _wantedInv[i].Itemstack = wanted != null ? TraderUiHelpers.ResolveStack(capi.World, wanted.StackBytes, wanted.ItemCode, Math.Max(1, wanted.MinLotSize)) : null;
            _wantedInv[i].MarkDirty();
        }

        RefreshCartDisplay();
    }

    private void RefreshCartDisplay()
    {
        List<KeyValuePair<int, int>> entries = _buyCartPacks.Where(kv => kv.Value > 0).ToList();
        for (int i = 0; i < _buyCartInv.Count; i++)
        {
            if (i < entries.Count && _state != null)
            {
                StockOfferEntry? offer = _state.SellingOffers.FirstOrDefault(o => o.SellingSlotIndex == entries[i].Key);
                _buyCartInv[i].Itemstack = offer != null
                    ? TraderUiHelpers.ResolveStack(capi.World, offer.StackBytes, offer.ItemCode, offer.StackSize * entries[i].Value)
                    : null;
            }
            else
            {
                _buyCartInv[i].Itemstack = null;
            }
            _buyCartInv[i].MarkDirty();
        }
    }

    private void UpdateDynamicSummaries()
    {
        if (SingleComposer == null) return;
        SingleComposer.UpdateRichTextBlock("sellSummary", BuildSellRichText());
        SingleComposer.UpdateRichTextBlock("balanceBar", BuildBalanceRichText());
        SingleComposer.UpdateRichTextBlock("statusMsg", BuildStatusRichText());
    }

    private long ComputeBuyTotal()
    {
        if (_state == null) return 0;
        long total = 0;
        foreach ((int slotIdx, int packs) in _buyCartPacks)
        {
            StockOfferEntry? offer = _state.SellingOffers.FirstOrDefault(o => o.SellingSlotIndex == slotIdx);
            if (offer != null) total += offer.Subtotal(packs, _state.OperationId > 0);
        }
        return total;
    }

    private long ComputeSellTotal() =>
        _sellQuotes.Where(q => q.IsTradeable && q.ConsumedUnits > 0).Sum(q => (long)q.TotalPayoutGears);

    private RichTextComponentBase[] BuildWantedHeaderRichText()
    {
        var header = new UiRichTextBuilder(capi, Theme)
            .Text(ComerciantesLang.Get("gui-trade-section-wanted-prefix"), Theme.TitleFont());
        if (_state is { TraderRewardBonusPct: > 0 })
            header.Positive(ComerciantesLang.Get("gui-trade-section-wanted-bonus", $"{_state.TraderRewardBonusPct:0}"), detail: false, bold: false);
        return header.Build();
    }

    private RichTextComponentBase[] BuildHeaderRichText()
    {
        double daysLeft = _state != null ? Math.Max(0, _state.NextRefreshTotalDays - _state.CurrentTotalDays) : 0;
        string mode = ComerciantesLang.GetEconomyModeName(_state?.EconomyModeCode);
        return new UiRichTextBuilder(capi, Theme)
            .Text(ComerciantesLang.Get("gui-trade-header-funds"), Theme.BodyFont())
            .Bold($"{_state?.TraderMoney ?? 0} ", detail: false)
            .ItemIcon(GetGearIconStack(), 18, 2)
            .NewLine()
            .Text(ComerciantesLang.Get("gui-trade-header-rotation"), Theme.BodyFont())
            .Bold(TraderUiHelpers.FormatRotationRemaining(daysLeft), detail: false)
            .NewLine()
            .Text(ComerciantesLang.Get("gui-trade-header-mode"), Theme.BodyFont())
            .Bold(mode, detail: false)
            .Build();
    }

    private RichTextComponentBase[] BuildSellRichText()
    {
        var rb = new UiRichTextBuilder(capi, Theme);
        if (_sellQuotes.Count == 0)
        {
            return rb.Muted(ComerciantesLang.Get("gui-trade-sell-empty", ComerciantesModSystem.SellSlotCount)).Build();
        }

        ItemStack? gear = GetGearIconStack();
        bool first = true;
        foreach (SellSlotValuationEntry q in _sellQuotes.Take(5))
        {
            if (!first) rb.NewLine();
            first = false;

            string itemName = _sellOfferInv != null && q.SellSlotIndex >= 0 && q.SellSlotIndex < _sellOfferInv.Count
                ? (_sellOfferInv[q.SellSlotIndex]?.Itemstack?.GetName() ?? q.DisplayName)
                : q.DisplayName;

            if (!q.IsTradeable)
            {
                rb.Bold("0 ").ItemIcon(gear, 16, 4).Text($"• {itemName} ")
                    .Negative(TraderUiHelpers.Reason(q), detail: true, bold: false);
                if (q.NextSaleDays > 0)
                    rb.Muted(" ~" + TraderUiHelpers.FormatRotationRemaining(q.NextSaleDays));
                continue;
            }

            int lotSize = Math.Max(1, q.CurrentLotSize);
            if (q.ConsumedUnits <= 0)
            {
                int missing = Math.Max(1, lotSize - q.GroupQuantity);
                rb.Bold("0 ").ItemIcon(gear, 16, 4).Text($"• {itemName} ")
                    .Warning(ComerciantesLang.Get("gui-trade-sell-missing", missing), detail: true, bold: false)
                    .Muted(ComerciantesLang.Get("gui-trade-sell-lot-rate", lotSize, q.LotGearPayout));
                continue;
            }

            rb.Bold(q.TotalPayoutGears == 0 ? "↳ " : $"{q.TotalPayoutGears} ").ItemIcon(gear, 16, 4).Text($"• {itemName} ");

            if (lotSize > 1 && q.ConsumedLots > 0 && q.ConsumedUnits == lotSize * q.ConsumedLots)
            {
                rb.Bold($"{lotSize}×{q.ConsumedLots} ");
            }
            else if (q.ConsumedUnits > 1)
            {
                rb.Bold($"×{q.ConsumedUnits} ");
            }

            if (q.QuantityInSlot > q.ConsumedUnits)
                rb.Warning($"({q.QuantityInSlot - q.ConsumedUnits} ↩) ");
            if (Math.Abs(q.DeltaPct) <= 0.5)
            {
                rb.Muted("0%");
            }
            else
            {
                rb.Text(SystemUITheme.FormatTrend(q.DeltaPct, spaced: true, includeNeutralPct: false), Theme.TrendFont(q.DeltaPct));
            }
        }
        return rb.Build();
    }

    private RichTextComponentBase[] BuildBalanceRichText()
    {
        long buy = ComputeBuyTotal();
        long sell = ComputeSellTotal();
        bool reviewed = _state is { OperationId: > 0 };
        long net = reviewed ? _state!.PlayerDelta : sell - buy;
        ItemStack? gear = GetGearIconStack();

        var rb = new UiRichTextBuilder(capi, Theme)
            .Text(ComerciantesLang.Get("gui-trade-balance-sell"), Theme.BodyFont())
            .Positive($"+{sell} ", detail: false)
            .ItemIcon(gear, 18, 2)
            .NewLine()
            .Text(ComerciantesLang.Get("gui-trade-balance-buy"), Theme.BodyFont());

        if (buy > 0) rb.Warning($"-{buy} ", detail: false);
        else rb.Muted("0 ", detail: false);

        rb.ItemIcon(gear, 18, 2)
            .NewLine()
            .Muted(reviewed ? ComerciantesLang.Get("gui-trade-freight", _state!.TransportFee) : ComerciantesLang.Get("gui-trade-estimate"))
            .NewLine()
            .Text(ComerciantesLang.Get("gui-trade-balance-net"), Theme.TitleFont());

        if (net >= 0) rb.Positive($"+{net} ", detail: false);
        else rb.Negative($"{net} ", detail: false);

        rb.ItemIcon(gear, 20, 2);
        return rb.Build();
    }

    private RichTextComponentBase[] BuildStatusRichText()
    {
        var rb = new UiRichTextBuilder(capi, Theme);
        if (string.IsNullOrEmpty(_statusMessage)) return rb.Build();
        return (_lastStatusError ? rb.Negative(_statusMessage) : rb.Positive(_statusMessage)).Build();
    }

    private string GetSellSlotTooltip(int slotIndex)
    {
        SellSlotValuationEntry? q = _sellQuotes.FirstOrDefault(x => x.SellSlotIndex == slotIndex);
        if (q == null) return string.Empty;

        var capLines = new List<string>(2);
        if (q.MaxUnits > 0)
        {
            capLines.Add(ComerciantesLang.Get("tooltip-sell-units", q.SaturationUnits, q.MaxUnits));
        }
        if (q.VolumeCapGev > 0)
        {
            capLines.Add(ComerciantesLang.Get(
                "tooltip-sell-gew",
                $"{q.SaturationVolumeGev:0.#}",
                $"{q.VolumeCapGev:0.#}",
                $"{q.CapWindowDays:0.#}"));
        }

        if (q.ConsumedUnits > 0)
            capLines.Insert(0, ComerciantesLang.Get("tooltip-sell-payout", q.TotalPayoutGears, q.ConsumedUnits, q.QuantityInSlot));
        if (q.Reason == "lot")
            capLines.Add(ComerciantesLang.Get("tooltip-sell-missing", Math.Max(1, q.MinLotSize - q.GroupQuantity), q.LotGearPayout));
        else if (q.IsUnitCapped || q.IsVolumeCapped) capLines.Add(ComerciantesLang.Get("tooltip-sell-cap-reached"));
        else if (q.IsOverstocked || q.Reason == "unknown")
            capLines.Add(ComerciantesLang.Get(q.IsOverstocked ? "tooltip-sell-overstocked" : "tooltip-sell-untradeable"));
        else if (q.Reason.Length > 0) capLines.Add(TraderUiHelpers.Reason(q));
        if (q.EquilibriumDays > 0)
            capLines.Add(ComerciantesLang.Get("market-equilibrium", TraderUiHelpers.FormatRotationRemaining(q.EquilibriumDays)));
        if (q.NextSaleDays > 0)
            capLines.Add(ComerciantesLang.Get("market-next", TraderUiHelpers.FormatRotationRemaining(q.NextSaleDays)));
        if (q.NextSaleDays < 0) capLines.Add(ComerciantesLang.Get("market-external"));
        if (q.EventDays > 0) capLines.Add(ComerciantesLang.Get("market-event", TraderUiHelpers.FormatRotationRemaining(q.EventDays)));
        if (q.Source.Length > 0)
            capLines.Add(ComerciantesLang.Get("market-base", $"{q.BaseValue:0.####}", ComerciantesLang.Get("market-" + q.Source),
                ComerciantesLang.Get("market-" + q.Confidence), $"{q.AffinityMod:0.##}", $"{q.DemandMod:0.##}", $"{q.SaturationMod:0.##}"));
        if (q.Rule.Length > 0) capLines.Add($"{q.Rule} → {q.SaturationKey}");
        return string.Join('\n', capLines) + TraderUiHelpers.Credit(q.Credit);
    }

    private bool IsBuyOfferOutOfStock(int index)
    {
        StockOfferEntry? offer = _state?.SellingOffers.ElementAtOrDefault(index);
        return offer != null && offer.Stock <= 0;
    }

    private string GetBuyOfferTooltip(int index)
    {
        StockOfferEntry? offer = _state?.SellingOffers.ElementAtOrDefault(index);
        return offer != null
            ? TraderUiHelpers.FormatOfferTooltip(offer, "tooltip-buy-price", "tooltip-buy-stock", "tooltip-buy-out-of-stock")
            : string.Empty;
    }

    private string GetCartSlotTooltip(int index)
    {
        List<KeyValuePair<int, int>> entries = _buyCartPacks.Where(kv => kv.Value > 0).ToList();
        if (index < 0 || index >= entries.Count || _state == null) return string.Empty;
        StockOfferEntry? offer = _state.SellingOffers.FirstOrDefault(o => o.SellingSlotIndex == entries[index].Key);
        if (offer == null) return string.Empty;
        return ComerciantesLang.Get("tooltip-cart-slot", entries[index].Value,
            offer.Subtotal(entries[index].Value, _state.OperationId > 0)) + TraderUiHelpers.Credit(offer.Credit);
    }

    private string GetWantedTooltip(int index)
    {
        WantedItemEntry? wanted = _state?.WantedItems.ElementAtOrDefault(index);
        return wanted != null ? TraderUiHelpers.FormatWantedTooltip(wanted, "tooltip-wanted-trade") : string.Empty;
    }
}
