using SeraphQoL.Network;

namespace SeraphQoL.PlayerState;

/// <summary>
/// Client-side read-only replica of the authoritative per-player state.
/// </summary>
public sealed class PlayerStateRegistry
{
    private bool _hasSnapshot;

    public PlayerStateSnapshot State { get; private set; } = PlayerStateSnapshot.Empty;
    public event Action<PlayerStateSnapshot>? StateChanged;

    public bool TryApply(PlayerStateSyncPacket packet) => TryApply(packet.ToSnapshot());

    public bool TryApply(PlayerStateSnapshot snapshot)
    {
        if (_hasSnapshot && snapshot.Version <= State.Version)
        {
            return false;
        }

        _hasSnapshot = true;
        State = snapshot;
        StateChanged?.Invoke(snapshot);
        return true;
    }

    public bool IsFavorite(string? itemCode) => State.IsFavorite(itemCode);

    public bool IsSlotLocked(string? inventoryClass, int slotIndex) =>
        State.IsSlotLocked(inventoryClass, slotIndex);

    public IReadOnlySet<int> GetLockedSlots(string? inventoryClass) =>
        State.GetLockedSlots(inventoryClass);

    public void Reset()
    {
        _hasSnapshot = false;
        State = PlayerStateSnapshot.Empty;
    }
}
