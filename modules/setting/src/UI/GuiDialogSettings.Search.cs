using SystemUI;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;

namespace Modules.Setting;

public sealed partial class GuiDialogSettings
{
    private SearchPopup? _popup;
    private bool _consumeRelease;
    private readonly List<(SettingSearch Index, SettingsDraft Draft)> _indexes = [];
    private readonly List<(SearchResult Hit, bool ReadOnly)> _matches = [];
    private string? _searchLocale;
    private string _query = "";
    private SearchFilter _filter;
    private int _cursor;
    private bool _searching, _focusTarget;
    private string? _searchTarget;
    private (string Tab, string Sub, float Scroll, float Sidebar)? _searchOrigin;

    private void ResetSearch()
    {
        _searchOrigin = null;
        _searchTarget = null;
        _searching = _focusTarget = false;
        _consumeRelease = false;
        _indexes.Clear();
        _matches.Clear();
        _filter = SearchFilter.All;
        _query = "";
        _cursor = 0;
    }

    private bool ClearSearch()
    {
        if (_searchOrigin == null)
        {
            ResetSearch();
            SingleComposer.GetTextInput("query").SetValue("");
            return true;
        }
        if (_searchOrigin is { } origin)
            (_selectedTabId, _selectedSubTabId, _scrollPos, _sidebarScrollPos) = origin;
        _pendingScrollToId = null;
        ResetSearch();
        RefreshView();
        return true;
    }

    private void ComposeSearchBar(GuiComposer composer, double y)
    {
        double x = DialogWidth - SearchLayout.Width;
        var field = ElementBounds.Fixed(x, y, SearchLayout.Width - 184, 28);
        composer.AddTextInput(field, value =>
        {
            if (_composing || value == _query) return;
            _query = value;
            SubmitSearch();
        }, key: "query");
        var input = composer.GetTextInput("query");
        input.SetPlaceHolderText(Text("search-placeholder"));
        input.SetValue(_query);
        composer.AddActionButton(Text("search-clear"), ClearSearch,
            ElementBounds.Fixed(DialogWidth - 176, y, 176, 28), "clearSearch");
        _popup = new SearchPopup(this, field, ElementBounds.Fixed(x, y + 32, SearchLayout.Width,
            new SearchLayout(SearchLayout.PageSize, 0).Height));
        composer.AddInteractiveElement(_popup, "searchPopup");
        if (_searching) FindMatches();
    }

    private void FindMatches()
    {
        if (_indexes.Count == 0 || _searchLocale != Lang.CurrentLocale)
        {
            _indexes.Clear();
            _searchLocale = Lang.CurrentLocale;
            List<SettingsWorkspace> scope = _draft == null ? CollectWorkspaces() : [_draft.Workspace];
            foreach (var ws in scope)
            {
                var index = new SettingSearch();
                index.Add(ws.ModId, ws.DisplayName, ws.Schema, key => ModText(ws.ModId, key));
                // Browsing other mods must never replace their tracked drafts.
                _indexes.Add((index, _draft ?? ws.CreateDraft(track: false)));
            }
        }
        _matches.Clear();
        _hiddenResults = 0;
        foreach (var (index, draft) in _indexes)
            foreach (var hit in index.Find(_query, _filter, draft, _preferences))
            {
                if (!Shown(hit.Field)) { _hiddenResults++; continue; }
                _matches.Add((hit, draft.Workspace.IsSettingReadOnly(hit.Field)));
            }
        _cursor = Math.Clamp(_cursor, 0, Math.Max(0, _matches.Count - 1));
    }

    private void SubmitSearch()
    {
        _cursor = 0;
        _searching = SettingSearch.CanSearch(_query) || _filter == SearchFilter.Favorites && _query.Length == 0;
        if (_searching)
        {
            SingleComposer.GetHoverText("sharedTooltip")?.SetVisible(false);
            _activeTooltipText = null;
            FindMatches();
            _popup?.Invalidate();
        }
        else
        {
            _matches.Clear();
            _indexes.Clear();
            _filter = SearchFilter.All;
        }
    }

    private void MoveResult(int delta)
    {
        _cursor = Math.Clamp(_cursor + delta, 0, Math.Max(0, _matches.Count - 1));
    }

    private void SelectResult(int index)
    {
        var hit = _matches[index].Hit;
        OpenMod(hit.ModId, hit.Field);
    }

    public override void OnKeyDown(KeyEvent args)
    {
        if (_transfer != null) { base.OnKeyDown(args); return; }
        if (_review && (GlKeys)args.KeyCode is GlKeys.Left or GlKeys.Right)
        {
            args.Handled = true;
            ReviewPage(args.KeyCode == (int)GlKeys.Left ? -1 : 1);
            return;
        }
        if (!_searching && !_review && _discard == null && _globalAction == null && _json == null && _grid == null
            && _draft != null && args.CtrlPressed && (GlKeys)args.KeyCode is GlKeys.Z or GlKeys.Y
            && SingleComposer.CurrentTabIndexElement is not GuiElementEditableTextBase)
        {
            args.Handled = true;
            Travel(args.KeyCode == (int)GlKeys.Y);
            return;
        }
        if (_searching)
        {
            switch ((GlKeys)args.KeyCode)
            {
                case GlKeys.Up:
                case GlKeys.Down:
                    args.Handled = true;
                    MoveResult(args.KeyCode == (int)GlKeys.Up ? -1 : 1);
                    return;
                case GlKeys.Enter:
                    args.Handled = true;
                    if (_matches.Count > 0) SelectResult(_cursor);
                    return;
                case GlKeys.Tab:
                    args.Handled = true;
                    _filter = (SearchFilter)(((int)_filter + 1) % 5);
                    SubmitSearch();
                    return;
            }
        }
        base.OnKeyDown(args);
        if (args.KeyCode is (int)GlKeys.Tab or (int)GlKeys.Enter) _draft?.FinishEdit();
        if (!_searching) ShowFocusedHelp();
    }

    private void FocusSearch(GuiComposer composer)
    {
        if (_searching) composer.FocusElement(composer.GetTextInput("query").TabIndex);
        if (!_focusTarget) return;
        _focusTarget = false;
        var control = composer.GetElement("ctrl_" + _searchTarget) ?? composer.GetElement("num_" + _searchTarget);
        if (control is GuiElementControl { Enabled: true }) composer.FocusElement(control.TabIndex);
    }

    public override void OnMouseDown(MouseEvent args)
    {
        _draft?.FinishEdit();
        if (!_searching && args.Button == EnumMouseButton.Left && HoverAt(args.X, args.Y)?.Requirement is { } parent)
        {
            args.Handled = true;
            OpenMod(SelectedModId, parent);
            _consumeRelease = true;
            return;
        }
        if (!_searching || _popup == null || _popup.OverInput(args.X, args.Y))
        {
            base.OnMouseDown(args);
            return;
        }
        args.Handled = true;
        if (args.Button == EnumMouseButton.Left && !_popup.Click(args.X, args.Y))
            ClearSearch();
        _consumeRelease = true;
    }

    public override void OnMouseUp(MouseEvent args)
    {
        if (_consumeRelease)
        {
            _consumeRelease = false;
            args.Handled = true;
            return;
        }
        base.OnMouseUp(args);
    }
}
