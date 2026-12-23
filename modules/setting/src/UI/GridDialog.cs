using SystemUI;
using Vintagestory.API.Client;
using Vintagestory.API.Common;

namespace Modules.Setting;

internal sealed class GridDialog(ICoreClientAPI client, SystemUITheme theme, string title, SettingGrid model,
    string defaultValue, System.Func<string, bool> apply) : UiDialogBase(client, theme)
{
    private string query = "";
    private IconGrid? grid;
    protected override string ComposerKey => "seraphsettinglib_grid";
    protected override string DialogTitle => title;
    protected override double DialogWidth => GridLayout.Width;
    protected override double DialogHeight => 132 + new GridLayout(model.Visible.Length).Height;
    public override bool UnregisterOnClose => true;
    public override double DrawOrder => 0.2;
    public override bool CaptureAllInputs() => IsOpened();
    public override void OnMouseDown(MouseEvent args) { base.OnMouseDown(args); args.Handled = true; }
    public override void OnMouseUp(MouseEvent args) { base.OnMouseUp(args); args.Handled = true; }
    public override void OnMouseWheel(MouseWheelEventArgs args) => args.SetHandled(true);
    private string? hovered;
    public override void OnMouseMove(MouseEvent args)
    {
        base.OnMouseMove(args);
        args.Handled = true;
        var tooltip = SingleComposer.GetHoverText("sharedTooltip");
        string? text = grid?.Hover(args.X, args.Y);
        if (text != null && text != hovered) tooltip.SetNewText(text);
        hovered = text;
        tooltip.SetFollowMouse(true);
        tooltip.SetVisible(!string.IsNullOrEmpty(text));
    }

    protected override void OnComposed(GuiComposer composer)
    {
        hovered = null;
        var tooltip = composer.GetHoverText("sharedTooltip");
        tooltip.SetAutoDisplay(false);
        tooltip.SetVisible(false);
    }
    private static string Text(string key) => SettingLocalization.Get("seraphsettinglib", key);

    protected override void ComposeContent(GuiComposer composer, ElementBounds contentBounds)
    {
        double top = contentBounds.fixedY;
        int height = new GridLayout(model.Visible.Length).Height;
        ElementBounds Box(double x, double y, double w, double h = 30) => ElementBounds.Fixed(x, top + y, w, h);
        bool more = model.Groups.Length > 8;
        composer.AddTextInput(Box(0, 0, more ? 188 : 228), text => query = text, key: "gridQuery");
        composer.GetTextInput("gridQuery").SetValue(query);
        composer.AddActionButton(Text("grid-search"), () =>
        {
            model.Search(query);
            RefreshView();
            return true;
        }, Box(more ? 196 : 236, 0, 124), "gridSearch");
        if (more)
            composer.AddActionButton("›", () =>
            {
                int next = Math.Max(0, Array.IndexOf(model.Groups, model.Group)) / 8 * 8 + 8;
                model.Show(model.Groups[next < model.Groups.Length ? next : 0]);
                query = "";
                RefreshView();
                return true;
            }, Box(328, 0, 32), "nextGroup");

        void Select(string value)
        {
            model.Selected = value;
            composer.GetTextInput("gridValue").SetValue(value);
        }
        grid = new IconGrid(composer.Api, Box(0, 42, DialogWidth, height), model, Select, () =>
        {
            if (model.Group != null) query = "";
            RefreshView();
        });
        composer.AddInteractiveElement(grid, "grid");
        if (model.Visible.Length == 0)
            composer.AddStaticText(Text("grid-empty"), Theme.DetailFont(), Box(0, 42 + GridLayout.Top, DialogWidth, 40));
        int bottom = 52 + height;
        composer.AddTextInput(Box(0, bottom, 228), value => model.Selected = value, key: "gridValue");
        composer.GetTextInput("gridValue").SetValue(model.Selected);
        composer.AddActionButton(Text("grid-default"), () =>
        {
            Select(defaultValue);
            return true;
        }, Box(236, bottom, 124), "gridDefault");
        composer.AddActionButton(Text("cancel"), TryClose, Box(0, bottom + 46, 152, 34), "gridCancel");
        composer.AddActionButton(Text("grid-apply"), () =>
        {
            if (apply(model.Selected)) TryClose();
            return true;
        }, Box(160, bottom + 46, 200, 34), "gridApply");
        composer.AddHoverText("", Theme.DetailFont(), 300, ElementBounds.Fixed(0, 0, 1, 1), "sharedTooltip");
    }
}
