using Vintagestory.API.Common;

namespace Modules.Utils.Compatibility;

/// <summary>
/// Emits console warnings for legacy mods that are no longer required.
/// </summary>
public static class LegacyModGuard
{
    public const string LegacySeraphUiModId = "seraphui";

    public static void WarnIfLegacySeraphUiInstalled(ICoreAPI api, string modName)
    {
        if (api == null || !api.ModLoader.IsModEnabled(LegacySeraphUiModId)) return;

        api.Logger.Warning(
            "[{0}] Legacy mod '{1}' is installed but no longer required. Please remove it from your Mods folder; shared UI components are now compiled into {0}.",
            modName,
            LegacySeraphUiModId);
    }
}
