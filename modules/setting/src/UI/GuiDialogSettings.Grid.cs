using SystemUI;
using Vintagestory.API.Client;

namespace Modules.Setting;

public sealed partial class GuiDialogSettings
{
    private readonly Dictionary<string, SettingGridChoice[]> _catalogs = new();
    private GridDialog? _grid;

    private void ComposeGridButton(GuiComposer composer, SettingDescriptor field, string value,
        double x, double y, double width, bool enabled)
    {
        string id = field.EffectiveId;
        string catalog = string.IsNullOrEmpty(field.GridKey) ? id : field.GridKey;
        if (!_catalogs.TryGetValue(catalog, out var choices))
        {
            try { choices = field.Grid!(); }
            catch (Exception e)
            {
                SettingLog.Write("Settings", $"Cannot load grid {catalog}: {e.Message}");
                choices = [];
            }
            _catalogs[catalog] = choices;
        }

        bool Open()
        {
            if (!enabled || _grid != null || !CanEdit(id)) return true;
            var section = _draft!.Workspace.Schema.Sections.FirstOrDefault(s =>
                s.Id == field.SectionId && s.TabId == field.TabId && s.SubTabId == field.SubTabId);
            string title = GetLabel(field);
            if (section != null) title = ModText(SelectedModId, section.LabelKey) + " · " + title;
            bool changed = false;
            var draft = _draft;
            SingleComposer.GetHoverText("sharedTooltip")?.SetVisible(false);
            var child = new GridDialog(capi, Theme, title, new SettingGrid(choices, value),
                GetCurrentText(field, field.DefaultRaw), selected =>
                    changed = _draft == draft && CanEdit(id) && Edit(id, SettingRawValue.From(selected)));
            _grid = child;
            child.OnClosed += () =>
            {
                _grid = null;
                child.Dispose();
                if (!IsOpened()) return;
                if (changed) RefreshView();
                capi.Gui.RequestFocus(this);
            };
            child.TryOpen();
            return true;
        }

        string key = "ctrl_" + id;
        var choice = choices.FirstOrDefault(c => c.Value == value);
        if (choice != null)
        {
            composer.AddIconButton(choice.Icon, _ => Open(), ElementBounds.Fixed(x, y, 26, 26), key + "_preview");
            if (!enabled) _disabledControlKeys.Add(key + "_preview");
            x += 32;
            width -= 32;
        }
        string caption = choice == null && value == GetCurrentText(field, field.DefaultRaw) ? Text("grid-choose") :
            choice is { Label.Length: > 0 } ? choice.Label : value;
        if (caption.Length > 15) caption = caption[..14];
        composer.AddActionButton(caption + "  …", Open, ElementBounds.Fixed(x, y, width, 26), key);
        if (!enabled) _disabledControlKeys.Add(key);
    }
}
