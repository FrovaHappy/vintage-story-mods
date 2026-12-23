using SystemUI;
using Vintagestory.API.Client;

namespace Modules.Setting;

public sealed partial class GuiDialogSettings
{
    private static bool HexColor(string? text) => text is { Length: 7 } && text[0] == '#' &&
        text.Skip(1).All(char.IsAsciiHexDigit);

    private string? SharedColor(SettingDescriptor descriptor)
    {
        if (descriptor.OverrideId.Length == 0) return null;
        string? value = _draft!.GetValue(descriptor.OverrideId).Token?.ToString();
        return HexColor(value) ? value : null;
    }

    private void ComposeColorPreview(GuiComposer composer, SettingDescriptor descriptor, double x, double y)
    {
        string id = descriptor.EffectiveId;
        string key = "color_" + id;
        string Effective()
        {
            string? value = _draft!.GetValue(id).Token?.ToString();
            return SharedColor(descriptor) ?? (HexColor(value) ? value! : descriptor.AutomaticText);
        }
        string color = Effective();
        RichTextComponentBase[] Square()
        {
            double Channel(int offset) => Convert.ToByte(color.Substring(offset, 2), 16) / 255d;
            return new UiRichTextBuilder(capi, Theme)
                .Text("■", Theme.Font([Channel(1), Channel(3), Channel(5), 1], detail: false, bold: true)).Build();
        }
        if (!HexColor(color)) return;
        composer.AddRichTextBlock(Square(), ElementBounds.Fixed(x, y + 2, 22, 26), key);
        _updateState.Add(() =>
        {
            string next = Effective();
            if (color == next || !HexColor(next)) return;
            color = next;
            composer.UpdateRichTextBlock(key, Square());
        });
    }
}
