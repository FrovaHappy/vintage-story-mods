using Newtonsoft.Json.Linq;
using SystemUI;
using Vintagestory.API.Client;

namespace Modules.Setting;

public sealed partial class GuiDialogSettings
{
    private JsonDialog? _json;

    private void ComposeJsonButton(GuiComposer composer, SettingDescriptor field, JToken? token,
        double x, double y, double width, bool enabled)
    {
        string id = field.EffectiveId;
        int? levels = field.Editor?.Fields?.Values.FirstOrDefault(f => f.GroupByIndex)?.Length;
        int count = (token as JContainer)?.Count ?? 0;
        string summary = levels != null ? Text("json-levels", levels.Value)
            : count == 0 ? Text("json-empty") : Text("json-count", count);
        string verb = Text(enabled && field.Editor != null ? "json-edit" : "json-view");
        composer.AddActionButton(width >= 190 ? $"{summary} · {verb}" : verb, () =>
        {
            OpenJson(field);
            return true;
        }, ElementBounds.Fixed(x, y, width, 26), "ctrl_" + id);
    }

    private void OpenJson(SettingDescriptor field)
    {
        if (_json != null || _draft is not { } draft || !field.IsVisible) return;
        string id = field.EffectiveId;
        bool Active()
        {
            var activator = draft.Workspace.VisibleDescriptors.FirstOrDefault(d => d.SectionActivator
                && d.SectionId == field.SectionId && d.SubTabId == field.SubTabId && d.TabId == field.TabId);
            return activator == null || activator == field || GetBool(draft, activator.EffectiveId);
        }
        if (!Active()) return;
        var original = draft.GetValue(id).Token?.DeepClone() ?? JValue.CreateNull();
        long revision = draft.Workspace.ServerVersion;
        bool conflict = draft.Conflicts.Contains(id);
        bool changed = false;
        bool Apply(JToken value) => changed = _draft == draft && _system.GetWorkspace(SelectedModId) == draft.Workspace
            && revision == draft.Workspace.ServerVersion && conflict == draft.Conflicts.Contains(id)
            && JToken.DeepEquals(original, draft.GetValue(id).Token) && Active() && CanEdit(id)
            && Edit(id, SettingRawValue.From(value));

        string scope = Text("origin-" + draft.GetState(id).Origin.ToString().ToLowerInvariant());
        string title = $"{draft.Workspace.DisplayName} · {GetLabel(field)} · {scope}";
        SingleComposer.GetHoverText("sharedTooltip")?.SetVisible(false);
        var child = new JsonDialog(capi, Theme, title, SelectedModId, field, original, draft.IsReadOnly(id), Apply);
        _json = child;
        child.OnClosed += () =>
        {
            _json = null;
            child.Dispose();
            if (!IsOpened()) return;
            if (changed) RefreshView();
            capi.Gui.RequestFocus(this);
            if (SingleComposer.GetElement("ctrl_" + id) is { } button) SingleComposer.FocusElement(button.TabIndex);
            if (child.Reload && _draft?.Workspace.VisibleDescriptors.FirstOrDefault(d => d.EffectiveId == id) is { } current)
                OpenJson(current);
        };
        if (!child.TryOpen()) { _json = null; child.Dispose(); }
    }
}
