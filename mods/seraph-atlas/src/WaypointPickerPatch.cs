using HarmonyLib;
using Vintagestory.API.Client;
using Vintagestory.GameContent;

namespace SeraphAtlas;

// Vanilla callbacks edit a draft and still own name suggestions and saving.
internal sealed class WaypointPickerPatch : IDisposable
{
    private readonly Harmony harmony = new("seraphatlas.waypointpicker");
    private static WaypointPickerPatch? active;
    private readonly List<int> palette = [];

    internal static Waypoint Draft(Waypoint source) => new()
    {
        Icon = source.Icon, Color = source.Color, Title = source.Title, Text = source.Text,
        Pinned = source.Pinned, Position = source.Position.Clone(), Guid = source.Guid,
        ShowInWorld = source.ShowInWorld, Temporary = source.Temporary,
        OwningPlayerUid = source.OwningPlayerUid, OwningPlayerGroupId = source.OwningPlayerGroupId
    };

    private static void BeginEdit(GuiDialogEditWayPoint __instance, ref Waypoint ___waypoint)
    {
        if (active == null || __instance.IsOpened()) return;
        var source = ___waypoint;
        ___waypoint = Draft(source);
        void Restore()
        {
            __instance.OnClosed -= Restore;
            AccessTools.Field(typeof(GuiDialogEditWayPoint), "waypoint").SetValue(__instance, source);
        }
        __instance.OnClosed += Restore;
    }

    internal static WaypointPickerPatch? Install(Action<string> warn)
    {
        if (active != null) return null;
        var patch = new WaypointPickerPatch();
        try
        {
            patch.harmony.Patch(AccessTools.Method(typeof(GuiDialogEditWayPoint), "TryOpen"),
                prefix: new HarmonyMethod(typeof(WaypointPickerPatch), nameof(BeginEdit)));
            patch.harmony.Patch(AccessTools.Method(typeof(Vintagestory.API.Client.GuiComposerHelpers), "AddIconListPicker"),
                prefix: new HarmonyMethod(typeof(WaypointPickerPatch), nameof(Prefix)));
            active = patch;
            return patch;
        }
        catch (Exception e)
        {
            patch.harmony.UnpatchAll(patch.harmony.Id);
            warn(e.Message);
            return null;
        }
    }

    private static bool Prefix(GuiComposer composer, string[] icons, Action<int> onToggle,
        ElementBounds startBounds, string key, ref GuiComposer __result)
    {
        if (active == null || composer.Composed || icons.Length == 0) return true;
        bool edit = key == "iconpicker" && onToggle.Target is GuiDialogEditWayPoint;
        if (!edit && !(key == "iconPicker" && onToggle.Target is GuiDialogAddWayPoint)) return true;
        try
        {
            var dialog = onToggle.Target!;
            var point = (dialog as GuiDialogEditWayPoint)?.Waypoint;
            string colorKey = edit ? "colorpicker" : "colorPicker";
            if (AccessTools.Field(dialog.GetType(), "colors")?.GetValue(dialog) is not int[] { Length: > 0 } colors ||
                composer.GetColorListPicker(colorKey + "-0") is not { handler: not null } first) return true;

            void Apply(int argb)
            {
                // The picker callback reads its private palette synchronously.
                int original = colors[0];
                try
                {
                    colors[0] = argb;
                    first.handler(true);
                }
                finally { colors[0] = original; }
                composer.ColorListPickerSetValue(colorKey, Array.IndexOf(colors, argb));
            }

            int width = edit ? 320 : 300;
            int top = (int)first.Bounds.fixedY - 30;
            int iconY = (int)startBounds.fixedY - top;
            if (colors.Length > 40 || iconY < 160) return true;
            var swatches = new ElementBounds[colors.Length];
            for (int i = 0; i < colors.Length; i++)
            {
                if (composer.GetColorListPicker(colorKey + "-" + i) is not { } swatch) return true;
                swatches[i] = swatch.Bounds;
            }
            void Arrange(bool mixing)
            {
                for (int i = 0; i < swatches.Length; i++)
                {
                    var b = swatches[i];
                    b.WithFixedPosition(mixing ? -10000 : i % 10 * (width / 10) + 2, top + 34 + i / 10 * 26)
                        .WithFixedSize(width / 10 - 5, 21);
                    if (composer.Composed) b.CalcWorldBounds();
                }
            }
            var pages = IconPage.Build(icons);
            int rows = (pages.Max(p => p.Sheets[0].Length) + 7) / 8;
            int gridHeight = IconPage.GridTop + rows * 34;
            var picker = new WaypointPicker(composer.Api, ElementBounds.Fixed(0, top, width, iconY + gridHeight),
                icons, Math.Max(0, Array.IndexOf(icons, point?.Icon)), point?.Color ?? colors[0],
                onToggle, Apply, active.palette, iconY, Arrange, pages);
            Arrange(false);
            composer.AddInteractiveElement(picker, "atlas-picker");
            // Vanilla adds 28 units after this reference when placing the footer.
            startBounds.fixedHeight = gridHeight - 14;
            for (int i = 0; i < colors.Length; i++)
            {
                if (composer.GetColorListPicker(colorKey + "-" + i) is not { } swatch) break;
                int index = i;
                swatch.handler += on => { if (on) picker.Sync(colors[index]); };
            }
            __result = composer;
            return false;
        }
        catch (Exception e)
        {
            composer.Api.Logger.Warning("[SeraphAtlas] Using native picker: {0}", e.Message);
            return true;
        }
    }

    public void Dispose()
    {
        if (active != this) return;
        active = null;
        harmony.UnpatchAll(harmony.Id);
    }
}
