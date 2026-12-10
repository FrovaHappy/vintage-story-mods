using Vintagestory.API.Common;

namespace SeraphQoL.Policy;

/// <summary>
/// A module that owns baseline capture and application for one shared policy family.
/// </summary>
public interface IPolicyModule
{
    string ModuleId { get; }
    void CaptureBaseline(ICoreAPI api);
    void Apply(ICoreAPI api, SharedPolicy policy, PolicyOwnership ownership);
}

/// <summary>
/// Read-only facade over the currently known shared policy snapshot.
/// </summary>
public interface ISharedStateReader
{
    SharedPolicy Policy { get; }
    bool IsFeatureEnabled(string featureId);
    event Action<SharedPolicy>? PolicyChanged;
}
