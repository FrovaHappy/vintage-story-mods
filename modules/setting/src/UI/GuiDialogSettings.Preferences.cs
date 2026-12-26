using SystemUI;
using Vintagestory.API.Client;

namespace Modules.Setting;

public sealed partial class GuiDialogSettings
{
    private readonly SettingPreferences _preferences;
    private int _hiddenResults;
    private T LoadLocal<T>(string path) where T : class, new()
    {
        try { return capi.LoadModConfig<T>(path) ?? new(); }
        catch (Exception e) { capi.Logger.Warning($"[Settings] {path}: {e.Message}"); return new(); }
    }

    private bool StoreLocal<T>(string path, T data) where T : class
    {
        try { capi.StoreModConfig(data, path); return true; }
        catch (Exception e) { capi.Logger.Warning($"[Settings] {path}: {e.Message}"); return false; }
    }

    private bool Shown(SettingDescriptor field) => !_preferences.Basic || !field.Advanced;
    private void SavePreferences() => StoreLocal("seraph-settings-ui.json", _preferences);
    private bool SwitchMode()
    {
        _preferences.Basic = !_preferences.Basic;
        SavePreferences();
        _scrollPos = _sidebarScrollPos = 0;
        _cursor = 0;
        RefreshView();
        return true;
    }

    private void ComposePreferences(GuiComposer composer, double y)
    {
        composer.AddActionButton(Text(_preferences.Basic ? "show-advanced" : "show-basic"), SwitchMode,
            ElementBounds.Fixed(0, y, 185, 28), "mode");
        composer.AddActionButton(Text("search-favorites"), () =>
        {
            _filter = SearchFilter.Favorites;
            SubmitSearch();
            return true;
        }, ElementBounds.Fixed(192, y, 158, 28), "favorites");
        if (_draft is not { } draft) return;
        if (draft.Workspace.VisibleDescriptors.Any(d => !draft.Workspace.IsSettingReadOnly(d)))
            composer.AddActionButton(Text("transfer"), () =>
            {
                _transfer = new(draft.ProfileFields(SettingAuthority.Client).Any() ? SettingAuthority.Client : SettingAuthority.Server);
                RefreshView();
                return true;
            }, ElementBounds.Fixed(357, y, 224, 28), "transfer");
        if (!_preferences.Basic) return;
        var hidden = draft.Workspace.VisibleDescriptors.Where(d => d.Advanced).ToArray();
        int pending = hidden.Count(d => draft.IsPending(d.EffectiveId));
        RichTextComponentBase[] Count() => new UiRichTextBuilder(capi, Theme)
            .Localized("seraphsettinglib:advanced-pending", Theme.DetailFont(), pending).Build();
        composer.AddRichTextBlock(Count(), ElementBounds.Fixed(593, y + 4, 363, 26), "hiddenCount");
        _updateState.Add(() =>
        {
            int next = hidden.Count(d => draft.IsPending(d.EffectiveId));
            if (next == pending) return;
            pending = next;
            composer.UpdateRichTextBlock("hiddenCount", Count());
        });
    }
}
