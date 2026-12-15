using Modules.Setting;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Server;

namespace Comerciantes.Config;

/// <summary>
/// Unique ModSystem entry point for Trader Overhaul's compiled copy of the shared settings module.
/// The runtime hub arbitrates which mod's copy hosts the UI/network when both mods are installed.
/// </summary>
public sealed class ComerciantesSettingsSystem : ModSystem
{
    private readonly SettingModuleRuntime _runtime = new();

    public SettingModuleRuntime Runtime => _runtime;

    public override void Start(ICoreAPI api)
    {
        base.Start(api);
        _runtime.Start(api, Mod?.Info?.ModID ?? "tradersoverhaul", Mod?.Info?.Version ?? string.Empty);
    }

    public override void StartServerSide(ICoreServerAPI api)
    {
        base.StartServerSide(api);
        _runtime.StartServerSide(api);
    }

    public override void StartClientSide(ICoreClientAPI api)
    {
        base.StartClientSide(api);
        _runtime.StartClientSide(api);
    }

    public override void Dispose()
    {
        _runtime.Dispose();
        base.Dispose();
    }
}
