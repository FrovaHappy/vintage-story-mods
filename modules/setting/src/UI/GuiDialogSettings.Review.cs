using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using SystemUI;
using Vintagestory.API.Client;

namespace Modules.Setting;

public sealed partial class GuiDialogSettings
{
    private readonly Dictionary<string, int> _help = new();
    private bool _review;
    private int _reviewPage, _reviewPages;
    private readonly HashSet<string> _collapsed = [];
    private const int ReviewSize = 13;

    private static string ApplicationLabel(SettingApplication mode) => Text("apply-" + mode.ToString().ToLowerInvariant());
    private string ConfirmedStatus() => string.Join(" · ", new[] { Text("saved") }
        .Concat(_draft!.Workspace.ConfirmedActions.Select(ApplicationLabel)));

    private static string ShortLabel(string text, double width)
    {
        int length = Math.Max(3, (int)(width / 10) - 2);
        return text.Length <= length ? text : text[..(length - 1)] + "…";
    }

    private void ShowFocusedHelp()
    {
        if (_review || SingleComposer?.CurrentTabIndexElement is not { } current) return;
        foreach (var (id, index) in _help)
        {
            if (current != SingleComposer.GetElement("ctrl_" + id) && current != SingleComposer.GetElement("num_" + id)
                && current != SingleComposer.GetElement("slider_" + id)) continue;
            var tooltip = SingleComposer.GetHoverText("sharedTooltip");
            _activeTooltipText = _hoverTargets[index].Text;
            tooltip.SetNewText(_activeTooltipText);
            tooltip.SetFollowMouse(true);
            tooltip.SetVisible(true);
            return;
        }
    }

    private bool Travel(bool redo)
    {
        if (_draft != null && (redo ? _draft.Redo() : _draft.Undo()))
        {
            _statusKey = null;
            RefreshView();
        }
        return true;
    }

    private bool EndReview()
    {
        _review = false;
        RefreshView();
        return true;
    }

    private void ReviewPage(int delta)
    {
        int next = Math.Clamp(_reviewPage + delta, 0, _reviewPages - 1);
        if (next == _reviewPage) return;
        _reviewPage = next;
        RefreshView();
    }

    private void ComposeReview(GuiComposer composer, double top)
    {
        var draft = _draft!;
        var index = new SettingSearch();
        index.Add(SelectedModId, "", draft.Workspace.Schema, key => ModText(SelectedModId, key));
        var rows = ReviewTree.Build(index.Entries, draft, _collapsed);
        _reviewPages = Math.Max(1, (rows.Count + ReviewSize - 1) / ReviewSize);
        _reviewPage = Math.Min(_reviewPage, _reviewPages - 1);
        composer.AddStaticText($"{Text("review")}  ·  {draft.PendingCount()}", Theme.HighlightFont(),
            ElementBounds.Fixed(4, top, 442, 30));
        composer.AddStaticText(Text("configured"), Theme.MutedFont(), ElementBounds.Fixed(460, top + 4, 146, 28));
        composer.AddStaticText(Text("pending"), Theme.HighlightFont(detail: true), ElementBounds.Fixed(612, top + 4, 150, 28));
        if (rows.Count == 0) composer.AddStaticText(Text("no-changes"), Theme.BodyFont(), ElementBounds.Fixed(4, top + 60, 900, 36));
        int row = 0;
        foreach (var node in rows.Skip(_reviewPage * ReviewSize).Take(ReviewSize))
        {
            var entry = node.Entry;
            string id = entry.Field.EffectiveId;
            double y = top + 38 + row++ * 38;
            double x = 4 + node.Depth * 26;
            if (node.Branch is { } key)
            {
                composer.AddActionButton(_collapsed.Contains(key) ? "+" : "-", () =>
                {
                    if (!_collapsed.Add(key)) _collapsed.Remove(key);
                    RefreshView();
                    return true;
                }, ElementBounds.Fixed(x, y, 26, 26), "branch" + row);
            }
            string label = node.Branch == null ? node.Label : $"{node.Label}  ({node.Count})";
            string title = node.IsField || node.Diff != null
                ? entry.Path + " / " + entry.Label + node.Diff?.Path : node.Label;
            string help = ShortLabel(title, 3500).Replace('<', '‹').Replace('>', '›');
            if (node.Diff is { } diff)
            {
                static string Format(JToken? value) => value?.ToString(Formatting.None, []) ?? Text("absent");
                string before = Format(diff.Before);
                string after = Format(diff.After);
                if (draft.Inherited.Contains(id)) after = Text("inherit") + ": " + after;
                help += "\n" + SettingHelp.Property(Text("configured"), ShortLabel(before, 3500))
                    + "\n" + SettingHelp.Property(Text("pending"), ShortLabel(after, 3500), "#FFCD74");
                Cell(before, 460, 146, Theme.MutedFont());
                Cell(after, 612, 150, Theme.HighlightFont(detail: true, bold: false));
            }
            Cell(label, x + 32, (node.Diff == null ? 752 : 454) - x - 32,
                node.Branch != null ? Theme.HighlightFont(detail: node.Depth > 0) : Theme.DetailFont());

            void Cell(string text, double left, double width, CairoFont font)
            {
                var bounds = ElementBounds.Fixed(left, y + 4, width, 30);
                composer.AddStaticText(ShortLabel(text.ReplaceLineEndings(" "), width), font, bounds);
                _hoverTargets.Add(new(bounds, help, null));
            }

            if (!node.IsField) continue;
            composer.AddIconButton("right", _ =>
            {
                _review = false;
                OpenMod(SelectedModId, entry.Field);
            }, ElementBounds.Fixed(766, y, 34, 28), "jump" + row);
            if (!draft.IsReadOnly(id)) composer.AddActionButton(Text("revert"), () =>
            {
                if (draft.Revert(id)) _statusKey = null;
                RefreshView();
                return true;
            }, ElementBounds.Fixed(810, y, 150, 28), "revert" + row);
        }
        composer.AddActionButton(Text("back"), EndReview, ElementBounds.Fixed(0, top + 540, 154, 30), "backReview");
        if (_reviewPage > 0 && rows[_reviewPage * ReviewSize] is { Depth: > 0 } first)
        {
            string path = first.Entry.Path;
            if (!first.IsField && first.Diff != null) path += " / " + first.Entry.Label;
            var context = ElementBounds.Fixed(600, top + 544, 360, 28);
            composer.AddStaticText(ShortLabel(path, 360), Theme.MutedFont(), context);
            _hoverTargets.Add(new(context, path, null));
        }
        if (_reviewPage > 0) composer.AddIconButton("left", _ => ReviewPage(-1), ElementBounds.Fixed(370, top + 540, 32, 30));
        composer.AddStaticText($"{_reviewPage + 1} / {_reviewPages}", Theme.BodyFont(), ElementBounds.Fixed(425, top + 543, 128, 30));
        if (_reviewPage + 1 < _reviewPages) composer.AddIconButton("right", _ => ReviewPage(1), ElementBounds.Fixed(558, top + 540, 32, 30));
        composer.AddHoverText("", Theme.DetailFont(), 480, ElementBounds.Fixed(0, 0, 1, 1), "sharedTooltip");
    }
}
