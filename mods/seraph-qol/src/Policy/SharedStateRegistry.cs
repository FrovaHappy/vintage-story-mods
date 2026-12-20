using SeraphQoL.Network;

namespace SeraphQoL.Policy;

/// <summary>
/// Holds the current shared policy snapshot and rejects stale or duplicate client updates.
/// </summary>
public sealed class SharedStateRegistry : ISharedStateReader
{
    private bool _hasSnapshot;

    public SharedPolicy Policy { get; private set; } = SharedPolicy.Vanilla;
    public event Action<SharedPolicy>? PolicyChanged;

    public bool TryApplySnapshot(SharedPolicy policy)
    {
        if (_hasSnapshot && policy.Version <= Policy.Version)
        {
            return false;
        }

        var previous = Policy;
        bool hadSnapshot = _hasSnapshot;
        _hasSnapshot = true;
        Policy = policy;
        try { PolicyChanged?.Invoke(policy); }
        catch
        {
            Policy = previous;
            _hasSnapshot = hadSnapshot;
            throw;
        }
        return true;
    }

    public void Publish(SharedPolicy policy)
    {
        _hasSnapshot = true;
        Policy = policy;
        PolicyChanged?.Invoke(policy);
    }

    public void Reset()
    {
        _hasSnapshot = false;
        Policy = SharedPolicy.Vanilla;
    }

    public bool IsFeatureEnabled(string featureId) => featureId switch
    {
        "fauna" => Policy.Fauna.Enabled,
        "stacks" => Policy.Stacks.Enabled,
        "backpacks" => Policy.Backpacks.Enabled,
        "inventory-management" => Policy.Inventory.Enabled,
        "store-nearby" => Policy.Inventory.StoreNearbyEnabled,
        "hotbar-refill" => Policy.Inventory.AllowHotbarRefill,
        "projectile-tracker" => Policy.Inventory.AllowProjectileTracker,
        "handbook-nearby-crafting" => Policy.Inventory.AllowHandbookNearbyCrafting,
        "auto-loot" => Policy.AutoLoot.Enabled,
        "sorting-ruined-containers" => Policy.Inventory.AllowSortingRuinedContainers,
        _ => false
    };
}

/// <summary>
/// Client-side store for versioned authoritative policy snapshots.
/// </summary>
public sealed class PolicyStore
{
    private readonly SharedStateRegistry _registry;

    public PolicyStore(SharedStateRegistry registry)
    {
        _registry = registry;
    }

    public bool TryApply(ServerPolicySyncPacket packet) =>
        _registry.TryApplySnapshot(packet.ToPolicy());
}
