using Newtonsoft.Json;
using SystemUI;
using Vintagestory.API.Client;

namespace Modules.Setting;

public sealed partial class GuiDialogSettings
{
    private TransferView? _transfer;
    private sealed class TransferView(SettingAuthority authority)
    {
        internal readonly SettingAuthority Authority = authority;
        internal string Status = "";
        internal ProfilePlan? Plan;
        internal int Page;
    }

    private void BackFromTransfer()
    {
        if (_transfer?.Plan != null) _transfer = new(_transfer.Authority);
        else _transfer = null;
    }

    private void ComposeTransfer(GuiComposer c, double top, TransferView view)
    {
        var draft = _draft!;
        var scope = view.Authority;
        ElementBounds Box(double x, double y, double w) => ElementBounds.Fixed(x, top + y, w, 30);
        void Button(string key, double x, double y, double w, Action action) =>
            c.AddActionButton(Text(key), () => { action(); RefreshView(); return true; }, Box(x, y, w));
        void Label(string text, double x, double y, double width) =>
            c.AddStaticText(ShortLabel(text.ReplaceLineEndings(" "), width), Theme.BodyFont(), Box(x, y + 4, width));

        Button("back", 0, 0, 124, BackFromTransfer);
        Label(draft.Workspace.DisplayName + " / " + Text("transfer"), 140, 0, 475);
        foreach (var a in Enum.GetValues<SettingAuthority>())
        {
            if (!draft.ProfileFields(a).Any()) continue;
            string caption = Text(a == SettingAuthority.Client ? "profile-client" : "search-server");
            double x = a == SettingAuthority.Client ? 620 : 792;
            if (a == scope) c.AddStaticText(caption, Theme.HighlightFont(), Box(x + 12, 4, 154));
            else c.AddActionButton(caption, () => { _transfer = new(a); RefreshView(); return true; }, Box(x, 0, 166));
        }
        if (!draft.ProfileFields(scope).Any()) { Label(Text("read-only"), 0, 60, 900); return; }
        if (view.Plan is not { } plan)
        {
            Label(Text("transfer-export-help"), 40, 104, 880);
            Button("profile-export", 40, 152, 376, () =>
            {
                string json = draft.ExportSettings(scope);
                if (draft.Profile(json, scope).Error is { } error) { view.Status = Text("profile-error", error); return; }
                capi.Forms.SetClipboardText(json);
                view.Status = Text("profile-copied");
            });
            Label(Text("transfer-import-help"), 40, 254, 880);
            Button("profile-import", 40, 302, 376, () =>
            {
                var preview = draft.Profile(capi.Forms.GetClipboardText() ?? "", scope);
                if (preview.Error != null) view.Status = Text("profile-error", preview.Error);
                else if (preview.Changes.Count == 0) view.Status = Text("profile-match");
                else { view.Plan = preview; view.Page = 0; }
            });
            Label(view.Status, 40, 404, 880);
            return;
        }

        var rows = plan.Changes.SelectMany(change => SettingDiff.Compare(change.Before, change.After)
            .Select(diff => (change.Id, diff))).ToArray();
        int last = Math.Max(0, (rows.Length - 1) / 9);
        Label(Text("review") + $"  {view.Page + 1}/{last + 1}", 0, 48, 950);
        Label(Text("profile-info"), 0, 80, 950);
        Label(Text("profile-draft"), 380, 120, 270);
        Label(Text("profile-after"), 670, 120, 280);
        int y = 160;
        var labels = draft.ProfileFields(scope).ToDictionary(d => d.EffectiveId, GetLabel);
        foreach (var (id, diff) in rows.Skip(view.Page * 9).Take(9))
        {
            string path = labels.GetValueOrDefault(id, id) + diff.Path;
            string before = diff.Before?.ToString(Formatting.None, []) ?? Text("absent");
            string after = diff.After?.ToString(Formatting.None, []) ?? Text("absent");
            var bounds = Box(0, y + 4, 366);
            c.AddStaticText(ShortLabel(path, 366), Theme.DetailFont(), bounds);
            _hoverTargets.Add(new(bounds, SettingHelp.Property(ShortLabel(path, 2000).Replace('<', '‹').Replace('>', '›'),
                ShortLabel(before, 2200) + " -> " + ShortLabel(after, 2200)), null));
            Label(before, 380, y, 274);
            Label(after, 670, y, 286);
            y += 39;
        }
        c.AddHoverText("", Theme.DetailFont(), 420, Box(0, 0, 1), "sharedTooltip");
        Button("cancel", 0, 530, 178, BackFromTransfer);
        if (view.Page > 0) c.AddIconButton("left", _ => { view.Page--; RefreshView(); }, Box(422, 530, 34));
        if (view.Page < last) c.AddIconButton("right", _ => { view.Page++; RefreshView(); }, Box(494, 530, 34));
        Button("profile-apply", 630, 530, 326, () =>
        {
            if (_system.GetWorkspace(SelectedModId) == draft.Workspace && draft.ApplyProfile(plan))
            {
                _statusKey = null;
                _transfer = null;
            }
            else { view.Plan = null; view.Status = Text("profile-error", "revision"); }
        });
    }
}
