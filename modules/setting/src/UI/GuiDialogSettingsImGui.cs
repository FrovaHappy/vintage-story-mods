using System.Globalization;
using System.Numerics;
using System.Reflection;
using System.Text;
using ImGuiNET;
using Newtonsoft.Json.Linq;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using VSImGui.API;

namespace Modules.Setting;

/// <summary>
/// ImGui (VSImGui) settings window: mod cards home screen, grouped sidebar and a
/// schema-driven settings editor operating on a draft of the effective settings layer.
/// The VSImGui default style already matches the vanilla look, so no custom style is pushed.
/// </summary>
public sealed class GuiDialogSettingsImGui : ImGuiDialogWindow
{
    private static readonly Vector4 AccentColor = new(0.85f, 0.64f, 0.36f, 1f);
    private static readonly Vector4 PositiveColor = new(0.45f, 0.88f, 0.45f, 1f);
    private static readonly Vector4 HighlightColor = new(0.98f, 0.87f, 0.48f, 1f);
    private static readonly Vector4 MutedColor = new(0.70f, 0.70f, 0.68f, 1f);
    private static readonly Vector4 NeutralColor = new(0.90f, 0.90f, 0.88f, 1f);
    private static readonly Vector4 DirtyColor = new(0.95f, 0.55f, 0.25f, 1f);

    private const float SidebarWidth = 220f;
    private const float FooterHeight = 40f;

    private static readonly AssetLocation GlobeIconAsset = new("seraphsettinglib:icons/world.svg");
    private static readonly AssetLocation InfoIconAsset = new("seraphsettinglib:icons/info-square.svg");
    private static readonly AssetLocation ResetIconAsset = new("seraphsettinglib:icons/book-2.svg");

    private readonly SettingModuleRuntime _system;
    private readonly ICoreClientAPI _capi;
    private readonly ImGuiTextureCache _imageCache;
    private string _selectedTabId = string.Empty;
    private string _selectedSubTabId = string.Empty;
    private SettingsDraft? _draft;
    private string? _pendingScrollToId;
    private bool _confirmDiscard;
    private bool _forceClose;
    private bool _discardPopupRequested;
    private string? _statusKey;
    private bool _placed;
    private string? _hoveredCardModId;
    private readonly Dictionary<string, byte[]> _textBuffers = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _textKnown = new(StringComparer.OrdinalIgnoreCase);
    public string SelectedModId { get; private set; } = string.Empty;

    /// <summary>VSImGui keeps <c>Opened</c> protected; expose it for the runtime.</summary>
    public bool IsOpened() => Opened;

    public GuiDialogSettingsImGui(ICoreClientAPI capi, SettingModuleRuntime system)
        : base(capi, SettingLocalization.Get("seraphsettinglib", "dialog-title"), "seraphsettinglib_settings", false, ImGuiWindowFlags.NoCollapse)
    {
        _capi = capi;
        _system = system;
        // VSImGui 1.2.7 declares GrabMouse with private accessors, so its backing field is
        // the only route. With GrabMouse=false the VSImGui host dialog stays HUD-type and
        // ClientMain.UpdateFreeMouse keeps MouseGrabbed=true: cursor hidden and ImGui receives
        // no mouse input at all. GrabMouse=true makes the host a Dialog-type dialog with
        // PrefersUngrabbedMouse=true, which is exactly what frees the cursor for ImGui.
        typeof(ImGuiDialogBase).GetField("<GrabMouse>k__BackingField", BindingFlags.NonPublic | BindingFlags.Instance)
            ?.SetValue(this, true);
        _imageCache = new ImGuiTextureCache(capi);
    }

    public void PrepareToOpen()
    {
        SelectedModId = string.Empty;
        _selectedTabId = string.Empty;
        _selectedSubTabId = string.Empty;
        _draft = null;
        _pendingScrollToId = null;
        _confirmDiscard = false;
        _statusKey = null;
        ClearTextBuffers();
    }

    public void RefreshFromExternal()
    {
        if (!Opened) return;
        if (!string.IsNullOrEmpty(SelectedModId))
        {
            SettingsWorkspace? workspace = _system.GetWorkspace(SelectedModId);
            if (workspace == null)
            {
                SelectedModId = string.Empty;
                _draft = null;
            }
            else if (_draft == null || !_draft.IsDirty)
            {
                _draft = workspace.CreateDraft();
                ClearTextBuffers();
            }
        }
        // ImGui redraws every frame, so no recompose is needed.
    }

    protected override bool OnClose()
    {
        if (_draft is { IsDirty: true } && !_forceClose)
        {
            _confirmDiscard = true;
            return false;
        }
        return true;
    }

    private bool HasOpenedVanillaDialog()
    {
        List<GuiDialog> opened = _capi.Gui.OpenedGuis;
        if (opened == null) return false;
        foreach (GuiDialog dialog in opened)
        {
            if (dialog == null || dialog.DialogType != EnumDialogType.Dialog) continue;
            // VSImGui's own host dialog must not count as a vanilla dialog.
            if (dialog.GetType().FullName == "VSImGui.VSImGuiDialog") continue;
            return true;
        }
        return false;
    }

    private void ForceCloseDiscarding()
    {
        _forceClose = true;
        _confirmDiscard = false;
        _discardPopupRequested = false;
        DiscardAndReturnHome();
        Close();
        _forceClose = false;
    }

    protected override bool OnDraw()
    {
        // A vanilla dialog (inventory, character, containers...) takes over input
        // while open: close this window so ImGui does not capture its clicks
        // (Alt-freecursor cannot help because the capture happens at ImGui level).
        if (HasOpenedVanillaDialog())
        {
            ForceCloseDiscarding();
            return true;
        }

        PlaceWindowOnce();
        PushVanillaStyle();

        if (!string.IsNullOrEmpty(SelectedModId))
        {
            SettingsWorkspace? workspace = _system.GetWorkspace(SelectedModId);
            if (workspace == null)
            {
                SelectedModId = string.Empty;
                _draft = null;
                DrawHome();
            }
            else
            {
                DrawSettings(workspace);
            }
        }
        else
        {
            DrawHome();
        }

        DrawDiscardModal();
        PopVanillaStyle();
        return true;
    }

    // Vanilla-window look (creative inventory frame): warm browns, recessed dark
    // inset panels/frames, cream check/slider accents. This refines the VSImGui
    // vanilla defaultstyle; it never applies ImGui's dark style.
    private const int VanillaStyleColorCount = 24;
    private const int VanillaStyleVarCount = 8;

    private static void PushVanillaStyle()
    {
        static Vector4 C(float r, float g, float b) => new(r, g, b, 1f);

        ImGui.PushStyleColor(ImGuiCol.WindowBg, C(0.20f, 0.155f, 0.105f));
        ImGui.PushStyleColor(ImGuiCol.ChildBg, C(0.13f, 0.10f, 0.07f));
        ImGui.PushStyleColor(ImGuiCol.PopupBg, C(0.16f, 0.125f, 0.09f));
        ImGui.PushStyleColor(ImGuiCol.Border, C(0.45f, 0.35f, 0.22f));
        ImGui.PushStyleColor(ImGuiCol.FrameBg, C(0.09f, 0.07f, 0.05f));
        ImGui.PushStyleColor(ImGuiCol.FrameBgHovered, C(0.12f, 0.09f, 0.06f));
        ImGui.PushStyleColor(ImGuiCol.FrameBgActive, C(0.14f, 0.11f, 0.07f));
        ImGui.PushStyleColor(ImGuiCol.TitleBg, C(0.17f, 0.13f, 0.09f));
        ImGui.PushStyleColor(ImGuiCol.TitleBgActive, C(0.20f, 0.155f, 0.105f));
        ImGui.PushStyleColor(ImGuiCol.TitleBgCollapsed, C(0.17f, 0.13f, 0.09f));
        ImGui.PushStyleColor(ImGuiCol.ScrollbarBg, C(0.12f, 0.09f, 0.06f));
        ImGui.PushStyleColor(ImGuiCol.ScrollbarGrab, C(0.40f, 0.31f, 0.20f));
        ImGui.PushStyleColor(ImGuiCol.ScrollbarGrabHovered, C(0.48f, 0.37f, 0.24f));
        ImGui.PushStyleColor(ImGuiCol.ScrollbarGrabActive, C(0.55f, 0.42f, 0.27f));
        ImGui.PushStyleColor(ImGuiCol.CheckMark, C(0.92f, 0.86f, 0.70f));
        ImGui.PushStyleColor(ImGuiCol.SliderGrab, C(0.85f, 0.72f, 0.48f));
        ImGui.PushStyleColor(ImGuiCol.SliderGrabActive, C(0.92f, 0.80f, 0.55f));
        ImGui.PushStyleColor(ImGuiCol.Button, C(0.35f, 0.27f, 0.18f));
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, C(0.43f, 0.33f, 0.22f));
        ImGui.PushStyleColor(ImGuiCol.ButtonActive, C(0.28f, 0.21f, 0.14f));
        ImGui.PushStyleColor(ImGuiCol.Header, C(0.30f, 0.23f, 0.15f));
        ImGui.PushStyleColor(ImGuiCol.HeaderHovered, C(0.36f, 0.28f, 0.18f));
        ImGui.PushStyleColor(ImGuiCol.HeaderActive, C(0.42f, 0.33f, 0.22f));
        ImGui.PushStyleColor(ImGuiCol.Separator, C(0.40f, 0.31f, 0.20f));

        ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, 2f);
        ImGui.PushStyleVar(ImGuiStyleVar.ChildBorderSize, 1.5f);
        ImGui.PushStyleVar(ImGuiStyleVar.FrameBorderSize, 1f);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowRounding, 2f);
        ImGui.PushStyleVar(ImGuiStyleVar.ChildRounding, 2f);
        ImGui.PushStyleVar(ImGuiStyleVar.FrameRounding, 2f);
        ImGui.PushStyleVar(ImGuiStyleVar.PopupRounding, 3f);
        ImGui.PushStyleVar(ImGuiStyleVar.GrabRounding, 2f);
    }

    private static void PopVanillaStyle()
    {
        ImGui.PopStyleVar(VanillaStyleVarCount);
        ImGui.PopStyleColor(VanillaStyleColorCount);
    }

    private void PlaceWindowOnce()
    {
        if (_placed) return;
        ImGuiViewportPtr viewport = ImGui.GetMainViewport();
        Vector2 workPos = viewport.WorkPos;
        Vector2 workSize = viewport.WorkSize;
        float width = Math.Min(920f, Math.Max(480f, workSize.X - 40f));
        float height = Math.Min(640f, Math.Max(420f, workSize.Y - 40f));
        ImGui.SetNextWindowSize(new Vector2(width, height), ImGuiCond.Once);
        ImGui.SetNextWindowPos(workPos + workSize * 0.5f, ImGuiCond.Always, new Vector2(0.5f, 0.5f));
        _placed = true;
    }

    private void DrawHome()
    {
        ImGui.TextColored(HighlightColor, Text("home-title"));
        ImGui.Dummy(new Vector2(0, 6));

        List<SettingsWorkspace> workspaces = CollectWorkspaces();
        if (workspaces.Count == 0)
        {
            ImGui.TextDisabled(Text("empty"));
            return;
        }

        if (!ImGui.BeginChild("##homeScroll", new Vector2(0, 0), false))
        {
            ImGui.EndChild();
            return;
        }

        const float cardW = 280f;
        const float cardH = 252f;
        const float gap = 20f;
        float availW = ImGui.GetContentRegionAvail().X;
        int perRow = Math.Max(1, (int)Math.Floor((availW + gap) / (cardW + gap)));
        float rowW = perRow * cardW + (perRow - 1) * gap;
        float originX = ImGui.GetCursorPosX() + Math.Max(0, (availW - rowW) / 2f);
        float rowY = ImGui.GetCursorPosY() + 6f;
        _hoveredCardModId = null;

        for (int i = 0; i < workspaces.Count; i++)
        {
            SettingsWorkspace ws = workspaces[i];
            int col = i % perRow;
            int row = i / perRow;
            if (col == 0 && row > 0) rowY += cardH + gap;
            float x = originX + col * (cardW + gap);

            ImGui.PushID(ws.ModId);
            ImGui.SetCursorPos(new Vector2(x, rowY));
            if (DrawModCard(ws, cardW, cardH))
            {
                OpenMod(ws.ModId);
            }
            ImGui.PopID();
        }

        ImGui.EndChild();
    }

    private bool DrawModCard(SettingsWorkspace ws, float cardW, float cardH)
    {
        bool wasHovered = string.Equals(_hoveredCardModId, ws.ModId, StringComparison.OrdinalIgnoreCase);
        if (wasHovered) ImGui.PushStyleColor(ImGuiCol.Border, AccentColor);
        if (!ImGui.BeginChild("##card", new Vector2(cardW, cardH), true))
        {
            ImGui.EndChild();
            if (wasHovered) ImGui.PopStyleColor();
            return false;
        }

        // The click target must live INSIDE the card child and be submitted first:
        // an overlay button in the parent window never receives hover because the
        // child window sits on top of it in ImGui's window stack.
        ImGui.SetCursorPos(new Vector2(0, 0));
        bool clicked = ImGui.InvisibleButton("##openCard", new Vector2(cardW, cardH));
        if (ImGui.IsItemHovered())
        {
            _hoveredCardModId = ws.ModId;
            ImGui.SetTooltip(Text("dialog-title"));
        }

        const float logoSize = 158f;
        float logoX = (cardW - logoSize) / 2f;
        ImGui.SetCursorPos(new Vector2(logoX, 14));
        bool logoDrawn = !string.IsNullOrWhiteSpace(ws.LogoAsset)
            && ImGuiImage.DrawPng(_capi, _imageCache, new AssetLocation(ws.LogoAsset), new Vector2(logoSize, logoSize));
        if (logoDrawn)
        {
            // DrawPng already advanced the cursor by the logo box.
        }
        else
        {
            string initials = GetInitials(ws.DisplayName);
            float tw = ImGui.CalcTextSize(initials).X;
            float th = ImGui.CalcTextSize(initials).Y;
            ImGui.SetCursorPos(new Vector2(logoX + Math.Max(0, (logoSize - tw) / 2f), 14 + Math.Max(0, (logoSize - th) / 2f)));
            ImGui.TextColored(MutedColor, initials);
            ImGui.SetCursorPos(new Vector2(logoX, 14 + logoSize));
            ImGui.Dummy(new Vector2(logoSize, 0));
        }

        ImGui.SetCursorPos(new Vector2(ImGui.GetCursorPosX(), 14 + logoSize + 14));
        float nw = ImGui.CalcTextSize(ws.DisplayName).X;
        ImGui.SetCursorPosX(Math.Max(0, (cardW - nw) / 2f));
        ImGui.TextColored(AccentColor, ws.DisplayName);

        ImGui.EndChild();
        if (wasHovered) ImGui.PopStyleColor();
        return clicked;
    }

    private static string GetInitials(string displayName)
    {
        string[] parts = displayName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var sb = new StringBuilder();
        foreach (string part in parts)
        {
            if (sb.Length >= 2) break;
            sb.Append(char.ToUpperInvariant(part[0]));
        }
        return sb.Length == 0 ? "?" : sb.ToString();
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

    private void OpenMod(string modId)
    {
        SettingsWorkspace? workspace = _system.GetWorkspace(modId);
        if (workspace == null) return;
        SelectedModId = modId;
        _draft = workspace.CreateDraft();
        _confirmDiscard = false;
        _statusKey = null;
        ClearTextBuffers();
        SelectDefaultTab(workspace);
    }

    private void DiscardAndReturnHome()
    {
        SelectedModId = string.Empty;
        _selectedTabId = string.Empty;
        _selectedSubTabId = string.Empty;
        _draft = null;
        _confirmDiscard = false;
        _statusKey = null;
        _pendingScrollToId = null;
        ClearTextBuffers();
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
        _pendingScrollToId = _selectedSubTabId;
    }

    private void DrawSettings(SettingsWorkspace workspace)
    {
        _draft ??= workspace.CreateDraft();

        if (ImGui.Button("<", new Vector2(30, 26)))
        {
            if (_draft is { IsDirty: true }) _confirmDiscard = true;
            else DiscardAndReturnHome();
        }
        if (ImGui.IsItemHovered()) ImGui.SetTooltip(Text("back"));
        ImGui.SameLine();
        ImGui.TextColored(AccentColor, workspace.DisplayName);
        ImGui.Dummy(new Vector2(0, 4));

        float bodyH = Math.Max(120f, ImGui.GetContentRegionAvail().Y - FooterHeight);
        DrawSidebar(workspace, bodyH);
        ImGui.SameLine();
        DrawRightPanel(workspace, bodyH);

        ImGui.Separator();
        DrawFooter(workspace);
    }

    private void DrawSidebar(SettingsWorkspace workspace, float bodyH)
    {
        // Full-height index with no scrollbar of its own (the panel flows underneath it).
        if (!ImGui.BeginChild("##sidebar", new Vector2(SidebarWidth, bodyH), false, ImGuiWindowFlags.NoScrollbar))
        {
            ImGui.EndChild();
            return;
        }

        foreach (SettingTab tab in workspace.Schema.Tabs.OrderBy(t => t.Order))
        {
            bool tabSelected = string.Equals(tab.Id, _selectedTabId, StringComparison.OrdinalIgnoreCase);
            ImGui.TextColored(tabSelected ? HighlightColor : NeutralColor, ModText(SelectedModId, tab.LabelKey));
            ImGui.Dummy(new Vector2(0, 2));

            foreach (SettingSubTab subTab in workspace.Schema.SubTabs
                         .Where(st => string.Equals(st.TabId, tab.Id, StringComparison.OrdinalIgnoreCase))
                         .OrderBy(st => st.Order))
            {
                bool selected = tabSelected && string.Equals(subTab.Id, _selectedSubTabId, StringComparison.OrdinalIgnoreCase);
                ImGui.SetCursorPosX(ImGui.GetCursorPosX() + 14f);
                if (selected) ImGui.PushStyleColor(ImGuiCol.Text, AccentColor);
                string label = ModText(SelectedModId, subTab.LabelKey);
                if (ImGui.Selectable(label, selected))
                {
                    _selectedTabId = tab.Id;
                    _selectedSubTabId = subTab.Id;
                    _pendingScrollToId = subTab.Id;
                }
                if (selected) ImGui.PopStyleColor();
            }
            ImGui.Dummy(new Vector2(0, 6));
        }

        ImGui.EndChild();
    }

    private void DrawRightPanel(SettingsWorkspace workspace, float bodyH)
    {
        if (!ImGui.BeginChild("##panel", new Vector2(0, bodyH), false))
        {
            ImGui.EndChild();
            return;
        }

        // All settings are shown in one scrollable document flow; the sidebar acts as a
        // quick-anchor index that scrolls this panel to the clicked subtab.
        var schema = workspace.Schema;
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

        string? lastTabId = null;
        foreach ((SettingTab? tab, SettingSubTab? subTab, string tabId, string subTabId) in pairs)
        {
            List<SettingDescriptor> pairDescriptors = workspace.VisibleDescriptors
                .Where(d => string.Equals(d.SubTabId ?? string.Empty, subTabId, StringComparison.OrdinalIgnoreCase) &&
                            (tab == null || string.Equals(d.TabId ?? string.Empty, tab.Id, StringComparison.OrdinalIgnoreCase)))
                .OrderBy(d => d.Order)
                .ToList();
            if (pairDescriptors.Count == 0) continue;

            // Sidebar anchor target.
            ImGui.Dummy(new Vector2(0, 0));
            if (!string.IsNullOrEmpty(_pendingScrollToId) &&
                string.Equals(_pendingScrollToId, subTabId, StringComparison.OrdinalIgnoreCase))
            {
                ImGui.SetScrollHereY(0f);
                _pendingScrollToId = null;
            }

            string? tabHeadingText = null;
            if (tab != null && !string.Equals(lastTabId, tab.Id, StringComparison.OrdinalIgnoreCase))
            {
                if (lastTabId != null) ImGui.Dummy(new Vector2(0, 10));
                tabHeadingText = ModText(SelectedModId, tab.LabelKey);
                ImGui.TextColored(AccentColor, tabHeadingText);
                ImGui.Dummy(new Vector2(0, 4));
                lastTabId = tab.Id;
            }
            if (subTab != null)
            {
                string subLabel = ModText(SelectedModId, subTab.LabelKey);
                // Skip the subtab heading when it repeats the tab heading right above it.
                if (!string.Equals(subLabel.Trim(), tabHeadingText?.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    ImGui.TextColored(HighlightColor, subLabel);
                    ImGui.Dummy(new Vector2(0, 4));
                }
            }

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
            sections = sections.OrderBy(s => s.Order).ToList();

            foreach ((string sectionId, string sectionLabelKey, _) in sections)
            {
                List<SettingDescriptor> sectionDescriptors = pairDescriptors
                    .Where(d => string.Equals(d.SectionId, sectionId, StringComparison.OrdinalIgnoreCase))
                    .ToList();
                if (sectionDescriptors.Count == 0) continue;

                SettingDescriptor? activator = sectionDescriptors.FirstOrDefault(d => d.SectionActivator);
                bool sectionEnabled = activator == null || !activator.IsVisible || GetBool(_draft!, activator.EffectiveId);

                string sectionLabel = ModText(SelectedModId, sectionLabelKey);
                // Skip the section heading when it repeats the subtab heading right above it
                // (providers whose subtabs and sections share ids/labels would show it twice).
                bool duplicateSubtitle = subTab != null &&
                    string.Equals(sectionLabel.Trim(), ModText(SelectedModId, subTab.LabelKey).Trim(), StringComparison.OrdinalIgnoreCase);
                if (!duplicateSubtitle)
                {
                    ImGui.TextColored(HighlightColor, sectionLabel);
                    ImGui.Dummy(new Vector2(0, 4));
                }

                float availW = ImGui.GetContentRegionAvail().X;
                float boxH = 14f;
                foreach (SettingDescriptor d in sectionDescriptors)
                {
                    // DrawRow advances the cursor by row height + 4px, plus a 6px top offset.
                    boxH += EstimateRowHeight(d, Math.Max(120f, availW - 24f)) + 4f;
                }
                boxH += 12f; // bottom padding so rows never clip inside the fixed-height box

                if (ImGui.BeginChild("##sectionBox_" + tabId + "_" + subTabId + "_" + sectionId, new Vector2(0, boxH), true, ImGuiWindowFlags.NoScrollbar))
                {
                    ImGui.SetCursorPosY(ImGui.GetCursorPosY() + 6f);
                    foreach (SettingDescriptor descriptor in sectionDescriptors)
                    {
                        bool isActivator = ReferenceEquals(descriptor, activator);
                        DrawRow(descriptor, sectionEnabled, isActivator);
                    }
                }
                ImGui.EndChild();
                ImGui.Dummy(new Vector2(0, 10));
            }
        }

        _pendingScrollToId = null;
        ImGui.EndChild();
    }

    private float EstimateRowHeight(SettingDescriptor descriptor, float innerWidth)
    {
        const float labelW = 250f;
        string label = GetLabel(descriptor);
        float labelH = ImGui.CalcTextSize(label, labelW).Y;
        return Math.Max(36f, labelH + 12f);
    }

    private void DrawRow(SettingDescriptor descriptor, bool sectionEnabled, bool isActivator)
    {
        string id = descriptor.EffectiveId;
        bool readOnly = _draft!.IsReadOnly(id);
        bool readable = isActivator || sectionEnabled;
        bool enabled = readable && !readOnly;
        bool isCodec = descriptor.PrimitiveKind == SettingPrimitiveKind.Codec;
        string label = GetLabel(descriptor);

        float startX = ImGui.GetCursorPosX();
        float startY = ImGui.GetCursorPosY();
        float innerRight = startX + Math.Max(0f, ImGui.GetContentRegionAvail().X);
        float labelX = startX + 36f;
        const float labelW = 250f;
        float controlX = labelX + labelW + 10f;
        const float resetW = 34f;
        const float globeW = 34f;
        const float gap = 6f;
        float resetX = innerRight - resetW;
        float globeX = resetX - gap - globeW;
        float controlW = Math.Max(120f, (isCodec ? resetX : globeX) - gap - controlX);

        // Help button: documentation-style tooltip on hover, info icon as button face.
        ImGui.SetCursorPos(new Vector2(startX + 2f, startY + 6f));
        ImGui.Button("##help_" + id, new Vector2(30, 24));
        Vector2 helpMin = ImGui.GetItemRectMin();
        Vector2 helpMax = ImGui.GetItemRectMax();
        if (ImGui.IsItemHovered())
        {
            string help = GetHelp(descriptor);
            if (!string.IsNullOrWhiteSpace(help)) ImGui.SetTooltip(help.Replace("%", "%%"));
        }
        ImGuiImage.DrawSvgRect(_capi, _imageCache, InfoIconAsset, helpMin, helpMax, MutedColor);

        // Label.
        ImGui.SetCursorPos(new Vector2(labelX, startY + 8f));
        ImGui.PushTextWrapPos(labelX + labelW);
        if (enabled) ImGui.Text(label);
        else ImGui.TextColored(MutedColor, label);
        ImGui.PopTextWrapPos();

        // Control.
        ImGui.SetCursorPos(new Vector2(controlX, startY + 8f));
        if (!readable)
        {
            ImGui.TextColored(MutedColor, "—");
        }
        else
        {
            DrawControl(descriptor, controlW, enabled);
        }

        if (!isCodec)
        {
            bool globeEditable = enabled && _draft.Workspace.Environment == SettingsEnvironment.Singleplayer &&
                                 descriptor.SupportsWorldOverride;
            bool globeActive = _draft.IsGlobeActive(id);

            ImGui.SetCursorPos(new Vector2(globeX, startY + 8f));
            ImGui.BeginDisabled(!globeEditable);
            if (ImGui.Button("##globe_" + id, new Vector2(globeW, 26)))
            {
                if (_draft.PromoteToGlobal(id)) _statusKey = "saved";
            }
            Vector2 globeMin = ImGui.GetItemRectMin();
            Vector2 globeMax = ImGui.GetItemRectMax();
            bool globeHovered = ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled);
            if (globeHovered) ImGui.SetTooltip(Text("globe"));
            Vector4 globeColor = globeEditable ? (globeActive ? PositiveColor : NeutralColor) : MutedColor;
            if (!ImGuiImage.DrawSvgRect(_capi, _imageCache, GlobeIconAsset, globeMin, globeMax, globeColor))
            {
                DrawGlobeIcon(globeColor);
            }
            ImGui.EndDisabled();

            bool isDefault = IsDefaultValue(descriptor);
            ImGui.SetCursorPos(new Vector2(resetX, startY + 8f));
            ImGui.BeginDisabled(!enabled);
            if (ImGui.Button("##reset_" + id, new Vector2(resetW, 26)))
            {
                _draft.ResetToDefault(id);
            }
            Vector2 resetMin = ImGui.GetItemRectMin();
            Vector2 resetMax = ImGui.GetItemRectMax();
            bool resetHovered = ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled);
            if (resetHovered) ImGui.SetTooltip(Text("reset-tooltip"));
            Vector4 resetColor = enabled && !isDefault ? DirtyColor : MutedColor;
            if (!ImGuiImage.DrawSvgRect(_capi, _imageCache, ResetIconAsset, resetMin, resetMax, resetColor))
            {
                DrawResetIcon(resetColor);
            }
            ImGui.EndDisabled();
        }

        float rowH = EstimateRowHeight(descriptor, innerRight - startX);

        ImGui.SetCursorPos(new Vector2(startX, startY + rowH + 4f));
    }

    // Fallbacks for when the SVG icon assets are unavailable: the VSImGui fonts lack the
    // ●/○/≈ glyphs (they render as '?'), so these draw the icons with the window draw list
    // over empty-face buttons.
    private void DrawGlobeIcon(Vector4 color)
    {
        Vector2 min = ImGui.GetItemRectMin();
        Vector2 max = ImGui.GetItemRectMax();
        Vector2 c = (min + max) * 0.5f;
        uint col = ImGui.ColorConvertFloat4ToU32(color);
        var dl = ImGui.GetWindowDrawList();
        dl.AddCircle(c, 7.5f, col, 24, 1.4f);
        dl.AddLine(new Vector2(c.X - 7.5f, c.Y), new Vector2(c.X + 7.5f, c.Y), col, 1f);
        dl.AddLine(new Vector2(c.X, c.Y - 7.5f), new Vector2(c.X, c.Y + 7.5f), col, 1f);
    }

    private void DrawResetIcon(Vector4 color)
    {
        Vector2 min = ImGui.GetItemRectMin();
        Vector2 max = ImGui.GetItemRectMax();
        Vector2 c = (min + max) * 0.5f;
        uint col = ImGui.ColorConvertFloat4ToU32(color);
        var dl = ImGui.GetWindowDrawList();
        const float halfW = 9f;
        for (int r = 0; r < 2; r++)
        {
            float y0 = c.Y + (r == 0 ? -3f : 3f);
            Vector2 prev = new Vector2(c.X - halfW, y0);
            for (int i = 1; i <= 10; i++)
            {
                float t = i / 10f;
                float x = c.X - halfW + 2f * halfW * t;
                float y = y0 + MathF.Sin(t * MathF.PI * 2f) * 2.2f;
                var p = new Vector2(x, y);
                dl.AddLine(prev, p, col, 1.4f);
                prev = p;
            }
        }
    }

    private void DrawControl(SettingDescriptor descriptor, float width, bool enabled)
    {
        string id = descriptor.EffectiveId;
        SettingRawValue current = _draft!.GetValue(id);
        float startX = ImGui.GetCursorPosX();

        ImGui.BeginDisabled(!enabled);
        try
        {
            switch (descriptor.PrimitiveKind)
            {
                case SettingPrimitiveKind.Bool:
                {
                    ImGui.SetCursorPosX(startX + Math.Max(0f, width - 26f));
                    bool v = GetBool(_draft, id);
                    if (ImGui.Checkbox("##" + id, ref v) && CanEdit(id))
                    {
                        _draft.SetValue(id, SettingRawValue.From(v));
                    }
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
                    ImGui.SetNextItemWidth(width);
                    if (ImGui.Combo("##" + id, ref idx, values, values.Length) && CanEdit(id))
                    {
                        _draft.SetValue(id, SettingRawValue.From(values[idx]));
                    }
                    break;
                }

                case SettingPrimitiveKind.Int:
                {
                    int min = (int)Math.Ceiling(descriptor.PrimitiveConstraints.Min ?? 0);
                    int max = (int)Math.Floor(descriptor.PrimitiveConstraints.Max ?? 100);
                    if (max <= min) max = min + 1;
                    int v = Math.Clamp(GetInt(current), min, max);
                    float sliderW = Math.Max(60f, width - 96f);
                    ImGui.SetNextItemWidth(sliderW);
                    if (ImGui.SliderInt("##slider_" + id, ref v, min, max) && CanEdit(id))
                    {
                        _draft.SetValue(id, SettingRawValue.From(v));
                    }
                    ImGui.SameLine();
                    ImGui.SetNextItemWidth(88f);
                    int nv = Math.Clamp(GetInt(_draft.GetValue(id)), min, max);
                    if (ImGui.InputInt("##" + id, ref nv) && CanEdit(id))
                    {
                        _draft.SetValue(id, SettingRawValue.From(nv));
                    }
                    break;
                }

                case SettingPrimitiveKind.Float:
                {
                    double min = descriptor.PrimitiveConstraints.Min ?? 0;
                    double max = descriptor.PrimitiveConstraints.Max ?? 100;
                    if (max <= min) max = min + 1;
                    float fv = (float)Math.Clamp(GetDouble(current), min, max);
                    float sliderW = Math.Max(60f, width - 96f);
                    ImGui.SetNextItemWidth(sliderW);
                    if (ImGui.SliderFloat("##slider_" + id, ref fv, (float)min, (float)max, "%.4g") && CanEdit(id))
                    {
                        _draft.SetValue(id, SettingRawValue.From((double)fv));
                    }
                    ImGui.SameLine();
                    ImGui.SetNextItemWidth(88f);
                    float nf = (float)GetDouble(_draft.GetValue(id));
                    if (ImGui.InputFloat("##" + id, ref nf) && CanEdit(id))
                    {
                        _draft.SetValue(id, SettingRawValue.From((double)nf));
                    }
                    break;
                }

                case SettingPrimitiveKind.String:
                case SettingPrimitiveKind.StringList:
                case SettingPrimitiveKind.StringSet:
                {
                    DrawTextControl(descriptor, width);
                    break;
                }

                default:
                    ImGui.TextDisabled(Text("complex"));
                    break;
            }
        }
        finally
        {
            ImGui.EndDisabled();
        }
    }

    private void DrawTextControl(SettingDescriptor descriptor, float width)
    {
        string id = descriptor.EffectiveId;
        string currentText = GetCurrentText(descriptor, _draft!.GetValue(id));
        byte[] buffer = GetTextBuffer(id, currentText);

        ImGui.SetNextItemWidth(width);
        bool changed = ImGui.InputText("##" + id, buffer, (uint)buffer.Length, ImGuiInputTextFlags.EnterReturnsTrue);
        bool deactivated = ImGui.IsItemDeactivatedAfterEdit();
        if ((changed || deactivated) && CanEdit(id))
        {
            CommitText(descriptor, buffer);
        }
    }

    private byte[] GetTextBuffer(string id, string currentText)
    {
        if (_textBuffers.TryGetValue(id, out byte[]? buffer))
        {
            if (!_textKnown.TryGetValue(id, out string? known) || !string.Equals(known, currentText, StringComparison.Ordinal))
            {
                SeedBuffer(buffer, currentText);
                _textKnown[id] = currentText;
            }
            return buffer;
        }

        buffer = new byte[1024];
        SeedBuffer(buffer, currentText);
        _textBuffers[id] = buffer;
        _textKnown[id] = currentText;
        return buffer;
    }

    private static void SeedBuffer(byte[] buffer, string text)
    {
        Array.Clear(buffer);
        byte[] bytes = Encoding.UTF8.GetBytes(text ?? string.Empty);
        Array.Copy(bytes, buffer, Math.Min(bytes.Length, buffer.Length - 1));
    }

    private void CommitText(SettingDescriptor descriptor, byte[] buffer)
    {
        string id = descriptor.EffectiveId;
        string text = Encoding.UTF8.GetString(buffer).TrimEnd('\0');
        string currentText = GetCurrentText(descriptor, _draft!.GetValue(id));
        if (string.Equals(text, currentText, StringComparison.Ordinal))
        {
            _textKnown[id] = currentText;
            return;
        }

        if (_draft.SetValue(id, SettingRawValue.From(text)))
        {
            string normalized = GetCurrentText(descriptor, _draft.GetValue(id));
            SeedBuffer(buffer, normalized);
            _textKnown[id] = normalized;
        }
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

    private void DrawFooter(SettingsWorkspace workspace)
    {
        float y = ImGui.GetCursorPosY();
        if (!IsFullyEditable(workspace))
        {
            ImGui.TextDisabled(Text("read-only"));
        }
        else if (_statusKey != null)
        {
            ImGui.TextColored(HighlightColor, Text(_statusKey));
        }

        const float btnW = 140f;
        const float btnH = 30f;
        const float spacing = 8f;
        float startX = Math.Max(0f, ImGui.GetWindowWidth() - 20f - 2 * btnW - spacing);

        ImGui.SetCursorPos(new Vector2(startX, y));
        if (ImGui.Button(Text("reset-all"), new Vector2(btnW, btnH)))
        {
            if (_draft != null)
            {
                _draft.ResetAll();
                ClearTextBuffers();
            }
        }
        ImGui.SameLine();
        if (ImGui.Button(Text("save"), new Vector2(btnW, btnH)))
        {
            if (_draft != null)
            {
                var result = _system.SaveDraftAndSync(_draft);
                _statusKey = result.Success ? "saved" : "invalid";
            }
        }

        ImGui.SetCursorPosY(y + btnH + 4f);
    }

    private void DrawDiscardModal()
    {
        if (!_confirmDiscard) return;

        if (!_discardPopupRequested)
        {
            ImGui.OpenPopup("##discardPopup");
            _discardPopupRequested = true;
        }

        bool open = true;
        if (ImGui.BeginPopupModal("##discardPopup", ref open, ImGuiWindowFlags.AlwaysAutoResize))
        {
            ImGui.TextColored(HighlightColor, Text("discard-title"));
            ImGui.TextWrapped(Text("discard-text"));
            ImGui.Dummy(new Vector2(0, 8));

            if (ImGui.Button(Text("discard-confirm"), new Vector2(160, 30)))
            {
                _confirmDiscard = false;
                _discardPopupRequested = false;
                _forceClose = true;
                DiscardAndReturnHome();
                ImGui.CloseCurrentPopup();
                Close();
                _forceClose = false;
            }
            ImGui.SameLine();
            if (ImGui.Button(Text("cancel"), new Vector2(140, 30)))
            {
                _confirmDiscard = false;
                _discardPopupRequested = false;
                ImGui.CloseCurrentPopup();
            }

            ImGui.EndPopup();
        }

        if (!open)
        {
            _confirmDiscard = false;
            _discardPopupRequested = false;
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _imageCache.Dispose();
            ClearTextBuffers();
        }
        base.Dispose(disposing);
    }

    private void ClearTextBuffers()
    {
        _textBuffers.Clear();
        _textKnown.Clear();
    }

    private static bool IsFullyEditable(SettingsWorkspace workspace)
    {
        return workspace.VisibleDescriptors.All(d => !workspace.IsSettingReadOnly(d));
    }

    private bool CanEdit(string id)
    {
        return _draft != null && !_draft.IsReadOnly(id);
    }

    private bool IsDefaultValue(SettingDescriptor descriptor)
    {
        try
        {
            JToken current = _draft!.GetValue(descriptor.EffectiveId).Token ?? JValue.CreateNull();
            return JToken.DeepEquals(current, descriptor.SerializeDefaultToken());
        }
        catch
        {
            return true;
        }
    }

    private string GetLabel(SettingDescriptor descriptor)
    {
        return string.IsNullOrWhiteSpace(descriptor.LabelKey)
            ? descriptor.JsonKey
            : ModText(SelectedModId, descriptor.LabelKey);
    }

    private string GetHelp(SettingDescriptor descriptor)
    {
        return string.IsNullOrWhiteSpace(descriptor.HelpKey)
            ? string.Empty
            : ModText(SelectedModId, descriptor.HelpKey);
    }

    private static string Text(string key, params object[] args) => SettingLocalization.Get("seraphsettinglib", key, args);

    private static string ModText(string modId, string key, params object[] args) =>
        SettingLocalization.GetOrFallback(modId, key, key, args);

    private static bool GetBool(SettingsDraft draft, string id)
    {
        JToken? token = draft.GetValue(id).Token;
        return token != null && token.Type == JTokenType.Boolean && token.Value<bool>();
    }

    private static int GetInt(SettingRawValue raw)
    {
        try
        {
            return raw.Token?.Value<int>() ?? 0;
        }
        catch
        {
            return 0;
        }
    }

    private static double GetDouble(SettingRawValue raw)
    {
        try
        {
            return raw.Token?.Value<double>() ?? 0;
        }
        catch
        {
            return 0;
        }
    }
}
