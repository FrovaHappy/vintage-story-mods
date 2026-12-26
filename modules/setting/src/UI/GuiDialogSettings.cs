using System.Globalization;
using Cairo;
using Newtonsoft.Json.Linq;
using SystemUI;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;

namespace Modules.Setting;

/// <summary>
/// Vanilla-styled settings dialog built on SystemUI (<see cref="UiDialogBase"/>):
/// mod cards home screen, grouped sidebar acting as an anchor index, one continuous
/// scrollable panel containing every tab/subtab/section (sidebar = quick-jump),
/// and schema-driven controls operating on a draft of the effective settings layer.
/// </summary>
public sealed partial class GuiDialogSettings : UiDialogBase
{
    private const double SidebarWidth = 280;
    private const double SidebarGap = 12;
    private const double ScrollbarWidth = 18;
    private const double ScrollbarGap = 6;
    private const double HeaderHeight = 72;
    private const double FooterHeight = 70;

    private const double SidebarPadding = 8;
    private const double SidebarScrollbarWidth = 12;
    private const double SidebarScrollbarGap = 4;

    private const int FloatSliderSteps = 1000;

    private const double SettingLabelWidth = 254;
    private static readonly double[] PendingGold = [0.94, 0.65, 0.06, 1];
    private static readonly Vec4f ActiveIconTint = new(0xd9 / 255f, 0xa3 / 255f, 0x5c / 255f, 1f);
    private static Vec4f IconTint(double[] color) =>
        new((float)color[0], (float)color[1], (float)color[2], (float)color[3]);

    private readonly SettingModuleRuntime _system;
    private string _selectedTabId = string.Empty;
    private string _selectedSubTabId = string.Empty;
    private SettingsDraft? _draft;
    private enum DiscardTarget { Stay, Home, Close }
    private DiscardTarget? _discard;
    private GlobalActionPreview? _globalAction;
    private readonly List<Action> _updateState = [];
    private bool _composing;
    private bool _forceClose;
    private string? _statusKey;

    private ElementBounds? _clipBounds;
    private ElementBounds? _scrollContainerBounds;
    private double _totalContentHeight;
    private double _viewportHeight;
    private float _scrollPos;
    private string? _pendingScrollToId;
    private readonly Dictionary<string, double> _subTabScrollY = new(StringComparer.OrdinalIgnoreCase);

    private ElementBounds? _sidebarClipBounds;
    private ElementBounds? _sidebarContainerBounds;
    private double _sidebarTotalContentHeight;
    private double _sidebarViewportHeight;
    private float _sidebarScrollPos;
    private readonly List<string> _disabledControlKeys = [];
    private readonly List<HoverTarget> _hoverTargets = [];
    private readonly Dictionary<string, SettingSliderElement> _sliders = new(StringComparer.OrdinalIgnoreCase);
    private bool _syncingControl;
    private string? _activeTooltipText;

    public string SelectedModId { get; private set; } = string.Empty;

    public GuiDialogSettings(ICoreClientAPI capi, SettingModuleRuntime system)
        : base(capi)
    {
        _system = system;
        _preferences = LoadLocal<SettingPreferences>("seraph-settings-ui.json");
    }

    protected override string ComposerKey => "seraphsettinglib_settings";
    protected override string DialogTitle => Text("dialog-title");
    protected override double DialogWidth => 960;
    protected override double DialogHeight => 580;
    public override bool ShouldReceiveMouseEvents() => _grid == null && _json == null && base.ShouldReceiveMouseEvents();
    public override bool ShouldReceiveKeyboardEvents() => _grid == null && _json == null && base.ShouldReceiveKeyboardEvents();

    public void Open()
    {
#if SERAPH_INSTRUMENTATION
        var diagnostics = Modules.Diagnostics.Probe.For(capi, "setting.client");
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int duplicates = 0;
        foreach (var provider in _system.Manager.Providers)
            if (!ids.Add(provider.ModId)) duplicates++;
        diagnostics.Count("providers", ids.Count);
        diagnostics.Count("duplicates", duplicates);
        using var timing = diagnostics.Time("open.ms");
#endif
        TryOpen();
    }

    public void Close()
    {
        _forceClose = true;
        TryClose();
        _forceClose = false;
    }

    public void PrepareToOpen()
    {
        _transfer = null;
        _json?.Dismiss();
        _review = false;
        ResetSearch();
        _grid?.TryClose();
        SelectedModId = string.Empty;
        _selectedTabId = string.Empty;
        _selectedSubTabId = string.Empty;
        _draft = null;
        _discard = null;
        _globalAction = null;
        _statusKey = null;
        _scrollPos = 0f;
        _sidebarScrollPos = 0f;
        _pendingScrollToId = null;
        _subTabScrollY.Clear();
    }

    public void RefreshFromExternal()
    {
        if (!IsOpened()) return;
        _indexes.Clear();
        if (!string.IsNullOrEmpty(SelectedModId))
        {
            SettingsWorkspace? workspace = _system.GetWorkspace(SelectedModId);
            if (workspace == null)
            {
                _transfer = null;
                SelectedModId = string.Empty;
                _draft = null;
                ResetSearch();
                _grid?.TryClose();
            }
            else
            {
                _draft ??= workspace.CreateDraft();
                _statusKey = _draft.Conflicts.Count > 0 ? "conflict" : _system.Status(SelectedModId);
            }
        }
        RefreshView();
    }

    public override bool TryClose()
    {
        if (!_forceClose && _transfer != null) { BackFromTransfer(); RefreshView(); return false; }
        if (!_forceClose && _review) { EndReview(); return false; }
        if (_json != null)
        {
            if (_forceClose) _json.Dismiss();
            else { _json.TryClose(); return false; }
        }
        if (!_forceClose && _grid != null)
        {
            _grid.TryClose();
            return false;
        }
        if (!_forceClose && (_discard != null || _globalAction != null))
        {
            CancelModal();
            return false;
        }
        if (!_forceClose && _searching)
        {
            ClearSearch();
            return false;
        }
        if (!_forceClose && _draft is { IsDirty: true })
        {
            _discard = DiscardTarget.Close;
            RefreshView();
            return false;
        }
        return base.TryClose();
    }

    public override void OnGuiClosed()
    {
#if SERAPH_INSTRUMENTATION
        using var timing = Modules.Diagnostics.Probe.For(capi, "setting.client").Time("close.ms");
#endif
        base.OnGuiClosed();
        DiscardAndReturnHome();
    }

    protected override void ComposeContent(GuiComposer composer, ElementBounds contentBounds)
    {
        _composing = true;
        _updateState.Clear();
        _clipBounds = null;
        _scrollContainerBounds = null;
        _sidebarClipBounds = null;
        _sidebarContainerBounds = null;
        _subTabScrollY.Clear();
        _disabledControlKeys.Clear();
        _hoverTargets.Clear();
        _help.Clear();
        _draft?.FinishEdit();
        _sliders.Clear();
        _activeTooltipText = null;

        double topY = contentBounds.fixedY;

        _catalogs.Clear();
        if (_globalAction != null)
        {
            ComposeGlobalModal(composer, _globalAction, topY);
            return;
        }
        if (_discard != null)
        {
            ComposeDiscardModal(composer, topY);
            return;
        }

        var workspace = string.IsNullOrEmpty(SelectedModId) ? null : _system.GetWorkspace(SelectedModId);
        if (workspace == null)
        {
            SelectedModId = string.Empty;
            _draft = null;
            ComposeHome(composer, topY);
        }
        else if (_transfer != null && _draft != null)
        {
            ComposeTransfer(composer, topY, _transfer);
            return;
        }
        else if (_review && _draft != null)
        {
            ComposeReview(composer, topY);
            return;
        }
        else ComposeSettings(composer, workspace, topY);
        ComposePreferences(composer, topY + 36);
        ComposeSearchBar(composer, topY);
    }

    protected override void OnComposed(GuiComposer composer)
    {
        _composing = false;
        foreach (string key in _disabledControlKeys)
        {
            if (composer.GetElement(key) is GuiElementControl control) control.Enabled = false;
        }

        GuiElementHoverText? tooltip = composer.GetHoverText("sharedTooltip");
        if (tooltip != null)
        {
            tooltip.SetAutoDisplay(false);
            tooltip.SetVisible(false);
        }

        GuiElementScrollbar? scrollbar = composer.GetScrollbar("settingsScrollbar");
        if (scrollbar != null)
        {
            // Preserve the intended offset: SetHeights triggers the callback with the
            // fresh scrollbar's handle position (0), and vanilla SetScrollbarPosition(int)
            // expects a handle pixel offset and fires the callback with 0f. So apply the
            // content offset through CurrentYPosition (which converts using the factor).
            float desiredScroll = _scrollPos;
            string? pendingAnchor = _pendingScrollToId;
            _pendingScrollToId = null;

            scrollbar.SetHeights((float)_viewportHeight, (float)_totalContentHeight);
            double maxScroll = Math.Max(0, _totalContentHeight - _viewportHeight);
            if (!string.IsNullOrEmpty(pendingAnchor) &&
                _subTabScrollY.TryGetValue(pendingAnchor, out double targetY))
            {
                desiredScroll = (float)Math.Clamp(targetY, 0, maxScroll);
            }
            else
            {
                desiredScroll = (float)Math.Clamp(desiredScroll, 0, maxScroll);
            }

            _scrollPos = desiredScroll;
            scrollbar.CurrentYPosition = desiredScroll;
            OnScrollbarValueChanged(desiredScroll);
        }

        GuiElementScrollbar? sidebarScrollbar = composer.GetScrollbar("sidebarScrollbar");
        if (sidebarScrollbar != null)
        {
            float desiredSidebarScroll = _sidebarScrollPos;
            sidebarScrollbar.SetHeights((float)_sidebarViewportHeight, (float)_sidebarTotalContentHeight);
            double maxScroll = Math.Max(0, _sidebarTotalContentHeight - _sidebarViewportHeight);
            desiredSidebarScroll = (float)Math.Clamp(desiredSidebarScroll, 0, maxScroll);
            _sidebarScrollPos = desiredSidebarScroll;
            sidebarScrollbar.CurrentYPosition = desiredSidebarScroll;
            OnSidebarScrollbarValueChanged(desiredSidebarScroll);
        }
        FocusSearch(composer);
    }

    public override void OnMouseMove(MouseEvent args)
    {
        if (_searching && _popup != null)
        {
            _popup.Hover(args.X, args.Y);
            if (!_popup.OverInput(args.X, args.Y))
            {
                args.Handled = true;
                return;
            }
        }
        base.OnMouseMove(args);
        UpdateHoverTooltip(args.X, args.Y);
    }

    public override void OnMouseWheel(MouseWheelEventArgs args)
    {
        if (_transfer != null) { args.SetHandled(true); return; }
        if (_review)
        {
            ReviewPage(args.delta < 0 ? 1 : -1);
            args.SetHandled(true);
            return;
        }
        if (_searching)
        {
            MoveResult(args.delta < 0 ? 1 : -1);
            args.SetHandled(true);
            return;
        }
        base.OnMouseWheel(args);
        if (args.IsHandled) return;

        int mouseX = capi.Input.MouseX;
        int mouseY = capi.Input.MouseY;
        if (_sidebarClipBounds != null && _sidebarClipBounds.PointInside(mouseX, mouseY))
        {
            SingleComposer?.GetScrollbar("sidebarScrollbar")?.OnMouseWheel(capi, args);
        }
        else if (_clipBounds != null && _clipBounds.PointInside(mouseX, mouseY))
        {
            SingleComposer?.GetScrollbar("settingsScrollbar")?.OnMouseWheel(capi, args);
        }
        UpdateHoverTooltip(mouseX, mouseY);
    }

    private void UpdateHoverTooltip(int mouseX, int mouseY)
    {
        GuiElementHoverText? tooltip = SingleComposer?.GetHoverText("sharedTooltip");
        if (tooltip == null) return;

        string? matched = HoverAt(mouseX, mouseY)?.Text;
        if (string.IsNullOrWhiteSpace(matched))
        {
            if (_activeTooltipText != null)
            {
                _activeTooltipText = null;
                tooltip.SetVisible(false);
            }
            return;
        }

        if (!string.Equals(_activeTooltipText, matched, StringComparison.Ordinal))
        {
            _activeTooltipText = matched;
            tooltip.SetNewText(matched);
        }
        tooltip.SetFollowMouse(true);
        tooltip.SetVisible(true);
    }

    private HoverTarget? HoverAt(int mouseX, int mouseY)
    {
        for (int i = _hoverTargets.Count - 1; i >= 0; i--)
        {
            HoverTarget target = _hoverTargets[i];
            if (target.ClipBounds != null && !SettingHelp.Contains(target.ClipBounds, mouseX, mouseY))
            {
                continue;
            }
            if (SettingHelp.Contains(target.Bounds, mouseX, mouseY))
            {
                return target;
            }
        }

        return null;
    }

    private void OnScrollbarValueChanged(float value)
    {
        _scrollPos = value;
        if (_scrollContainerBounds != null)
        {
            _scrollContainerBounds.fixedY = -value;
            _scrollContainerBounds.CalcWorldBounds();
        }
    }

    private void OnSidebarScrollbarValueChanged(float value)
    {
        _sidebarScrollPos = value;
        if (_sidebarContainerBounds != null)
        {
            _sidebarContainerBounds.fixedY = -value;
            _sidebarContainerBounds.CalcWorldBounds();
        }
    }

    // ---- Discard Confirmation ----

    private bool CancelModal()
    {
        _discard = null;
        _globalAction = null;
        RefreshView();
        return true;
    }

    private void ComposeGlobalModal(GuiComposer composer, GlobalActionPreview preview, double topY)
    {
        var descriptor = preview.Descriptor;
        string id = descriptor.EffectiveId;
        double x = (DialogWidth - 760) / 2;
        var global = Preview(descriptor, preview.Global);
        var value = Preview(descriptor, preview.Value);
        RichTextComponentBase[] Message() => new UiRichTextBuilder(capi, Theme)
            .Localized("seraphsettinglib:global-info", Theme.BodyFont(), global, value).Build();
        double height = MeasureRichTextHeight(Message(), 720) + 140;
        double y = topY + (DialogHeight - height) / 2;
        double buttonY = y + height - 52;
        composer.AddPanelCard(x, y, 760, height, Theme);
        composer.AddStaticText(GetLabel(descriptor), Theme.HighlightFont(detail: false, bold: true),
            ElementBounds.Fixed(x + 20, y + 16, 720, 46));
        composer.AddRichTextBlock(Message(),
            ElementBounds.Fixed(x + 20, y + 66, 720, height - 130), "globalInfo");
        composer.AddActionButton(Text("inherit"), () =>
        {
            _statusKey = _draft!.InheritGlobal(id) ? null : "invalid";
            return CancelModal();
        }, ElementBounds.Fixed(x + 20, buttonY, 260, 30), "inheritBtn");
        composer.AddActionButton(Text("promote"), () =>
        {
            try
            {
                _statusKey = _draft!.PromoteToGlobal(id) ? _system.Status(SelectedModId) ?? "saved" : "failed";
            }
            catch (Exception ex)
            {
                SettingLog.Write("Settings", $"Global promotion failed: {ex.Message}");
                _statusKey = "failed";
            }
            return CancelModal();
        }, ElementBounds.Fixed(x + 290, buttonY, 270, 30), "promoteBtn");
        composer.AddActionButton(Text("cancel"), CancelModal,
            ElementBounds.Fixed(x + 570, buttonY, 170, 30), "globalCancelBtn");
    }

    private void ComposeDiscardModal(GuiComposer composer, double topY)
    {
        const double modalW = 440;
        const double modalH = 176;
        const double inset = 20;
        const double buttonWidth = 184;
        const double buttonHeight = 30;
        const double buttonY = modalH - buttonHeight - 24;
        const double textWidth = modalW - 2 * inset;
        double mx = (DialogWidth - modalW) / 2.0;
        double my = topY + (DialogHeight - modalH) / 2.0;

        composer.AddPanelCard(mx, my, modalW, modalH, Theme);
        composer.AddStaticText(
            Text("discard-title"),
            Theme.HighlightFont(detail: false, bold: true),
            ElementBounds.Fixed(mx + inset, my + 18, textWidth, 26));
        composer.AddStaticText(
            Text("discard-text"),
            Theme.BodyFont(),
            ElementBounds.Fixed(mx + inset, my + 52, textWidth, 50));

        composer.AddActionButton(
            Text("discard-confirm"),
            () =>
            {
                var target = _discard;
                _discard = null;
                if (target == DiscardTarget.Stay)
                {
                    _draft = _draft!.Workspace.CreateDraft();
                    _statusKey = null;
                }
                else DiscardAndReturnHome();
                if (target == DiscardTarget.Close) TryClose();
                else RefreshView();
                return true;
            },
            ElementBounds.Fixed(mx + inset, my + buttonY, buttonWidth, buttonHeight),
            "discardConfirmBtn");

        composer.AddActionButton(
            Text("cancel"),
            CancelModal,
            ElementBounds.Fixed(mx + modalW - inset - buttonWidth, my + buttonY, buttonWidth, buttonHeight),
            "discardCancelBtn");
    }

    // ---- Home Screen ----

    private void ComposeHome(GuiComposer composer, double topY)
    {
        composer.AddStaticText(
            Text("home-title"),
            Theme.HighlightFont(detail: false, bold: true),
            ElementBounds.Fixed(0, topY + 4, DialogWidth - 520, 26));

        List<SettingsWorkspace> workspaces = CollectWorkspaces();
        if (SettingModuleHub.SelectActiveCandidate(capi.Side.ToString()) is { } host)
        {
            string name = workspaces.FirstOrDefault(w => w.ModId == host.ModId)?.DisplayName ?? host.ModId;
            composer.AddStaticText(Text("home-host", host.ModuleVersion, name, host.ModVersion),
                Theme.MutedFont(detail: false), ElementBounds.Fixed(0, topY + DialogHeight - 30, DialogWidth, 26));
        }
        if (workspaces.Count == 0)
        {
            composer.AddPanelCard(0, topY + 76, DialogWidth, 76, Theme);
            composer.AddStaticText(
                Text("empty"),
                Theme.MutedFont(detail: false),
                ElementBounds.Fixed(16, topY + 96, DialogWidth - 32, 26));
            return;
        }

        const double cardW = 260;
        const double gap = 24;
        int perRow = Math.Max(1, (int)Math.Floor((DialogWidth + gap) / (cardW + gap)));
        int rows = (workspaces.Count + perRow - 1) / perRow;
        double cardH = Math.Min(246, (DialogHeight - 120 - gap * (rows - 1)) / rows);
        double logoSize = Math.Max(0, cardH - 88);
        double startY = topY + 80;

        for (int i = 0; i < workspaces.Count; i++)
        {
            int row = i / perRow;
            int col = i % perRow;
            int countInRow = Math.Min(perRow, workspaces.Count - row * perRow);
            double rowW = countInRow * cardW + (countInRow - 1) * gap;
            double originX = (DialogWidth - rowW) / 2.0;
            double cx = originX + col * (cardW + gap);
            double cy = startY + row * (cardH + gap);

            SettingsWorkspace ws = workspaces[i];
            composer.AddPanelCard(cx, cy, cardW, cardH, Theme);

            ElementBounds logoBounds = ElementBounds.Fixed(cx + (cardW - logoSize) / 2.0, cy + 16, logoSize, logoSize);
            if (!composer.Composed && logoSize > 0)
            {
                composer.AddInteractiveElement(
                    new SettingLogoElement(capi, ws.LogoAsset, ws.DisplayName, Theme, logoBounds),
                    "logo_" + ws.ModId);
            }

            string capturedModId = ws.ModId;
            composer.AddSmallButton(
                ws.DisplayName,
                () =>
                {
                    OpenMod(capturedModId);
                    return true;
                },
                ElementBounds.Fixed(cx + 16, cy + cardH - 56, cardW - 32, 34),
                EnumButtonStyle.Normal,
                "openCard_" + ws.ModId);
        }
    }

    // ---- Settings Screen ----

    private void ComposeSettings(GuiComposer composer, SettingsWorkspace workspace, double topY)
    {
        _draft ??= workspace.CreateDraft();

        // Top bar: Back + Mod display name
        ElementBounds backBounds = ElementBounds.Fixed(0, topY, 36, 28);
        composer.AddIconButton("left", _ =>
        {
            if (_draft is { IsDirty: true })
            {
                _discard = DiscardTarget.Home;
                RefreshView();
            }
            else
            {
                DiscardAndReturnHome();
                RefreshView();
            }
        }, backBounds, "backBtn");
        _hoverTargets.Add(new HoverTarget(backBounds, Text("back"), null));

        composer.AddStaticText(
            workspace.DisplayName,
            Theme.Font(Theme.AccentColor, detail: false, bold: true),
            ElementBounds.Fixed(46, topY + 3, DialogWidth - 566, 26));

        double bodyY = topY + HeaderHeight;
        double bodyH = Math.Max(200, DialogHeight - HeaderHeight - FooterHeight);
        _viewportHeight = bodyH;

        NormalizeSelection(workspace);
        ComposeSidebar(composer, workspace, bodyY, bodyH);
        ComposeRightPanel(composer, workspace, bodyY, bodyH);
        ComposeFooter(composer, bodyY + bodyH + 10);

        // Single shared hover tooltip outside BeginClip so it never leaks or overlaps.
        composer.AddHoverText(
            string.Empty,
            Theme.DetailFont(),
            390,
            ElementBounds.Fixed(0, 0, 1, 1),
            "sharedTooltip");
    }

    private void NormalizeSelection(SettingsWorkspace workspace)
    {
        SettingRegistry schema = workspace.Schema;
        SettingTab? tab = schema.Tabs
            .OrderBy(t => t.Order)
            .FirstOrDefault(t => string.Equals(t.Id, _selectedTabId, StringComparison.OrdinalIgnoreCase));
        tab ??= schema.Tabs.OrderBy(t => t.Order).FirstOrDefault();
        _selectedTabId = tab?.Id ?? string.Empty;

        SettingSubTab? subTab = tab == null
            ? null
            : schema.SubTabs
                .Where(st => string.Equals(st.TabId, tab.Id, StringComparison.OrdinalIgnoreCase))
                .OrderBy(st => st.Order)
                .FirstOrDefault(st => string.Equals(st.Id, _selectedSubTabId, StringComparison.OrdinalIgnoreCase));
        subTab ??= tab == null
            ? null
            : schema.SubTabs
                .Where(st => string.Equals(st.TabId, tab.Id, StringComparison.OrdinalIgnoreCase))
                .OrderBy(st => st.Order)
                .FirstOrDefault();
        _selectedSubTabId = subTab?.Id ?? string.Empty;
    }

    private void ComposeSidebar(GuiComposer composer, SettingsWorkspace workspace, double bodyY, double bodyH)
    {
        composer.AddPanelCard(0, bodyY, SidebarWidth, bodyH, Theme);

        const double viewportY = 6;
        const double contentX = SidebarPadding;
        const double contentW = 252;
        double viewportH = Math.Max(80, bodyH - 12);
        double sidebarContentHeight = 4;
        var shown = workspace.VisibleDescriptors.Where(Shown).ToList();
        List<SettingTab> tabs = workspace.Schema.Tabs.Where(t => shown.Any(d => d.TabId == t.Id)).OrderBy(t => t.Order).ToList();

        foreach (SettingTab tab in tabs)
        {
            sidebarContentHeight += 24;
            int subCount = workspace.Schema.SubTabs.Count(st =>
                string.Equals(st.TabId, tab.Id, StringComparison.OrdinalIgnoreCase) && shown.Any(d => d.SubTabId == st.Id && d.TabId == tab.Id));
            sidebarContentHeight += subCount * 22 + 4;
        }
        double totalHeight = Math.Max(viewportH, sidebarContentHeight + 8);

        ElementBounds clipBounds = ElementBounds.Fixed(contentX, bodyY + viewportY, contentW, viewportH);
        ElementBounds containerBounds = ElementBounds.Fixed(0, 0, contentW, totalHeight);
        clipBounds.WithChild(containerBounds);
        _sidebarClipBounds = clipBounds;
        _sidebarContainerBounds = containerBounds;
        _sidebarViewportHeight = viewportH;
        _sidebarTotalContentHeight = totalHeight;

        composer.BeginClip(clipBounds);
        composer.BeginChildElements(containerBounds);

        double sy = 4;
        foreach (SettingTab tab in tabs)
        {
            bool tabSelected = string.Equals(tab.Id, _selectedTabId, StringComparison.OrdinalIgnoreCase);
            CairoFont tabFont = tabSelected
                ? Theme.HighlightFont(detail: false, bold: true)
                : Theme.Font(Theme.NeutralColor, detail: false, bold: true);

            string tabLabel = ShortenIndexLabel(ModText(SelectedModId, tab.LabelKey));
            string capturedTabId = tab.Id;
            ElementBounds tabBounds = ElementBounds.Fixed(0, sy, contentW - 36, 22);
            AddCount(composer, contentW - 35, sy, tab.Id);
            composer.AddButton(
                tabLabel,
                () =>
                {
                    SelectTab(workspace, capturedTabId);
                    return true;
                },
                tabBounds,
                tabFont.Clone().WithOrientation(EnumTextOrientation.Left),
                EnumButtonStyle.None,
                "tab_" + tab.Id);
            sy += 24;

            foreach (SettingSubTab subTab in workspace.Schema.SubTabs
                         .Where(st => shown.Any(d => d.SubTabId == st.Id && d.TabId == tab.Id))
                         .Where(st => string.Equals(st.TabId, tab.Id, StringComparison.OrdinalIgnoreCase))
                         .OrderBy(st => st.Order))
            {
                bool selected = string.Equals(subTab.Id, _selectedSubTabId, StringComparison.OrdinalIgnoreCase);
                CairoFont subFont = selected
                    ? Theme.Font(Theme.AccentColor, detail: true, bold: true)
                    : Theme.Font(Theme.NeutralColor, detail: true, bold: false);

                string fullLabel = ModText(SelectedModId, subTab.LabelKey);
                string shortLabel = ShortenIndexLabel(fullLabel);
                string displayLabel = shortLabel.Length > 28 ? shortLabel[..25] + "..." : shortLabel;

                string capturedSubId = subTab.Id;
                ElementBounds btnBounds = ElementBounds.Fixed(10, sy, contentW - 46, 21);
                AddCount(composer, contentW - 35, sy, tab.Id, subTab.Id);
                composer.AddButton(
                    displayLabel,
                    () =>
                    {
                        SelectSubTab(capturedTabId, capturedSubId);
                        return true;
                    },
                    btnBounds,
                    subFont.Clone().WithOrientation(EnumTextOrientation.Left),
                    EnumButtonStyle.None,
                    "subtab_" + tab.Id + "_" + subTab.Id);
                if (displayLabel != fullLabel)
                {
                    _hoverTargets.Add(new HoverTarget(btnBounds, fullLabel, clipBounds));
                }
                sy += 22;
            }

            sy += 4;
        }

        composer.EndChildElements();
        composer.EndClip();

        composer.AddVerticalScrollbar(
            OnSidebarScrollbarValueChanged,
            ElementBounds.Fixed(SidebarWidth - SidebarScrollbarWidth - SidebarScrollbarGap, bodyY + viewportY, SidebarScrollbarWidth, viewportH),
            "sidebarScrollbar");
    }

    private static string ShortenIndexLabel(string label)
    {
        string result = label.Trim();

        // Strip a leading enumeration such as "1. " or "12) ".
        int digits = 0;
        while (digits < result.Length && char.IsDigit(result[digits])) digits++;
        if (digits > 0 && digits < result.Length && (result[digits] == '.' || result[digits] == ')'))
        {
            result = result[(digits + 1)..].TrimStart();
        }

        // Strip parenthetical qualifiers, including nested parentheses.
        var builder = new System.Text.StringBuilder(result.Length);
        int depth = 0;
        foreach (char ch in result)
        {
            if (ch == '(')
            {
                depth++;
                continue;
            }
            if (ch == ')' && depth > 0)
            {
                depth--;
                continue;
            }
            if (depth == 0) builder.Append(ch);
        }

        string cleaned = string.Join(' ', builder.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries)).Trim();
        return cleaned.Length == 0 ? label : cleaned;
    }

    private void SelectTab(SettingsWorkspace workspace, string tabId)
    {
        _selectedTabId = tabId;
        SettingSubTab? subTab = workspace.Schema.SubTabs
            .Where(st => string.Equals(st.TabId, tabId, StringComparison.OrdinalIgnoreCase))
            .OrderBy(st => st.Order)
            .FirstOrDefault();
        _selectedSubTabId = subTab?.Id ?? string.Empty;
        _pendingScrollToId = !string.IsNullOrEmpty(_selectedSubTabId)
            ? _selectedSubTabId
            : "tab:" + tabId;
        RefreshView();
    }

    private void SelectSubTab(string tabId, string subTabId)
    {
        _selectedTabId = tabId;
        _selectedSubTabId = subTabId;
        _pendingScrollToId = subTabId;
        RefreshView();
    }

    private void ComposeRightPanel(GuiComposer composer, SettingsWorkspace workspace, double bodyY, double bodyH)
    {
        double panelX = SidebarWidth + SidebarGap;
        double viewportW = DialogWidth - panelX - ScrollbarGap - ScrollbarWidth;
        double textWidth = viewportW - (workspace.HasWorldOverrides ? 118 : 84);
        var schema = workspace.Schema;

        // Continuous documentation-style flow: every tab, subtab and section shares one
        // scroll container; the sidebar acts as a quick-jump index to the subtab anchors.
        double measureY = 0;
        string? lastTabId = null;
        var layoutBlocks = new List<SectionBlock>();

        foreach ((SettingTab? tab, SettingSubTab? subTab, string tabId, string subTabId) in BuildTabPairs(workspace, schema))
        {
            List<SettingDescriptor> pairDescriptors = workspace.VisibleDescriptors
                .Where(Shown)
                .Where(d => string.Equals(d.SubTabId ?? string.Empty, subTabId, StringComparison.OrdinalIgnoreCase) &&
                            (string.IsNullOrEmpty(tabId) ||
                             string.IsNullOrEmpty(d.TabId) ||
                             string.Equals(d.TabId, tabId, StringComparison.OrdinalIgnoreCase)))
                .OrderBy(d => d.Order)
                .ToList();
            if (pairDescriptors.Count == 0) continue;

            if (tab != null)
            {
                string tabAnchorKey = "tab:" + tab.Id;
                if (!_subTabScrollY.ContainsKey(tabAnchorKey))
                {
                    _subTabScrollY[tabAnchorKey] = measureY;
                }
            }
            if (!string.IsNullOrEmpty(subTabId) && !_subTabScrollY.ContainsKey(subTabId))
            {
                _subTabScrollY[subTabId] = measureY;
            }

            string? tabHeading = null;
            double? tabHeadingY = null;
            double tabHeadingHeight = 0;
            if (tab != null && !string.Equals(lastTabId, tab.Id, StringComparison.OrdinalIgnoreCase))
            {
                if (lastTabId != null) measureY += 10;
                tabHeading = ModText(SelectedModId, tab.LabelKey);
                tabHeadingY = measureY;
                tabHeadingHeight = MeasureRichTextHeight(
                    tabHeading, Theme.Font(Theme.AccentColor, detail: false, bold: true), textWidth);
                measureY += tabHeadingHeight + 8;
                lastTabId = tab.Id;
            }

            string? subHeading = null;
            double? subHeadingY = null;
            double subHeadingHeight = 0;
            if (subTab != null)
            {
                string subLabel = ModText(SelectedModId, subTab.LabelKey);
                if (!string.Equals(subLabel.Trim(), tabHeading?.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    subHeading = subLabel;
                    subHeadingY = measureY;
                    subHeadingHeight = MeasureRichTextHeight(
                        subLabel, Theme.HighlightFont(detail: false, bold: true), textWidth);
                    measureY += subHeadingHeight + 6;
                }
            }

            string? headingForSections = subHeading ?? tabHeading;
            List<(string Id, string LabelKey, int Order)> sections =
                BuildSections(schema, pairDescriptors, tabId, subTabId);
            bool firstBlockOfPair = true;

            foreach ((string sectionId, string sectionLabelKey, _) in sections)
            {
                List<SettingDescriptor> sectionDescriptors = pairDescriptors
                    .Where(d => string.Equals(d.SectionId, sectionId, StringComparison.OrdinalIgnoreCase))
                    .ToList();
                if (sectionDescriptors.Count == 0) continue;

                string sectionLabel = string.IsNullOrWhiteSpace(sectionLabelKey)
                    ? string.Empty
                    : ModText(SelectedModId, sectionLabelKey);
                bool showSectionHeading = !string.IsNullOrWhiteSpace(sectionLabel) &&
                    !string.Equals(sectionLabel.Trim(), headingForSections?.Trim(), StringComparison.OrdinalIgnoreCase);

                double? sectionHeadingY = null;
                double sectionHeadingHeight = 0;
                if (showSectionHeading)
                {
                    sectionHeadingY = measureY;
                    sectionHeadingHeight = MeasureRichTextHeight(
                        sectionLabel, Theme.HighlightFont(detail: false, bold: false), textWidth);
                    measureY += sectionHeadingHeight + 6;
                }

                double headingY = sectionHeadingY ?? (firstBlockOfPair ? subHeadingY ?? tabHeadingY : null) ?? measureY;
                measureY = Math.Max(measureY, headingY + 28);
                double boxY = measureY;
                var lines = SettingCard.Rows(sectionDescriptors, viewportW)
                    .Select(fields => MeasureLine(fields, viewportW / fields.Count, workspace.HasWorldOverrides)).ToList();
                double boxH = 20 + lines.Sum(line => line.Height + 4);

                layoutBlocks.Add(new SectionBlock(
                    firstBlockOfPair ? tabHeading : null,
                    firstBlockOfPair ? tabHeadingY : null,
                    tabHeadingHeight,
                    firstBlockOfPair ? subHeading : null,
                    firstBlockOfPair ? subHeadingY : null,
                    subHeadingHeight,
                    showSectionHeading ? sectionLabel : null,
                    sectionHeadingY,
                    sectionHeadingHeight,
                    boxY,
                    boxH,
                    tabId,
                    subTabId,
                    sectionId,
                    sectionDescriptors, lines));
                firstBlockOfPair = false;

                measureY += boxH + 12;
            }
        }

        _totalContentHeight = Math.Max(bodyH, measureY + 8);

        ElementBounds clipBounds = ElementBounds.Fixed(panelX, bodyY, viewportW, bodyH);
        ElementBounds scrollContainerBounds = ElementBounds.Fixed(0, 0, viewportW, _totalContentHeight);
        clipBounds.WithChild(scrollContainerBounds);
        _clipBounds = clipBounds;
        _scrollContainerBounds = scrollContainerBounds;

        composer.BeginClip(clipBounds);
        composer.BeginChildElements(scrollContainerBounds);

        if (layoutBlocks.Count == 0)
        {
            composer.AddRichTextBlock(
                new UiRichTextBuilder(capi, Theme).Muted(Text("empty"), detail: false).Build(),
                ElementBounds.Fixed(2, 0, textWidth, 24),
                "emptyPanel");
        }

        foreach (SectionBlock block in layoutBlocks)
        {
            double headingY = block.SectionHeadingY ?? block.SubTabHeadingY ?? block.TabHeadingY
                ?? (block.BoxY - 28);
            void AddHeading(string title, CairoFont font, double y, double height, string key)
            {
                if (y == headingY)
                {
                    AddCount(composer, 2, y, block.TabId, block.SubTabId, block.SectionId,
                        title, font, textWidth + 36, Math.Max(20, height));
                    return;
                }
                composer.AddRichTextBlock(new UiRichTextBuilder(capi, Theme).Text(title, font).Build(),
                    ElementBounds.Fixed(2, y, textWidth, Math.Max(20, height)), key);
            }
            if (block.TabHeading != null && block.TabHeadingY.HasValue)
            {
                AddHeading(block.TabHeading, Theme.Font(Theme.AccentColor, detail: false, bold: true),
                    block.TabHeadingY.Value, block.TabHeadingHeight,
                    $"tabHead_{block.TabId}_{block.SectionId}");
            }
            if (block.SubTabHeading != null && block.SubTabHeadingY.HasValue)
            {
                AddHeading(block.SubTabHeading, Theme.HighlightFont(detail: false, bold: true),
                    block.SubTabHeadingY.Value, block.SubTabHeadingHeight,
                    $"subHead_{block.TabId}_{block.SubTabId}_{block.SectionId}");
            }
            if (block.SectionHeading != null && block.SectionHeadingY.HasValue)
            {
                AddHeading(block.SectionHeading, Theme.HighlightFont(detail: false, bold: false),
                    block.SectionHeadingY.Value, block.SectionHeadingHeight,
                    $"secHead_{block.TabId}_{block.SubTabId}_{block.SectionId}");
            }

            if (block.SectionHeadingY == null && block.SubTabHeadingY == null && block.TabHeadingY == null)
                AddCount(composer, 2, headingY, block.TabId, block.SubTabId, block.SectionId);
            ComposeGroupActions(composer, block, viewportW, headingY);
            composer.AddDynamicPanelCard(
                0,
                block.BoxY,
                viewportW,
                block.BoxH,
                Theme,
                $"sectionBox_{block.TabId}_{block.SubTabId}_{block.SectionId}");

            SettingDescriptor? activator = block.Descriptors.FirstOrDefault(d => d.SectionActivator);
            if (_preferences.Basic && activator == null)
                activator = workspace.AllDescriptors.FirstOrDefault(d => d.SectionActivator && d.TabId == block.TabId
                    && d.SubTabId == block.SubTabId && d.SectionId == block.SectionId);
            bool sectionEnabled = activator == null || !activator.IsVisible || GetBool(_draft!, activator.EffectiveId);

            double rowY = block.BoxY + 8;
            foreach (var line in block.Lines)
            {
                for (int i = 0; i < line.Fields.Count; i++)
                {
                    var field = line.Fields[i];
                    _subTabScrollY["field:" + field.EffectiveId] = Math.Max(0, rowY - 52);
                    ComposeRow(composer, field, sectionEnabled, ReferenceEquals(field, activator), rowY, line, i);
                }
                rowY += line.Height + 4;
            }
        }

        composer.EndChildElements();
        composer.EndClip();

        composer.AddVerticalScrollbar(
            OnScrollbarValueChanged,
            ElementBounds.Fixed(DialogWidth - ScrollbarWidth, bodyY, ScrollbarWidth, bodyH),
            "settingsScrollbar");
    }

    private double MeasureRichTextHeight(string text, CairoFont font, double width)
    {
        if (string.IsNullOrWhiteSpace(text)) return 0;
        return MeasureRichTextHeight(new UiRichTextBuilder(capi, Theme).Text(text, font).Build(), width);
    }

    private double MeasureRichTextHeight(RichTextComponentBase[] components, double width)
    {
        var probe = new GuiElementRichtext(capi, components, ElementBounds.Fixed(0, 0, width, 1));
        probe.BeforeCalcBounds();
        double height = probe.Bounds.fixedHeight;
        probe.Dispose();
        return Math.Max(20, height);
    }

    private sealed record CardLine(List<SettingDescriptor> Fields, double Width, double LabelWidth,
        double ControlOffset, double Height);

    private CardLine MeasureLine(List<SettingDescriptor> fields, double width, bool world)
    {
        bool card = fields[0].CardRow > 0;
        bool stacked = card && fields.Any(d => d.PrimitiveKind != SettingPrimitiveKind.Bool);
        double labelWidth = (!card ? SettingLabelWidth : stacked ? width - 38 : width - (world ? 150 : 116)) - 24;
        double labelHeight = fields.Max(d => MeasureRichTextHeight(GetLabel(d), Theme.BodyFont(), labelWidth));
        double offset = stacked ? labelHeight + 4 : 0;
        return new(fields, width, labelWidth, offset, Math.Max(offset + 38, labelHeight + 12));
    }

    private void ComposeGroupActions(GuiComposer composer, SectionBlock block, double width, double y)
    {
        var draft = _draft!;
        string[] ids = block.Descriptors.Select(d => d.EffectiveId).Where(id => !draft.IsReadOnly(id)).ToArray();
        if (ids.Length == 0) return;
        var reset = ElementBounds.Fixed(width - 38, y - 3, 28, 26);
        AddTintedIconButton(composer, ResolveIconAsset("textures/icons/book-2.svg"), true, () =>
        {
            _statusKey = draft.ResetGroup(ids) ? null : "invalid";
            RefreshView();
            return true;
        }, reset, $"groupReset_{block.TabId}_{block.SubTabId}_{block.SectionId}");
        _hoverTargets.Add(new HoverTarget(reset, Text("reset-section"), _clipBounds));
        if (!draft.Workspace.HasWorldOverrides) return;
        width -= 34;
        var bounds = ElementBounds.Fixed(width - 10 - 28, y - 3, 28, 26);
        var button = AddTintedIconButton(composer, ResolveIconAsset("textures/icons/world.svg"), true, () =>
        {
            _statusKey = draft.InheritGlobalGroup(ids) ? null : "invalid";
            RefreshView();
            return true;
        }, bounds, $"groupGlobe_{block.TabId}_{block.SubTabId}_{block.SectionId}");
        _hoverTargets.Add(new HoverTarget(bounds, Text("group-globe"), _clipBounds));
        var inactive = IconTint(Theme.NeutralColor);
        void Update() => button.IconTint = ids.All(draft.IsGlobeActive) ? ActiveIconTint : inactive;
        Update();
        _updateState.Add(Update);
    }

    private void AddCount(GuiComposer composer, double x, double y, string tab, string? sub = null, string? section = null,
        string title = "", CairoFont? font = null, double width = 36, double height = 20)
    {
        string key = $"count_{tab}_{sub}_{section}";
        int count = _draft!.PendingCount(tab, sub, section);
        RichTextComponentBase[] Content()
        {
            var builder = new UiRichTextBuilder(capi, Theme);
            if (count > 0)
                builder.Localized(title.Length > 0 ? "seraphsettinglib:pending-title" : "seraphsettinglib:pending-count", font, count, title);
            else builder.Text(title.Length == 0 ? " " : title, font);
            return builder.Build();
        }
        composer.AddRichTextBlock(Content(), ElementBounds.Fixed(x, y, width, height), key);
        _updateState.Add(() =>
        {
            int next = _draft.PendingCount(tab, sub, section);
            if (next == count) return;
            count = next;
            composer.UpdateRichTextBlock(key, Content());
        });
    }

    private static List<(SettingTab? Tab, SettingSubTab? SubTab, string TabId, string SubTabId)> BuildTabPairs(
        SettingsWorkspace workspace,
        SettingRegistry schema)
    {
        var pairs = new List<(SettingTab? Tab, SettingSubTab? SubTab, string TabId, string SubTabId)>();
        var seenSubIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (SettingTab tab in schema.Tabs.OrderBy(t => t.Order))
        {
            var subs = schema.SubTabs
                .Where(st => string.Equals(st.TabId, tab.Id, StringComparison.OrdinalIgnoreCase))
                .OrderBy(st => st.Order)
                .ToList();
            if (subs.Count == 0)
            {
                pairs.Add((tab, null, tab.Id, string.Empty));
                seenSubIds.Add(string.Empty);
            }
            foreach (SettingSubTab sub in subs)
            {
                pairs.Add((tab, sub, tab.Id, sub.Id));
                seenSubIds.Add(sub.Id);
            }
        }

        foreach (SettingDescriptor d in workspace.VisibleDescriptors)
        {
            string sid = d.SubTabId ?? string.Empty;
            if (!seenSubIds.Contains(sid))
            {
                pairs.Add((null, null, d.TabId ?? string.Empty, sid));
                seenSubIds.Add(sid);
            }
        }

        if (pairs.Count == 0) pairs.Add((null, null, string.Empty, string.Empty));
        return pairs;
    }

    private void ComposeRow(
        GuiComposer composer,
        SettingDescriptor descriptor,
        bool sectionEnabled,
        bool isActivator,
        double rowY,
        CardLine line,
        int column)
    {
        string id = descriptor.EffectiveId;
        bool readOnly = _draft!.IsReadOnly(id);
        var blocker = _draft.Blocker(id);
        if (!sectionEnabled && !isActivator)
            blocker ??= _draft.Workspace.AllDescriptors.FirstOrDefault(d => d.SectionActivator &&
                d.TabId == descriptor.TabId && d.SubTabId == descriptor.SubTabId && d.SectionId == descriptor.SectionId);
        bool readable = blocker == null && (isActivator || sectionEnabled);
        bool enabled = readable && !readOnly;
        bool singleplayer = _draft.Workspace.HasWorldOverrides;
        string label = GetLabel(descriptor);

        double leftPad = column * line.Width + 10;
        const double iconBtnW = 28;
        const double iconBtnH = 26;
        const double gap = 6;

        var starBounds = ElementBounds.Fixed(leftPad + 16, rowY + 3, 24, 26);
        var star = AddTintedIconButton(composer, ResolveIconAsset("textures/icons/setting-star.svg"), true, () =>
        {
            _preferences.Toggle(SelectedModId, id);
            SavePreferences();
            RefreshView();
            return true;
        }, starBounds, "favorite_" + id);
        star.IconTint = _preferences.Has(SelectedModId, id) ? ActiveIconTint : IconTint(Theme.MutedColor);
        _hoverTargets.Add(new HoverTarget(starBounds, Text("search-favorites"), _clipBounds));
        double labelX = leftPad + 42;
        double controlX = line.ControlOffset > 0 ? labelX : labelX + line.LabelWidth + Theme.SectionGap;
        double resetX = (column + 1) * line.Width - 10 - iconBtnW;
        double globeX = resetX - gap - iconBtnW;
        double controlW = Math.Max(28, (singleplayer ? globeX : resetX) - gap - controlX);

        ElementBounds labelBounds = ElementBounds.Fixed(labelX, rowY + 6, line.LabelWidth,
            line.ControlOffset > 0 ? line.ControlOffset : line.Height - 6);
        var state = _draft.GetState(id);
        string origin = Text("origin-" + state.Origin.ToString().ToLowerInvariant());
        bool pending = state.Pending;
        RichTextComponentBase[] Marker() => new UiRichTextBuilder(capi, Theme)
            .Text(_draft.Conflicts.Contains(id) ? "!" : pending ? "<<icon:wpCircle>>" : " ", Theme.Font(PendingGold, detail: true, bold: true)).Build();
        string markerKey = "pending_" + id;
        composer.AddRichTextBlock(Marker(), ElementBounds.Fixed(leftPad, rowY + 8, 18, 22), markerKey);
        int helpIndex = _hoverTargets.Count;
        _help[id] = helpIndex;
        _hoverTargets.Add(new HoverTarget(labelBounds, StateHelp(descriptor, state, origin, blocker), _clipBounds, blocker));
        UiIconTextButton? globe = null;
        UiIconTextButton? reset = null;
        void UpdateIcons()
        {
            if (globe != null) globe.IconTint = _draft.IsGlobeActive(id) ? ActiveIconTint : IconTint(Theme.NeutralColor);
            if (reset != null) reset.IconTint = _draft.IsResetActive(id) ? ActiveIconTint : IconTint(Theme.MutedColor);
        }
        _updateState.Add(() =>
        {
            bool next = _draft.IsPending(id);
            if (!next && !pending) return;
            if (next != pending)
            {
                pending = next;
                composer.UpdateRichTextBlock(markerKey, Marker());
            }
            UpdateIcons();
            _hoverTargets[helpIndex] = _hoverTargets[helpIndex] with { Text = StateHelp(descriptor, _draft.GetState(id), origin, blocker) };
        });

        // Label (RichText so it scrolls and clips inside BeginClip)
        composer.AddRichTextBlock(
            new UiRichTextBuilder(capi, Theme)
                .Text(label, !enabled ? Theme.MutedFont(detail: false) :
                    id == _searchTarget ? Theme.HighlightFont(detail: false, bold: true) : Theme.BodyFont())
                .Build(),
            labelBounds,
            "lbl_" + id);

        // Control
        rowY += line.ControlOffset;
        ComposeControl(composer, descriptor, controlX, rowY + 4, controlW, enabled);
        if (blocker != null && (descriptor.Grid != null || descriptor.Editor != null))
            _disabledControlKeys.Add("ctrl_" + id);

        // Globe + Reset buttons
        if (singleplayer)
        {
            bool globeEditable = enabled && descriptor.SupportsWorldOverride;
            ElementBounds globeBounds = ElementBounds.Fixed(globeX, rowY + 4, iconBtnW, iconBtnH);
            globe = AddTintedIconButton(
                composer,
                ResolveIconAsset("textures/icons/world.svg"),
                globeEditable,
                () =>
                {
                    _globalAction = _draft.PrepareGlobalAction(id);
                    RefreshView();
                    return true;
                },
                globeBounds,
                "globe_" + id);
            _hoverTargets.Add(new HoverTarget(globeBounds, Text("globe"), _clipBounds));
        }
        {
            ElementBounds resetBounds = ElementBounds.Fixed(resetX, rowY + 4, iconBtnW, iconBtnH);
            reset = AddTintedIconButton(
                composer,
                ResolveIconAsset("textures/icons/book-2.svg"),
                enabled,
                () =>
                {
                    _draft.ResetToDefault(id);
                    _statusKey = null;
                    RefreshView();
                    return true;
                },
                resetBounds,
                "reset_" + id);
            _hoverTargets.Add(new HoverTarget(resetBounds, Text("reset-tooltip"), _clipBounds));
        }
        UpdateIcons();
    }

    /// <summary>
    /// Resolves a shared settings SVG icon. The icon files are shipped inside each
    /// consumer mod under its own asset domain (see Setting.props / SettingAssetDomain),
    /// so the per-mod domain is tried first and the library domain is the fallback.
    /// Returning the library location even when missing keeps one clear warning source.
    /// </summary>
    private AssetLocation ResolveIconAsset(string path)
    {
        if (!string.IsNullOrEmpty(SelectedModId))
        {
            var perMod = new AssetLocation(SelectedModId, path);
            if (capi.Assets.TryGet(perMod) != null) return perMod;
        }

        var library = new AssetLocation("seraphsettinglib", path);
        if (capi.Assets.TryGet(library) != null) return library;

        capi.Logger.Warning(
            $"[SeraphSettingLib] Settings icon not found: '{SelectedModId}:{path}' or '{library}'.");
        return library;
    }

    private UiIconTextButton AddTintedIconButton(
        GuiComposer composer,
        AssetLocation iconAsset,
        bool enabled,
        ActionConsumable onClick,
        ElementBounds bounds,
        string key)
    {
        var button = new UiIconTextButton(
            composer.Api,
            string.Empty,
            iconAsset,
            Theme.ButtonFont(small: true),
            Theme.PressedFont(),
            onClick,
            bounds,
            EnumButtonStyle.None,
            iconSize: 24,
            leftPadding: 2);
        button.Enabled = enabled;
        composer.AddInteractiveElement(button, key);
        return button;
    }

    private void ComposeControl(
        GuiComposer composer,
        SettingDescriptor descriptor,
        double x,
        double y,
        double width,
        bool enabled)
    {
        string id = descriptor.EffectiveId;
        SettingRawValue current = _draft!.GetValue(id);

        if (descriptor.Grid != null && descriptor.PrimitiveKind == SettingPrimitiveKind.String)
        {
            ComposeGridButton(composer, descriptor, GetCurrentText(descriptor, current), x, y, width, enabled);
            return;
        }

        switch (descriptor.PrimitiveKind)
        {
            case SettingPrimitiveKind.Bool:
            {
                string key = "ctrl_" + id;
                bool currentVal = GetBool(_draft, id);
                bool isActivator = descriptor.SectionActivator || _draft.Workspace.AllDescriptors.Any(d =>
                    string.Equals(d.Requires, id, StringComparison.OrdinalIgnoreCase));
                if (!composer.Composed)
                {
                    composer.AddInteractiveElement(
                        new ClippedSwitch(
                            capi,
                            on =>
                            {
                                if (!CanEdit(id)) return;
                                if (Edit(id, SettingRawValue.From(on)) && isActivator) RefreshView();
                            },
                            ElementBounds.Fixed(x + Math.Max(0, width - 28), y + 1, 24, 24),
                            24,
                            4),
                        key);
                }
                composer.GetSwitch(key)?.SetValue(currentVal);
                if (!enabled) _disabledControlKeys.Add(key);
                break;
            }

            case SettingPrimitiveKind.EnumChoice:
            {
                IReadOnlyList<string>? choices = descriptor.PrimitiveConstraints.Choices;
                string[] values = choices?.ToArray() ?? [];
                if (values.Length == 0) break;
                string selected = current.Token?.Type == JTokenType.String
                    ? current.Token.Value<string>() ?? values[0]
                    : values[0];
                int idx = Array.FindIndex(values, v => string.Equals(v, selected, StringComparison.OrdinalIgnoreCase));
                if (idx < 0) idx = 0;

                string key = "ctrl_" + id;
                if (!composer.Composed)
                {
                    composer.AddInteractiveElement(
                        new ClippedDropDown(
                            capi,
                            values,
                            values,
                            idx,
                            (code, isSelected) =>
                            {
                                if (!isSelected || !CanEdit(id)) return;
                                if (Edit(id, SettingRawValue.From(code)))
                                {
                                    RefreshView();
                                }
                            },
                            ElementBounds.Fixed(x, y, width, 26),
                            Theme.BodyFont()),
                        key);
                }
                if (!enabled) _disabledControlKeys.Add(key);
                break;
            }

            case SettingPrimitiveKind.Int:
            {
                int min = (int)Math.Ceiling(descriptor.PrimitiveConstraints.Min ?? 0);
                int max = (int)Math.Floor(descriptor.PrimitiveConstraints.Max ?? 100);
                if (max <= min) max = min + 1;
                int v = Math.Clamp(GetInt(current), min, max);

                const double numW = 76;
                const double ctrlGap = 8;
                double sliderW = Math.Max(60, width - numW - ctrlGap);
                string sliderKey = "slider_" + id;
                string numKey = "num_" + id;

                if (!composer.Composed)
                {
                    var slider = new SettingSliderElement(
                        capi,
                        Theme,
                        ElementBounds.Fixed(x, y + 3, sliderW, 20),
                        min,
                        max,
                        v,
                        val =>
                        {
                            if (_syncingControl || !CanEdit(id)) return;
                            _syncingControl = true;
                            try
                            {
                                Edit(id, SettingRawValue.From(val));
                                SingleComposer?.GetNumberInput(numKey)?.SetValue(val);
                            }
                            finally
                            {
                                _syncingControl = false;
                            }
                        });
                    slider.Enabled = enabled;
                    _sliders[sliderKey] = slider;
                    composer.AddInteractiveElement(slider, sliderKey);
                }

                if (!composer.Composed)
                {
                    composer.AddInteractiveElement(
                        new ClippedNumberInput(
                            capi,
                            ElementBounds.Fixed(x + sliderW + ctrlGap, y, numW, 26),
                            text =>
                            {
                                if (_syncingControl || !CanEdit(id)) return;
                                if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed))
                                {
                                    int clamped = Math.Clamp(parsed, min, max);
                                    _syncingControl = true;
                                    try
                                    {
                                        Edit(id, SettingRawValue.From(clamped));
                                        if (_sliders.TryGetValue(sliderKey, out SettingSliderElement? s)) s.SetValue(clamped);
                                    }
                                    finally
                                    {
                                        _syncingControl = false;
                                    }
                                }
                            },
                            Theme.BodyFont()),
                        numKey);
                }
                composer.GetNumberInput(numKey)?.SetValue(v);

                if (!enabled)
                {
                    _disabledControlKeys.Add(sliderKey);
                    _disabledControlKeys.Add(numKey);
                }
                break;
            }

            case SettingPrimitiveKind.Float:
            {
                double min = descriptor.PrimitiveConstraints.Min ?? 0;
                double max = descriptor.PrimitiveConstraints.Max ?? 100;
                if (max <= min) max = min + 1;
                double fv = Math.Clamp(GetDouble(current), min, max);

                const double numW = 76;
                const double ctrlGap = 8;
                double sliderW = Math.Max(60, width - numW - ctrlGap);
                string sliderKey = "slider_" + id;
                string numKey = "num_" + id;

                int ToSliderInt(double val) => (int)Math.Round(((val - min) / (max - min)) * FloatSliderSteps);
                double FromSliderInt(int sval) => Math.Round(min + (sval / (double)FloatSliderSteps) * (max - min), 4);

                if (!composer.Composed)
                {
                    var slider = new SettingSliderElement(
                        capi,
                        Theme,
                        ElementBounds.Fixed(x, y + 3, sliderW, 20),
                        0,
                        FloatSliderSteps,
                        ToSliderInt(fv),
                        sval =>
                        {
                            if (_syncingControl || !CanEdit(id)) return;
                            _syncingControl = true;
                            try
                            {
                                double mapped = FromSliderInt(sval);
                                Edit(id, SettingRawValue.From(mapped));
                                SingleComposer?.GetNumberInput(numKey)?.SetValue(mapped);
                            }
                            finally
                            {
                                _syncingControl = false;
                            }
                        });
                    slider.Enabled = enabled;
                    _sliders[sliderKey] = slider;
                    composer.AddInteractiveElement(slider, sliderKey);
                }

                if (!composer.Composed)
                {
                    composer.AddInteractiveElement(
                        new ClippedNumberInput(
                            capi,
                            ElementBounds.Fixed(x + sliderW + ctrlGap, y, numW, 26),
                            text =>
                            {
                                if (_syncingControl || !CanEdit(id)) return;
                                if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed))
                                {
                                    double clamped = Math.Clamp(parsed, min, max);
                                    _syncingControl = true;
                                    try
                                    {
                                        Edit(id, SettingRawValue.From(clamped));
                                        if (_sliders.TryGetValue(sliderKey, out SettingSliderElement? s)) s.SetValue(ToSliderInt(clamped));
                                    }
                                    finally
                                    {
                                        _syncingControl = false;
                                    }
                                }
                            },
                            Theme.BodyFont()),
                        numKey);
                }
                composer.GetNumberInput(numKey)?.SetValue(fv);

                if (!enabled)
                {
                    _disabledControlKeys.Add(sliderKey);
                    _disabledControlKeys.Add(numKey);
                }
                break;
            }

            case SettingPrimitiveKind.String:
            case SettingPrimitiveKind.StringList:
            case SettingPrimitiveKind.StringSet:
            {
                string key = "ctrl_" + id;
                string currentText = GetCurrentText(descriptor, current);
                bool automatic = descriptor.AutomaticText.Length > 0;
                bool swatch = descriptor.AutomaticText.StartsWith('#');
                if (swatch)
                {
                    ComposeColorPreview(composer, descriptor, x, y);
                    x += 22;
                    width -= 22;
                }
                if (!composer.Composed)
                {
                    composer.AddInteractiveElement(
                        new ClippedTextInput(
                            capi,
                            ElementBounds.Fixed(x, y, width, 26),
                            text =>
                            {
                                if (_syncingControl || !CanEdit(id)) return;
                                Edit(id, SettingRawValue.From(automatic && string.IsNullOrWhiteSpace(text)
                                    ? "*" : text ?? string.Empty));
                            },
                            Theme.BodyFont()),
                        key);
                }
                var input = composer.GetTextInput(key);
                input?.SetValue(automatic && currentText == "*" ? "" : currentText, setCaretPosToEnd: false);
                if (automatic && input != null)
                {
                    if (!swatch) input.SetPlaceHolderText(ModText(SelectedModId, descriptor.AutomaticText));
                    else
                    {
                        string? previous = null;
                        void UpdateHint()
                        {
                            string color = SharedColor(descriptor) ?? descriptor.AutomaticText;
                            if (color == previous) return;
                            input.SetPlaceHolderText(color);
                            previous = color;
                        }
                        UpdateHint();
                        _updateState.Add(UpdateHint);
                    }
                }
                if (!enabled) _disabledControlKeys.Add(key);
                break;
            }

            default:
                ComposeJsonButton(composer, descriptor, current.Token, x, y, width, enabled);
                break;
        }
    }

    private bool Edit(string id, SettingRawValue value)
    {
        if (_composing || _draft == null) return false;
        bool continuous = _draft.Workspace.Field(id)?.PrimitiveKind is SettingPrimitiveKind.Int or SettingPrimitiveKind.Float
            || SingleComposer?.GetElement("ctrl_" + id) is ClippedTextInput;
        if (!_draft.Edit(id, value, continuous)) return false;
        _statusKey = null;
        foreach (var update in _updateState) update();
        ShowFocusedHelp();
        return true;
    }

    private void ComposeFooter(GuiComposer composer, double footerY)
    {
        composer.AddActionButton(Text("undo"), () => Travel(false), ElementBounds.Fixed(0, footerY + 30, 122, 30), "undo");
        composer.AddActionButton(Text("redo"), () => Travel(true), ElementBounds.Fixed(130, footerY + 30, 122, 30), "redo");
        composer.AddActionButton(Text("review"), () =>
        {
            _review = true;
            _collapsed.Clear();
            _reviewPage = 0;
            RefreshView();
            return true;
        }, ElementBounds.Fixed(260, footerY + 30, 170, 30), "review");
        const double btnW = 166;
        const double btnH = 30;
        const double btnGap = 10;
        double resetX = DialogWidth - 3 * btnW - 2 * btnGap;
        double saveX = DialogWidth - btnW;
        int count = _draft!.PendingCount();
        string SaveLabel() => $"{Text("save")} ({count})";
        RichTextComponentBase[] Status() => new UiRichTextBuilder(capi, Theme)
            .Localized(_statusKey == "saved" ? "seraphsettinglib:saved-message" : "seraphsettinglib:status-message",
                Theme.HighlightFont(detail: false, bold: false),
                _statusKey == null ? " " : SettingsApplication.PublicError(_statusKey) != "failed"
                ? SettingLocalization.GetOrFallback(SelectedModId, _statusKey, Text("failed"))
                : _statusKey == "saved" ? ConfirmedStatus() : Text(_statusKey)).Build();
        composer.AddRichTextBlock(Status(), ElementBounds.Fixed(0, footerY, DialogWidth, 26), "status");
        footerY += 30;
        string? lastStatus = _statusKey;
        _updateState.Add(() =>
        {
            if (lastStatus != _statusKey)
            {
                lastStatus = _statusKey;
                composer.UpdateRichTextBlock("status", Status());
            }
            int next = _draft.PendingCount();
            if (count == next) return;
            count = next;
            var button = composer.GetButton("saveBtn");
            button.Text = SaveLabel();
            // The vanilla button renders its label into its own textures.
            button.ComposeElements(null!, null!);
        });

        composer.AddActionButton(Text("discard-confirm"), () =>
        {
            if (!_draft.IsDirty) return true;
            _discard = DiscardTarget.Stay;
            RefreshView();
            return true;
        }, ElementBounds.Fixed(resetX + btnW + btnGap, footerY, btnW, btnH), "discardBtn");

        composer.AddActionButton(
            Text("reset-all"),
            () =>
            {
                if (_draft != null)
                {
                    _draft.ResetAll();
                    _statusKey = null;
                    RefreshView();
                }
                return true;
            },
            ElementBounds.Fixed(resetX, footerY, btnW, btnH),
            "resetAllBtn");

        composer.AddActionButton(
            SaveLabel(),
            () =>
            {
                if (_draft is { IsDirty: true })
                {
                    try
                    {
                        var result = _system.SaveDraftAndSync(_draft);
                        _statusKey = result.Success ? _system.Status(SelectedModId) ?? "saved" :
                            result.Error is "conflict" or "denied" or "partial" or "waiting" or "incompatible" ? result.Error : "failed";
                    }
                    catch (Exception ex)
                    {
                        SettingLog.Write("Settings", $"Save failed: {ex.Message}");
                        _statusKey = "failed";
                    }
                    RefreshView();
                }
                return true;
            },
            ElementBounds.Fixed(saveX, footerY, btnW, btnH),
            "saveBtn");
    }

    // ---- Layout & Schema Helpers ----

    private static List<(string Id, string LabelKey, int Order)> BuildSections(
        SettingRegistry schema,
        List<SettingDescriptor> pairDescriptors,
        string tabId,
        string subTabId)
    {
        List<(string Id, string LabelKey, int Order)> sections = schema.Sections
            .Where(s => string.Equals(s.TabId, tabId, StringComparison.OrdinalIgnoreCase) &&
                        string.Equals(s.SubTabId, subTabId, StringComparison.OrdinalIgnoreCase))
            .OrderBy(s => s.Order)
            .Select(s => (s.Id, s.LabelKey, s.Order))
            .ToList();

        foreach (SettingDescriptor descriptor in pairDescriptors)
        {
            if (!sections.Any(s => string.Equals(s.Id, descriptor.SectionId, StringComparison.OrdinalIgnoreCase)))
            {
                sections.Add((descriptor.SectionId, descriptor.SectionId, 1000));
            }
        }

        return sections.OrderBy(s => s.Order).ToList();
    }

    private List<SettingsWorkspace> CollectWorkspaces()
    {
        var list = new List<SettingsWorkspace>();
        foreach (var provider in _system.Manager.Providers)
        {
            SettingsWorkspace? workspace = _system.GetWorkspace(provider.ModId);
            if (workspace != null && !list.Any(w => string.Equals(w.ModId, workspace.ModId, StringComparison.OrdinalIgnoreCase)))
            {
                list.Add(workspace);
            }
        }
        return list;
    }

    private void OpenMod(string modId, SettingDescriptor? target = null)
    {
        SettingsWorkspace? workspace = _system.GetWorkspace(modId);
        if (workspace == null) return;
        bool entering = SelectedModId != modId;
        SelectedModId = modId;
        if (entering) _draft = workspace.CreateDraft();
        _discard = null;
        _globalAction = null;
        _updateState.Clear();
        if (entering)
        {
            _statusKey = _system.Status(modId);
            _scrollPos = _sidebarScrollPos = 0f;
            SelectDefaultTab(workspace);
        }
        if (target != null)
        {
            if (!Shown(target)) { _preferences.Basic = false; SavePreferences(); }
            _searchOrigin ??= (_selectedTabId, _selectedSubTabId, _scrollPos, _sidebarScrollPos);
            _selectedTabId = target.TabId;
            _selectedSubTabId = target.SubTabId;
            _searchTarget = target.EffectiveId;
            _pendingScrollToId = "field:" + _searchTarget;
            _focusTarget = true;
            _searching = false;
            _query = "";
            _filter = SearchFilter.All;
            _matches.Clear();
            _indexes.Clear();
        }
        RefreshView();
    }

    private void DiscardAndReturnHome()
    {
        ResetSearch();
        _grid?.TryClose();
        _catalogs.Clear();
        SelectedModId = string.Empty;
        _selectedTabId = string.Empty;
        _selectedSubTabId = string.Empty;
        _draft = null;
        _discard = null;
        _globalAction = null;
        _updateState.Clear();
        _statusKey = null;
        _scrollPos = 0f;
    }

    private void SelectDefaultTab(SettingsWorkspace workspace)
    {
        SettingTab? tab = workspace.Schema.Tabs.OrderBy(t => t.Order).FirstOrDefault();
        _selectedTabId = tab?.Id ?? string.Empty;
        SettingSubTab? subTab = workspace.Schema.SubTabs
            .Where(st => string.Equals(st.TabId, _selectedTabId, StringComparison.OrdinalIgnoreCase))
            .OrderBy(st => st.Order)
            .FirstOrDefault();
        _selectedSubTabId = subTab?.Id ?? string.Empty;
    }

    private static string GetCurrentText(SettingDescriptor descriptor, SettingRawValue raw)
    {
        switch (descriptor.PrimitiveKind)
        {
            case SettingPrimitiveKind.StringList:
            case SettingPrimitiveKind.StringSet:
                return raw.Token is JArray array
                    ? string.Join(", ", array.Values<string>().Where(v => !string.IsNullOrWhiteSpace(v)))
                    : raw.ToString();
            case SettingPrimitiveKind.String:
                return raw.Token?.Type == JTokenType.String ? raw.Token.Value<string>() ?? string.Empty : raw.ToString();
            default:
                return raw.ToString();
        }
    }

    private bool CanEdit(string id) => !_composing && _draft != null && _draft.CanEdit(id);

    private static string Preview(SettingDescriptor descriptor, SettingRawValue value)
    {
        string text = GetCurrentText(descriptor, value).ReplaceLineEndings(" ").Replace('<', '‹').Replace('>', '›');
        return text.Length > 48 ? text[..47] + "…" : text;
    }

    private string StateHelp(SettingDescriptor descriptor, SettingState state, string origin, SettingDescriptor? blocker)
    {
        string id = descriptor.EffectiveId;
        var lines = new List<string>();
        if (blocker != null) lines.Add(SettingHelp.Emphasis(Text("requires", GetLabel(blocker)), "#FFB184"));
        if (state.ReadOnly) lines.Add(SettingHelp.Emphasis(Text(_draft!.Workspace.IsMultiplayer ? "admin-only" : "global-only"), "#FFB184"));
        lines.Add(GetHelp(descriptor));
        if (descriptor.Applies is { } when) lines.Add(SettingHelp.Emphasis(ApplicationLabel(when), "#B9DAC2"));
        if (_draft!.Example(descriptor) is { Length: > 0 } example)
            lines.Add(SettingLocalization.GetOrFallback(SelectedModId, descriptor.LabelKey + "-example", example, example));
        var properties = new List<string>();
        if (descriptor.PrimitiveConstraints is { Min: { } min, Max: { } max })
            properties.Add(SettingHelp.Property(Text("range-label"), Text("range", min, max) + (descriptor.Unit == null ? "" : " " + descriptor.Unit)));
        void Value(string key, SettingRawValue value, string color = "#FFF4DD") =>
            properties.Add(SettingHelp.Property(Text(key), Preview(descriptor, value), color));
        if (state.Origin != SettingOrigin.Default) properties.Add(SettingHelp.Property(Text("source"), origin));
        Value("origin-default", descriptor.DefaultRaw);
        Value("configured", new(_draft.Baseline[id]));
        if (descriptor.Applies != null && !_draft.Workspace.RefreshPending)
            Value("effective", _draft.Workspace.Effective(id), "#B9E6BA");
        if (_draft.Workspace.RefreshPending) properties.Add(SettingHelp.Emphasis(Text("refresh-pending")));
        if (state.Global.Token != null) Value("origin-global", state.Global);
        if (state.World.Token != null) Value("origin-world", state.World);
        if (state.SavedNonDefault) properties.Add(SettingHelp.Emphasis(Text("custom")));
        if (state.Pending) Value("pending", _draft.GetValue(id), "#FFCD74");
        string intro = string.Join("\n", lines.Where(line => !string.IsNullOrWhiteSpace(line)));
        return (intro.Length == 0 ? "" : intro + "\n\n") + string.Join("\n", properties);
    }

    private string GetLabel(SettingDescriptor descriptor) =>
        string.IsNullOrWhiteSpace(descriptor.LabelKey)
            ? descriptor.JsonKey
            : ModText(SelectedModId, descriptor.LabelKey);

    private string GetHelp(SettingDescriptor descriptor) =>
        string.IsNullOrWhiteSpace(descriptor.HelpKey)
            ? string.Empty
            : ModText(SelectedModId, descriptor.HelpKey);

    private static string Text(string key, params object[] args) =>
        SettingLocalization.Get("seraphsettinglib", key, args);

    private static string ModText(string modId, string key, params object[] args) =>
        SettingLocalization.GetOrFallback(modId, key, key, args);

    private static bool GetBool(SettingsDraft draft, string id)
    {
        JToken? token = draft.GetValue(id).Token;
        return token != null && token.Type == JTokenType.Boolean && token.Value<bool>();
    }

    private static int GetInt(SettingRawValue raw)
    {
        try { return raw.Token?.Value<int>() ?? 0; }
        catch { return 0; }
    }

    private static double GetDouble(SettingRawValue raw)
    {
        try { return raw.Token?.Value<double>() ?? 0; }
        catch { return 0; }
    }

    private sealed record HoverTarget(ElementBounds Bounds, string Text, ElementBounds? ClipBounds, SettingDescriptor? Requirement = null);

    private sealed record SectionBlock(
        string? TabHeading,
        double? TabHeadingY,
        double TabHeadingHeight,
        string? SubTabHeading,
        double? SubTabHeadingY,
        double SubTabHeadingHeight,
        string? SectionHeading,
        double? SectionHeadingY,
        double SectionHeadingHeight,
        double BoxY,
        double BoxH,
        string TabId,
        string SubTabId,
        string SectionId,
        List<SettingDescriptor> Descriptors,
        List<CardLine> Lines);

    /// <summary>
    /// Vanilla switch that keeps its background out of the shared static texture, so it
    /// scrolls and clips with the rest of the flow instead of staying baked in place.
    /// </summary>
    private sealed class ClippedSwitch : GuiElementSwitch
    {
        private LoadedTexture _backgroundTexture;

        public ClippedSwitch(
            ICoreClientAPI capi,
            Action<bool> onToggle,
            ElementBounds bounds,
            double size = 24,
            double padding = 4)
            : base(capi, onToggle, bounds, size, padding)
        {
            _backgroundTexture = new LoadedTexture(capi);
        }

        public override void ComposeElements(Context ctxStatic, ImageSurface surfaceStatic)
        {
            Bounds.CalcWorldBounds();
            int w = Math.Max(1, (int)Math.Ceiling(Bounds.OuterWidth));
            int h = Math.Max(1, (int)Math.Ceiling(Bounds.OuterHeight));
            using var surface = new ImageSurface(Format.Argb32, w, h);
            using var ctx = genContext(surface);
            ctx.Translate(-Bounds.drawX, -Bounds.drawY);
            base.ComposeElements(ctx, surface);
            generateTexture(surface, ref _backgroundTexture);
        }

        public override void RenderInteractiveElements(float deltaTime)
        {
            if (_backgroundTexture.TextureId > 0)
            {
                api.Render.Render2DTexturePremultipliedAlpha(
                    _backgroundTexture.TextureId,
                    Bounds.renderX,
                    Bounds.renderY,
                    _backgroundTexture.Width,
                    _backgroundTexture.Height);
            }
            base.RenderInteractiveElements(deltaTime);
        }

        public override void Dispose()
        {
            _backgroundTexture.Dispose();
            base.Dispose();
        }
    }

    /// <summary>
    /// Text input whose background is rendered dynamically (not baked into the dialog's
    /// static texture) and which restores the outer clip scissor after vanilla's
    /// RenderInteractiveElements disables GlScissorFlag.
    /// </summary>
    private sealed class ClippedTextInput : GuiElementTextInput
    {
        private LoadedTexture _backgroundTexture;

        public ClippedTextInput(
            ICoreClientAPI capi,
            ElementBounds bounds,
            Action<string> onTextChanged,
            CairoFont font)
            : base(capi, bounds, onTextChanged, font)
        {
            _backgroundTexture = new LoadedTexture(capi);
        }

        public override void ComposeElements(Context ctxStatic, ImageSurface surfaceStatic)
        {
            Bounds.CalcWorldBounds();
            int w = Math.Max(1, (int)Math.Ceiling(Bounds.OuterWidth));
            int h = Math.Max(1, (int)Math.Ceiling(Bounds.OuterHeight));
            using var surface = new ImageSurface(Format.Argb32, w, h);
            using var ctx = genContext(surface);
            ctx.Translate(-Bounds.drawX, -Bounds.drawY);
            Font.SetupContext(ctx);
            base.ComposeTextElements(ctx, surface);
            generateTexture(surface, ref _backgroundTexture);
        }

        public override void RenderInteractiveElements(float deltaTime)
        {
            if (_backgroundTexture.TextureId > 0)
            {
                api.Render.Render2DTexturePremultipliedAlpha(
                    _backgroundTexture.TextureId,
                    Bounds.renderX,
                    Bounds.renderY,
                    _backgroundTexture.Width,
                    _backgroundTexture.Height);
            }
            if (!IsFullyInsideOuterClip()) return;
            base.RenderInteractiveElements(deltaTime);
            RestoreOuterScissor();
        }

        private bool IsFullyInsideOuterClip()
        {
            if (api.Render.ScissorStack.Count == 0) return true;
            ElementBounds? clip = api.Render.ScissorStack.Peek();
            if (clip == null) return true;
            const double epsilon = 0.5;
            return Bounds.renderX >= clip.renderX - epsilon &&
                   Bounds.renderY >= clip.renderY - epsilon &&
                   Bounds.renderX + Bounds.OuterWidth <= clip.renderX + clip.OuterWidth + epsilon &&
                   Bounds.renderY + Bounds.OuterHeight <= clip.renderY + clip.OuterHeight + epsilon;
        }

        private void RestoreOuterScissor()
        {
            if (api.Render.ScissorStack.Count > 0)
            {
                ElementBounds top = api.Render.ScissorStack.Peek();
                api.Render.PopScissor();
                api.Render.PushScissor(top);
            }
            else
            {
                api.Render.GlScissorFlag(false);
            }
        }

        public override void Dispose()
        {
            _backgroundTexture.Dispose();
            base.Dispose();
        }
    }

    /// <summary>
    /// Number input counterpart of <see cref="ClippedTextInput"/>; its background and
    /// +/- button faces are drawn from an owned texture so they scroll/clip correctly.
    /// </summary>
    private sealed class ClippedNumberInput : GuiElementNumberInput
    {
        private LoadedTexture _backgroundTexture;

        public ClippedNumberInput(
            ICoreClientAPI capi,
            ElementBounds bounds,
            Action<string> onTextChanged,
            CairoFont font)
            : base(capi, bounds, onTextChanged, font)
        {
            _backgroundTexture = new LoadedTexture(capi);
        }

        public override void ComposeElements(Context ctxStatic, ImageSurface surfaceStatic)
        {
            Bounds.CalcWorldBounds();
            int w = Math.Max(1, (int)Math.Ceiling(Bounds.OuterWidth));
            int h = Math.Max(1, (int)Math.Ceiling(Bounds.OuterHeight));
            using var surface = new ImageSurface(Format.Argb32, w, h);
            using var ctx = genContext(surface);
            ctx.Translate(-Bounds.drawX, -Bounds.drawY);
            Font.SetupContext(ctx);
            base.ComposeTextElements(ctx, surface);
            generateTexture(surface, ref _backgroundTexture);
        }

        public override void RenderInteractiveElements(float deltaTime)
        {
            if (_backgroundTexture.TextureId > 0)
            {
                api.Render.Render2DTexturePremultipliedAlpha(
                    _backgroundTexture.TextureId,
                    Bounds.renderX,
                    Bounds.renderY,
                    _backgroundTexture.Width,
                    _backgroundTexture.Height);
            }
            if (!IsFullyInsideOuterClip()) return;
            base.RenderInteractiveElements(deltaTime);
            if (api.Render.ScissorStack.Count > 0)
            {
                ElementBounds top = api.Render.ScissorStack.Peek();
                api.Render.PopScissor();
                api.Render.PushScissor(top);
            }
            else
            {
                api.Render.GlScissorFlag(false);
            }
        }

        private bool IsFullyInsideOuterClip()
        {
            if (api.Render.ScissorStack.Count == 0) return true;
            ElementBounds? clip = api.Render.ScissorStack.Peek();
            if (clip == null) return true;
            const double epsilon = 0.5;
            return Bounds.renderX >= clip.renderX - epsilon &&
                   Bounds.renderY >= clip.renderY - epsilon &&
                   Bounds.renderX + Bounds.OuterWidth <= clip.renderX + clip.OuterWidth + epsilon &&
                   Bounds.renderY + Bounds.OuterHeight <= clip.renderY + clip.OuterHeight + epsilon;
        }

        public override void Dispose()
        {
            _backgroundTexture.Dispose();
            base.Dispose();
        }
    }

    /// <summary>
    /// Dropdown whose background is dynamic and that renders inside the scrolling
    /// panel's clip (DrawOrder 0.0) rather than after the clip closes (vanilla 0.5).
    /// </summary>
    private sealed class ClippedDropDown : GuiElementDropDown
    {
        private LoadedTexture _backgroundTexture;

        public override double DrawOrder => 0.0;

        public ClippedDropDown(
            ICoreClientAPI capi,
            string[] values,
            string[] names,
            int selectedIndex,
            SelectionChangedDelegate onSelectionChanged,
            ElementBounds bounds,
            CairoFont font)
            : base(capi, values, names, selectedIndex, onSelectionChanged, bounds, font, multiSelect: false)
        {
            _backgroundTexture = new LoadedTexture(capi);

            GuiElementListMenu oldMenu = listMenu;
            ElementBounds menuBounds = bounds
                .ForkChildOffseted(0 - bounds.fixedX, 0 - bounds.fixedY)
                .WithAlignment(EnumDialogArea.None);
            var clippedMenu = new ClippedListMenu(
                capi,
                values,
                names,
                selectedIndex,
                HandleSelection,
                menuBounds,
                font,
                multiSelect: false)
            {
                HoveredIndex = selectedIndex
            };
            listMenu = clippedMenu;
            oldMenu.Dispose();
        }

        private void HandleSelection(string newValue, bool selected)
        {
            onSelectionChanged?.Invoke(newValue, selected);
            SetSelectedIndex(listMenu.SelectedIndex);
        }

        public override void ComposeElements(Context ctxStatic, ImageSurface surfaceStatic)
        {
            Bounds.CalcWorldBounds();
            int w = Math.Max(1, (int)Math.Ceiling(Bounds.OuterWidth));
            int h = Math.Max(1, (int)Math.Ceiling(Bounds.OuterHeight));
            using var surface = new ImageSurface(Format.Argb32, w, h);
            using var ctx = genContext(surface);
            ctx.Translate(-Bounds.drawX, -Bounds.drawY);
            base.ComposeElements(ctx, surface);
            generateTexture(surface, ref _backgroundTexture);
        }

        public override void RenderInteractiveElements(float deltaTime)
        {
            if (_backgroundTexture.TextureId > 0)
            {
                api.Render.Render2DTexturePremultipliedAlpha(
                    _backgroundTexture.TextureId,
                    Bounds.renderX,
                    Bounds.renderY,
                    _backgroundTexture.Width,
                    _backgroundTexture.Height);
            }
            base.RenderInteractiveElements(deltaTime);
        }

        public override void Dispose()
        {
            _backgroundTexture.Dispose();
            base.Dispose();
        }
    }

    /// <summary>
    /// List menu whose popup and scrollbar are clipped by intersecting with the active
    /// outer scissor via stacking PushScissor calls (vanilla's push replaces the clip and
    /// its GlScissorFlag toggling can leak outside the container).
    /// </summary>
    private sealed class ClippedListMenu : GuiElementListMenu
    {
        public ClippedListMenu(
            ICoreClientAPI capi,
            string[] values,
            string[] names,
            int selectedIndex,
            SelectionChangedDelegate onSelectionChanged,
            ElementBounds bounds,
            CairoFont font,
            bool multiSelect)
            : base(capi, values, names, selectedIndex, onSelectionChanged, bounds, font, multiSelect)
        {
        }

        public override void RenderInteractiveElements(float deltaTime)
        {
            if (!expanded) return;

            double num = Scale * RuntimeEnv.GUIScale;
            api.Render.PushScissor(visibleBounds, stacking: true);
            api.Render.Render2DTexture(
                dropDownTexture.TextureId,
                (int)Bounds.renderX,
                (int)Bounds.renderY + (int)Bounds.InnerHeight - (int)scrollOffY,
                (int)expandedBoxWidth,
                (int)expandedBoxHeight,
                310f);
            if (HoveredIndex >= 0)
            {
                api.Render.Render2DTexturePremultipliedAlpha(
                    hoverTexture.TextureId,
                    (int)Bounds.renderX + 1,
                    (int)(Bounds.renderY + Bounds.InnerHeight +
                           unscaledLineHeight * num * HoveredIndex -
                           (int)scrollOffY + 1.0),
                    (double)(int)expandedBoxWidth - GuiElement.scaled(10.0),
                    (double)(int)unscaledLineHeight * num - 2.0,
                    311f);
            }
            api.Render.PopScissor();

            api.Render.PushScissor(visibleBounds, stacking: true);
            api.Render.GlPushMatrix();
            api.Render.GlTranslate(0f, 0f, 200f);
            api.Render.Render2DTexturePremultipliedAlpha(
                scrollbarTexture.TextureId,
                (int)visibleBounds.renderX,
                (int)visibleBounds.renderY,
                scrollbarTexture.Width,
                scrollbarTexture.Height,
                316f);
            scrollbar.Bounds.WithParent(Bounds);
            scrollbar.Bounds.absFixedY = Bounds.InnerHeight;
            scrollbar.RenderInteractiveElements(deltaTime);
            api.Render.GlPopMatrix();
            api.Render.PopScissor();
        }
    }

    /// <summary>
    /// Vanilla-styled horizontal slider that does not touch ScissorStack, so it works cleanly
    /// inside BeginClip/EndClip scroll viewports.
    /// </summary>
    private sealed class SettingSliderElement : GuiElementControl
    {
        private readonly SystemUITheme _theme;
        private readonly Vec4f _disabledTint;
        private readonly int _min;
        private readonly int _max;
        private readonly Action<int> _onChanged;
        private int _value;
        private bool _dragging;
        private LoadedTexture _trackTexture;
        private LoadedTexture _thumbTexture;

        public SettingSliderElement(
            ICoreClientAPI capi,
            SystemUITheme theme,
            ElementBounds bounds,
            int min,
            int max,
            int value,
            Action<int> onChanged)
            : base(capi, bounds)
        {
            _theme = theme;
            _disabledTint = new Vec4f(1f, 1f, 1f, theme.DisabledOpacity);
            _min = min;
            _max = Math.Max(min + 1, max);
            _value = Math.Clamp(value, _min, _max);
            _onChanged = onChanged;
            _trackTexture = new LoadedTexture(capi);
            _thumbTexture = new LoadedTexture(capi);
        }

        public void SetValue(int value)
        {
            _value = Math.Clamp(value, _min, _max);
        }

        public override void ComposeElements(Context ctxStatic, ImageSurface surfaceStatic)
        {
            Bounds.CalcWorldBounds();
            int w = Math.Max(16, (int)Math.Ceiling(Bounds.InnerWidth));
            int h = Math.Max(12, (int)Math.Ceiling(Bounds.InnerHeight));
            int trackH = Math.Max(6, (int)Math.Round(scaled(6)));
            int trackY = (h - trackH) / 2;

            using (var surface = new ImageSurface(Format.Argb32, w, h))
            using (var ctx = new Context(surface))
            {
                RoundRectangle(ctx, 0, trackY, w, trackH, 2);
                _theme.SliderTrack.Apply(ctx);
                ctx.Fill();
                EmbossRoundRectangleElement(ctx, 0, trackY, w, trackH, true, 1, 2);
                generateTexture(surface, ref _trackTexture);
            }

            int thumbW = Math.Max(10, (int)Math.Round(scaled(10)));
            int thumbH = Math.Max(14, h - 2);
            using (var surface = new ImageSurface(Format.Argb32, thumbW, thumbH))
            using (var ctx = new Context(surface))
            {
                RoundRectangle(ctx, 0, 0, thumbW, thumbH, 2);
                ctx.SetSourceRGBA(
                    GuiStyle.DialogDefaultBgColor[0] * _theme.SliderThumbBrightness,
                    GuiStyle.DialogDefaultBgColor[1] * _theme.SliderThumbBrightness,
                    GuiStyle.DialogDefaultBgColor[2] * _theme.SliderThumbBrightness,
                    1.0);
                ctx.Fill();
                EmbossRoundRectangleElement(ctx, 0, 0, thumbW, thumbH, false, 2, 2);
                generateTexture(surface, ref _thumbTexture);
            }
        }

        public override void RenderInteractiveElements(float deltaTime)
        {
            if (_trackTexture.TextureId > 0)
            {
                Vec4f? tint = Enabled ? null : _disabledTint;
                api.Render.Render2DTexturePremultipliedAlpha(
                    _trackTexture.TextureId,
                    (float)Bounds.renderX,
                    (float)Bounds.renderY,
                    _trackTexture.Width,
                    _trackTexture.Height,
                    50f,
                    tint);
            }

            if (_thumbTexture.TextureId > 0)
            {
                double t = (_value - _min) / (double)(_max - _min);
                float usableW = Math.Max(1f, (float)Bounds.InnerWidth - _thumbTexture.Width);
                float thumbX = (float)(Bounds.renderX + t * usableW);
                float thumbY = (float)(Bounds.renderY + (Bounds.InnerHeight - _thumbTexture.Height) * 0.5);
                Vec4f? tint = Enabled ? null : _disabledTint;
                api.Render.Render2DTexturePremultipliedAlpha(
                    _thumbTexture.TextureId,
                    thumbX,
                    thumbY,
                    _thumbTexture.Width,
                    _thumbTexture.Height,
                    52f,
                    tint);
            }
        }

        public override void OnMouseDownOnElement(ICoreClientAPI api, MouseEvent args)
        {
            if (!Enabled) return;
            _dragging = true;
            UpdateFromMouseX(args.X);
            args.Handled = true;
        }

        public override void OnMouseMove(ICoreClientAPI api, MouseEvent args)
        {
            if (!_dragging || !Enabled) return;
            UpdateFromMouseX(args.X);
            args.Handled = true;
        }

        public override void OnMouseUp(ICoreClientAPI api, MouseEvent args)
        {
            _dragging = false;
        }

        private void UpdateFromMouseX(int mouseX)
        {
            double pad = _thumbTexture.Width * 0.5;
            double usable = Math.Max(1.0, Bounds.InnerWidth - _thumbTexture.Width);
            double t = Math.Clamp((mouseX - Bounds.renderX - pad) / usable, 0.0, 1.0);
            int next = Math.Clamp((int)Math.Round(_min + t * (_max - _min)), _min, _max);
            if (next != _value)
            {
                _value = next;
                _onChanged(_value);
            }
        }

        public override void Dispose()
        {
            _trackTexture.Dispose();
            _thumbTexture.Dispose();
            base.Dispose();
        }
    }

    /// <summary>
    /// Renders a mod's PNG logo preserving its aspect ratio (contain fit), or falls back to
    /// centered initials when the texture is unavailable.
    /// </summary>
    private sealed class SettingLogoElement : GuiElement
    {
        private readonly string? _logoAssetPath;
        private readonly string _displayName;
        private readonly SystemUITheme _theme;
        private LoadedTexture _texture;
        private bool _hasTexture;
        private LoadedTexture? _fallbackTextTexture;

        public SettingLogoElement(
            ICoreClientAPI capi,
            string? logoAssetPath,
            string displayName,
            SystemUITheme theme,
            ElementBounds bounds)
            : base(capi, bounds)
        {
            _logoAssetPath = logoAssetPath;
            _displayName = displayName;
            _theme = theme;
            _texture = new LoadedTexture(capi);
        }

        public override void ComposeElements(Context ctxStatic, ImageSurface surfaceStatic)
        {
            Bounds.CalcWorldBounds();
            _hasTexture = false;
            _fallbackTextTexture?.Dispose();
            _fallbackTextTexture = null;

            // Owned texture: load the bitmap ourselves instead of GetOrLoadTexture(ref),
            // which hands back the shared asset cache texture. Disposing that shared
            // texture on recompose/reopen left every later logo blank. Here we only
            // ever dispose the private copy created in this element.
            _texture.Dispose();
            _texture = new LoadedTexture(api);

            if (!string.IsNullOrWhiteSpace(_logoAssetPath))
            {
                var asset = new AssetLocation(_logoAssetPath);
                IAsset? logoAsset = api.Assets.TryGet(asset);
                if (logoAsset == null)
                {
                    api.Logger.Warning(
                        $"[SeraphSettingLib] Logo asset not found for '{_displayName}': {asset}");
                }
                else
                {
                    try
                    {
                        using BitmapRef bmp = logoAsset.ToBitmap(api);
                        if (bmp == null)
                        {
                            api.Logger.Warning(
                                $"[SeraphSettingLib] Logo asset is not a bitmap for '{_displayName}': {asset}");
                        }
                        else
                        {
                            api.Render.LoadTexture(bmp, ref _texture, true, 0, true);
                            _hasTexture = _texture.TextureId > 0 && _texture.Width > 0 && _texture.Height > 0;
                            if (!_hasTexture)
                            {
                                api.Logger.Warning(
                                    $"[SeraphSettingLib] Logo texture failed to load for '{_displayName}': {asset} " +
                                    $"(TextureId={_texture.TextureId}, { _texture.Width}x{_texture.Height}).");
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        api.Logger.Warning(
                            $"[SeraphSettingLib] Failed to load logo for '{_displayName}': {asset} ({ex.Message})");
                    }
                }
            }

            if (!_hasTexture)
            {
                string initials = GetInitials(_displayName);
                _fallbackTextTexture = api.Gui.TextTexture.GenTextTexture(
                    initials,
                    _theme.Font(_theme.MutedColor, detail: false, bold: true));
            }
        }

        public override void RenderInteractiveElements(float deltaTime)
        {
            if (_hasTexture && _texture.TextureId > 0)
            {
                double scale = Math.Min(Bounds.InnerWidth / _texture.Width, Bounds.InnerHeight / _texture.Height);
                float drawW = (float)(_texture.Width * scale);
                float drawH = (float)(_texture.Height * scale);
                float drawX = (float)(Bounds.renderX + (Bounds.InnerWidth - drawW) * 0.5);
                float drawY = (float)(Bounds.renderY + (Bounds.InnerHeight - drawH) * 0.5);
                api.Render.Render2DTexturePremultipliedAlpha(_texture.TextureId, drawX, drawY, drawW, drawH, 52f);
            }
            else if (_fallbackTextTexture is { TextureId: > 0 })
            {
                float drawX = (float)(Bounds.renderX + (Bounds.InnerWidth - _fallbackTextTexture.Width) * 0.5);
                float drawY = (float)(Bounds.renderY + (Bounds.InnerHeight - _fallbackTextTexture.Height) * 0.5);
                api.Render.Render2DTexturePremultipliedAlpha(
                    _fallbackTextTexture.TextureId,
                    drawX,
                    drawY,
                    _fallbackTextTexture.Width,
                    _fallbackTextTexture.Height,
                    52f);
            }
        }

        private static string GetInitials(string displayName)
        {
            string[] parts = displayName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            string initials = string.Concat(parts.Take(2).Select(p => char.ToUpperInvariant(p[0])));
            return string.IsNullOrEmpty(initials) ? "?" : initials;
        }

        public override void Dispose()
        {
            _texture.Dispose();
            _fallbackTextTexture?.Dispose();
            _fallbackTextTexture = null;
            base.Dispose();
        }
    }
}
