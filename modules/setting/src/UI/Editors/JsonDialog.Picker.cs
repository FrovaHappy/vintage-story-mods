using System.Globalization;
using Newtonsoft.Json.Linq;
using SystemUI;
using Vintagestory.API.Client;
using Vintagestory.API.Common;

namespace Modules.Setting;

internal sealed partial class JsonDialog
{
    private const int PickerSize = 15;
    private Picker? picker;
    private CodeCatalog? catalog;
    private JsonField? PickerField => descriptor.Editor is { Kind: "map" } map
        ? map.PickCode && map.Item?.Kind == "number" ? map :
            map.Item is { Kind: "list", Item: { Kind: "text", PickCode: true } item } ? item : null
        : null;

    private sealed class Picker(CodeCatalog catalog)
    {
        internal string Query = "", Code = "", Detail = "", Status = "";
        internal bool? Block;
        internal bool Preview;
        internal int Cursor;
        internal List<CodeEntry> Matches = catalog.Find("", null);
        internal void Search(bool preview)
        {
            Preview = preview;
            Matches = preview ? catalog.Find("", null, Code.Trim()) : catalog.Find(Query.Trim(), Block);
            Cursor = 0;
            Status = "";
        }
    }

    private void OpenPicker()
    {
        if (!ValidateInput()) return;
        IEnumerable<CodeEntry> Entries()
        {
            foreach (var obj in capi.World.Collectibles)
            {
                if (obj?.Code == null || obj.Id == 0 && obj is Block || obj.IsMissing) continue;
                string code = obj.Code.ToString();
                if (!CodeCatalog.Valid(code, false)) continue;
                string name;
                try { name = new ItemStack(obj).GetName(); }
                catch (Exception) { name = code; }
                yield return new(code, name ?? code, obj is Block);
            }
        }
        picker = new(catalog ??= new CodeCatalog(Entries()));
        RefreshView();
    }

    private void MovePicker(int delta)
    {
        if (picker is not { } p || p.Matches.Count == 0) return;
        int index = Math.Clamp(p.Cursor + delta, 0, p.Matches.Count - 1);
        if (index == p.Cursor) return;
        p.Cursor = index;
        RefreshView();
    }

    private bool PickerKey(GlKeys key)
    {
        if (key == GlKeys.Enter && ui.CurrentTabIndexElement is GuiElementEditableTextBase)
        {
            picker!.Search(false);
            RefreshView();
            return true;
        }
        if (ui.CurrentTabIndexElement is GuiElementEditableTextBase) return false;
        int delta = key switch { GlKeys.Left => -1, GlKeys.Right => 1, GlKeys.Up => -3, GlKeys.Down => 3, _ => 0 };
        if (delta != 0) { MovePicker(delta); return true; }
        if (key != GlKeys.Enter || picker!.Matches.Count == 0) return false;
        if (!picker.Preview) picker.Code = picker.Matches[picker.Cursor].Code;
        RefreshView();
        return true;
    }

    private void ComposePicker(Picker p)
    {
        bool prices = descriptor.Editor!.PickCode;
        bool patterns = PickerField!.AllowPrefix;
        void Input(string key, string value, double x, double y, double w, Action<string> set)
        {
            ui.AddTextInput(Box(x, y, w), v => set(v), key: key);
            ui.GetTextInput(key).SetValue(value);
        }
        void Search(bool preview)
        {
            if (preview && !CodeCatalog.Valid(p.Code.Trim(), patterns)) p.Status = T("picker-invalid");
            else p.Search(preview);
            RefreshView();
        }
        Input("query", p.Query, 0, 0, 304, v => p.Query = v);
        Button(T("grid-search"), 312, 0, 146, () => Search(false));
        foreach (var (block, label, x) in new (bool?, string, int)[] { (null, "search-all", 472), (false, "items", 634), (true, "blocks", 796) })
        {
            if (p.Block == block && !p.Preview) Label(T(label), x + 16, 0, 144);
            else Button(T(label), x, 0, 156, () => { p.Block = block; Search(false); });
        }
        int first = p.Cursor / PickerSize * PickerSize;
        int end = Math.Min(first + PickerSize, p.Matches.Count);
        for (int i = first; i < end; i++)
        {
            int index = i;
            var entry = p.Matches[i];
            int x = i % 3 * 320, y = 48 + (i - first) / 3 * 52;
            var icon = new UiRichTextBuilder(capi, Theme)
                .Text($"<<{(entry.Block ? "block" : "item")}:{entry.Code}>>", Theme.BodyFont()).Build();
            ui.AddRichTextBlock(icon, Box(x + 2, y + 4, 40, 38), "item" + i);
            Button((index == p.Cursor ? "> " : "") + Short(entry.Name, 22), x + 42, y, 266, () =>
            {
                p.Cursor = index;
                if (!p.Preview) p.Code = entry.Code;
                p.Status = "";
                RefreshView();
            });
        }
        if (first > 0) ui.AddIconButton("left", _ => MovePicker(-PickerSize), Box(0, 308, 34));
        Label(T("picker-local", end == 0 ? 0 : first + 1, end, p.Matches.Count), 50, 308, 420);
        if (end < p.Matches.Count) ui.AddIconButton("right", _ => MovePicker(PickerSize), Box(476, 308, 34));
        if (end > first)
        {
            var selected = p.Matches[p.Cursor];
            Label(Short(selected.Name + " / " + selected.Code, 48), 530, 308, 426, true);
        }
        Input("code", p.Code, 0, 356, 420, v => p.Code = v);
        ui.GetTextInput("code").SetPlaceHolderText(patterns ? "game:stone-*" : "game:gear-rusty");
        Button(T("picker-held"), 430, 356, 250, () =>
        {
            string? hand = capi.World.Player?.InventoryManager?.ActiveHotbarSlot?.Itemstack?.Collectible?.Code?.ToString();
            if (CodeCatalog.Valid(hand, false)) { p.Code = hand!; p.Status = ""; }
            else p.Status = T("picker-empty");
            RefreshView();
        });
        Button(T("picker-preview"), 692, 356, 260, () => Search(true));
        Label(T(prices ? "picker-price" : "picker-group"), 0, 404, 290);
        Input("detail", p.Detail, 300, 404, 380, v => p.Detail = v);
        Label(p.Status, 0, 454, 946);
        Button(T("cancel"), 0, 510, 180, () => TryClose());
        Button(T("picker-add"), 692, 510, 260, () =>
        {
            string code = p.Code.Trim();
            double? price = null;
            if (prices) price = double.TryParse(p.Detail.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var n) ? n : double.NaN;
            if (CodeCatalog.Valid(code, patterns) && edit.Root.DeepClone() is JObject map
                && CodeCatalog.Insert(map, p.Detail.Trim(), code, price)
                && new JsonEditSession(descriptor.Editor, map).Validate())
            {
                var before = Snapshot();
                pages = JsonPages.Split(JsonSyntax.Format(map));
                page = 0;
                Remember(before);
                picker = null;
                message = "";
            }
            else p.Status = T("picker-invalid");
            RefreshView();
        });
    }
}
