using System.Reflection;
using HarmonyLib;
using Vintagestory.API.Client;
using Vintagestory.GameContent;

namespace SeraphQoL.Exploration;

/// <summary>Unlike vanilla temporary pins, projectile markers survive closing the map.</summary>
internal sealed class ProjectileMapMarker(Waypoint waypoint, long createdAtMs)
{
    private static readonly FieldInfo? Components = AccessTools.Field(typeof(WaypointMapLayer), "wayPointComponents");
    private List<MapComponent>? _owner;
    private WaypointMapComponent? _component;

    internal long CreatedAtMs { get; } = createdAtMs;

    internal void Attach(WaypointMapLayer layer, ICoreClientAPI api)
    {
        if (Components?.GetValue(layer) is not List<MapComponent> components) return;
        if (_component != null && ReferenceEquals(components, _owner) && components.Contains(_component)) return;

        Detach();
        _owner = components;
        _component = new WaypointMapComponent(-1, waypoint, layer, api);
        components.Add(_component);
    }

    internal void Detach()
    {
        // RebuildMapComponents already disposes components it removes.
        if (_component != null && _owner?.Remove(_component) == true) _component.Dispose();
        _owner = null;
        _component = null;
    }
}
