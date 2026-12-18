using SystemUI;
using Vintagestory.API.Client;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

namespace Comerciantes;

internal static class TraderMapAccess
{
    private static readonly VanillaControlFlag<GuiElementMap> SnapToPlayer = new("snapToPlayer");

    internal static void Center(GuiComposer composer, BlockPos position)
    {
        GuiElementMap? map = composer.FindInteractive<GuiElementMap>("mapElem");
        if (map == null) return;
        SnapToPlayer.Clear(map);
        map.CenterMapTo(position);
        map.EnsureMapFullyLoaded();
    }
}
