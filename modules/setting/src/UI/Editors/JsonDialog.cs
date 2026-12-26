using Newtonsoft.Json.Linq;
using SystemUI;
using Vintagestory.API.Client;
using Vintagestory.API.Common;

namespace Modules.Setting;

internal sealed partial class JsonDialog : UiDialogBase
{
    private readonly SettingDescriptor descriptor;
    private readonly JsonEditSession edit;
    private readonly JsonContract contract;
    private JsonContractPanel? panel;
    private readonly System.Func<JToken, bool> apply;
    private readonly bool locked;
    private readonly bool compatible;
    private List<string> pages;
    private int page;
    private sealed record DocumentState(string[] Pages, int Page);
    private readonly EditHistory<DocumentState> history = new();
    private DocumentState? typing;
    private DocumentState Snapshot() => new(pages.ToArray(), page);

    private void Remember(DocumentState before, bool merge = false)
    {
        var after = Snapshot();
        if (before.Pages.SequenceEqual(after.Pages))
        {
            if (merge) history.RemoveLast();
            typing = null;
            return;
        }
        static int Size(DocumentState state) => state.Pages.Sum(p => 40 + p.Length * 2);
        history.Push(before, after, Size(before) + Size(after), merge);
    }

    private void ChangePage(string value)
    {
        if (value == pages[page]) return;
        bool merge = typing != null;
        typing ??= Snapshot();
        pages[page] = value;
        Remember(typing, merge);
    }

    private void Travel(bool redo)
    {
        typing = null;
        if (!history.Move(redo, out var state)) return;
        pages = state.Pages.ToList();
        page = state.Page;
        message = "";
        RefreshView();
        ui.FocusElement(ui.GetElement("document").TabIndex);
    }

    public override void OnKeyDown(KeyEvent args)
    {
        if (picker != null)
        {
            if (PickerKey((GlKeys)args.KeyCode)) args.Handled = true;
            else base.OnKeyDown(args);
            return;
        }
        if (args.CtrlPressed && (GlKeys)args.KeyCode is GlKeys.Z or GlKeys.Y)
        {
            args.Handled = true;
            if (!locked && !discard && preview == null) Travel(args.KeyCode == (int)GlKeys.Y);
            return;
        }
        if (args.KeyCode == (int)GlKeys.Enter) typing = null;
        base.OnKeyDown(args);
    }
    private bool discard, stale, closing;
    private (JToken Candidate, List<string> Pages, int Page)? preview;
    private string message = "";
    private double top;
    private GuiComposer ui = null!;
    internal bool Reload { get; private set; }
    protected override string ComposerKey => "seraphsettinglib_json";
    protected override string DialogTitle { get; }
    protected override double DialogWidth => 960;
    protected override double DialogHeight => 550;
    public override bool UnregisterOnClose => true;
    public override double DrawOrder => 0.2;
    public override bool CaptureAllInputs() => IsOpened();
    public override void OnMouseDown(MouseEvent args) { typing = null; base.OnMouseDown(args); args.Handled = true; }
    public override void OnMouseUp(MouseEvent args) { base.OnMouseUp(args); args.Handled = true; }
    public override void OnMouseMove(MouseEvent args) { base.OnMouseMove(args); args.Handled = true; }
    public override void OnMouseWheel(MouseWheelEventArgs args)
    {
        args.SetHandled(true);
        if (discard) return;
        int delta = args.delta < 0 ? 1 : -1;
        if (picker != null) { MovePicker(delta * PickerSize); return; }
        if (panel?.Bounds.PointInside(capi.Input.MouseX, capi.Input.MouseY) == true) panel.Scroll(3 * delta);
        else Go(delta);
    }

    internal JsonDialog(ICoreClientAPI client, SystemUITheme theme, string title, string domain,
        SettingDescriptor descriptor, JToken original, bool readOnly, System.Func<JToken, bool> apply) : base(client, theme)
    {
        DialogTitle = title;
        this.descriptor = descriptor;
        this.apply = apply;
        edit = new(descriptor.Editor ?? new("text"), original);
        bool supported = descriptor.Editor?.Supported() == true;
        compatible = supported && edit.Validate();
        locked = readOnly || !compatible;
        pages = JsonPages.Split(edit.Formatted);
        contract = new(supported ? descriptor.Editor : null, k => SettingLocalization.Get(domain, k),
            T("json-integer"), T("json-no-contract"));
    }

    private static string T(string key, params object[] args) => SettingLocalization.Get("seraphsettinglib", key, args);
    private ElementBounds Box(double x, double y, double width, double height = 30) =>
        ElementBounds.Fixed(x, top + y, width, height);
    private void Button(string label, double x, double y, double width, Action click) =>
        ui.AddActionButton(label, () => { click(); return true; }, Box(x, y, width));
    private void Label(string text, double x, double y, double width, bool muted = false) =>
        ui.AddStaticText(text, muted ? Theme.DetailFont() : Theme.BodyFont(), Box(x, y + 4, width));
    private static string Short(string text, int max) => text.Length <= max ? text : text[..(max - 1)] + "…";
    private string Document => string.Concat(pages);
    private int Count => pages.Count;
    private void Go(int delta)
    {
        int next = Math.Clamp(page + delta, 0, Count - 1);
        if (next == page) return;
        page = next;
        RefreshView();
    }

    internal void Dismiss()
    {
        closing = true;
        base.TryClose();
    }

    public override bool TryClose()
    {
        if (closing) return base.TryClose();
        if (picker != null) { picker = null; RefreshView(); return false; }
        if (preview is { } previous)
        {
            pages = previous.Pages;
            page = previous.Page;
            preview = null;
            message = "";
            RefreshView();
            return false;
        }
        if (discard) { discard = Reload = false; RefreshView(); return false; }
        if (!locked && (edit.Dirty || Document != edit.Formatted))
        {
            discard = true;
            RefreshView();
            return false;
        }
        return base.TryClose();
    }

    private bool ValidateInput()
    {
        if (edit.Load(Document)) return true;
        var issue = edit.Error ?? "json-invalid";
        message = issue.Contains(':') ? T("json-syntax", issue) : T(issue);
        if (edit.Problem is { } node)
        {
            if (!issue.Contains(':')) message += "  " + Short(node.Path, 45);
            else if (issue.Split(':') is [var row, var col] && int.TryParse(row, out int line) && int.TryParse(col, out int column))
            {
                string text = Document;
                int offset = 0;
                for (int i = 1; i < line && offset < text.Length; i++)
                {
                    int end = text.IndexOf('\n', offset);
                    if (end < 0) break;
                    offset = end + 1;
                }
                offset += column - 1;
                page = 0;
                while (page + 1 < pages.Count && offset >= pages[page].Length)
                    offset -= pages[page++].Length;
            }
        }
        RefreshView();
        return false;
    }

    private void Apply()
    {
        if (locked || stale) return;
        if (preview is { } review)
        {
            if (apply(review.Candidate)) { Dismiss(); return; }
            pages = review.Pages;
            page = review.Page;
            preview = null;
        }
        else
        {
            if (!ValidateInput()) return;
            if (!descriptor.TryNormalize(SettingRawValue.From(edit.Root), out var result) || result.Token == null)
            {
                message = T("json-domain");
                RefreshView();
                return;
            }
            if (!JToken.DeepEquals(edit.Root, result.Token))
            {
                preview = (result.Token, pages, page);
                pages = JsonPages.Split(JsonSyntax.Format(result.Token));
                page = 0;
                message = T("json-normalized");
                RefreshView();
                return;
            }
            if (apply(edit.Root)) { Dismiss(); return; }
        }
        stale = true;
        message = T("json-stale");
        RefreshView();
    }

    protected override void ComposeContent(GuiComposer composer, ElementBounds contentBounds)
    {
        ui = composer;
        typing = null;
        top = contentBounds.fixedY;
        if (picker != null) { ComposePicker(picker); return; }
        if (discard)
        {
            Label(T("discard-text"), 20, 160, 710);
            Button(T("cancel"), 190, 230, 180, () => TryClose());
            Button(T("discard-confirm"), 390, 230, 180, Dismiss);
            return;
        }
        var area = new JsonTextArea(capi, Box(54, 44, 460, 396), Theme.DetailFont(), pages,
            page, !locked && preview == null, contract, ChangePage);
        ui.AddInteractiveElement(area, "document");
        ui.AddStaticText("JSON", Theme.HighlightFont(), Box(4, 5, 72));
        ui.AddStaticText(T("json-contract"), Theme.HighlightFont(), Box(530, 5, 240));
        panel = new JsonContractPanel(capi, Box(530, 44, 430, 396), Theme.DetailFont(), contract, area);
        ui.AddInteractiveElement(panel, "contract");
        if (!locked && preview == null)
        {
            if (PickerField != null) Button(T("picker"), 772, 0, 188, OpenPicker);
            Button("{ }", 96, 0, 46, () =>
            {
                if (!ValidateInput()) return;
                var before = Snapshot();
                pages = JsonPages.Split(edit.Formatted);
                page = Math.Min(page, pages.Count - 1);
                Remember(before);
                message = "";
                RefreshView();
            });
            ui.AddHoverText(T("json-format"), Theme.DetailFont(), 230, Box(96, 0, 46), "formatHelp");
            Button(T("undo"), 176, 510, 128, () => Travel(false));
            Button(T("redo"), 536, 510, 128, () => Travel(true));
        }
        Button(T("json-copy"), 152, 0, 172, () => capi.Forms.SetClipboardText(Document));
        if (!locked && preview == null) Button(T("json-paste"), 334, 0, 180, () =>
        {
            var text = capi.Forms.GetClipboardText();
            if (text is { Length: > 0 and <= JsonEditSession.MaxChars })
            {
                var before = Snapshot();
                pages = JsonPages.Split(text.ReplaceLineEndings("\n"));
                page = 0;
                Remember(before);
                message = "";
            }
            else message = T("json-limit");
            RefreshView();
        });
        if (page > 0) ui.AddIconButton("left", _ => Go(-1), Box(316, 510, 30));
        if (Count > 1) Label($"{page + 1} / {Count}", 366, 510, 110);
        if (page + 1 < Count) ui.AddIconButton("right", _ => Go(1), Box(484, 510, 30));
        Label(locked ? T(compatible ? "admin-only" : "read-only") : message, 0, 452, 956);
        Button(T("cancel"), 0, 510, 166, () => TryClose());
        if (stale) Button(T("json-reload"), 740, 510, 220, () => { Reload = true; TryClose(); });
        else if (!locked) Button(T(preview != null ? "json-confirm" : "json-apply"), 740, 510, 220, Apply);
    }
}
