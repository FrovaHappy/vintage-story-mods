namespace SeraphQoL.Inventory.ItemEvents;

public enum ItemEndpointKind
{
    World,
    PlayerInventory,
    Hotbar,
    Backpack,
    Character,
    Container,
    Crafting,
    Trade,
    Mod,
    Unknown
}

public enum ItemObservationDirection
{
    EnteringPlayer,
    LeavingPlayer,
    Internal
}

public enum ItemObservationOrigin
{
    Direct,
    Inferred,
    Mod,
    Server
}

public enum ItemEventKind
{
    Pickup,
    Drop,
    Store,
    Retrieve,
    Craft,
    Trade,
    Loot,
    InternalMove,
    ModTransfer
}

public enum ItemEventOrigin
{
    Direct,
    Inferred,
    Mod,
    Server
}

/// <summary>
/// Stable item identity. Mutable per-stack state (durability, temperature,
/// backpack contents, placed addons) lives in <see cref="ItemStackState"/>
/// and must never leak into this key.
/// </summary>
public sealed record ItemKey(
    string ItemId,
    string ItemClass,
    string Code,
    string VariantAttributes)
{
    public bool IsValid =>
        !string.IsNullOrWhiteSpace(ItemId)
        && !string.IsNullOrWhiteSpace(ItemClass)
        && !string.IsNullOrWhiteSpace(Code);
}

/// <summary>Mutable per-stack state, deliberately separate from <see cref="ItemKey"/>.</summary>
public sealed record ItemStackState(
    int? Durability,
    float? Temperature,
    string? ContentsJson,
    string? PlacedAddonsJson);

public sealed record ItemEndpoint(
    ItemEndpointKind Kind,
    string? InventoryId,
    int? SlotId,
    string? OwnerId,
    string? ModId);

/// <summary>
/// One observed leg of a transfer. <see cref="Direction"/> is the role
/// relative to the player boundary: LeavingPlayer is the source side,
/// EnteringPlayer is the destination side, Internal legs pair with each other.
/// A quantity is always positive and is never paired partially.
/// </summary>
public sealed record ItemObservation(
    long TimestampMs,
    ItemKey Item,
    int Quantity,
    ItemEndpoint Endpoint,
    ItemObservationDirection Direction,
    ItemObservationOrigin Origin,
    string? CorrelationId,
    string? TransactionId);

/// <summary>
/// Canonical ledger event. <see cref="Quantity"/> is always positive.
/// <see cref="RecipeId"/> and <see cref="AudienceId"/> are reserved for the
/// crafting (Phase 7) and server (Phase 6) stages: the Phase 0 reconciler
/// leaves them null. Totals are never stored here; projections compute them.
/// </summary>
public sealed record ItemEvent(
    Guid EventId,
    long TimestampMs,
    ItemKey Item,
    int Quantity,
    ItemEndpoint Source,
    ItemEndpoint Destination,
    ItemEventKind Kind,
    ItemEventOrigin Origin,
    string? CorrelationId,
    string? TransactionId,
    string? RecipeId,
    string? AudienceId,
    bool Visible);

public sealed record ItemHistoryEntry(
    Guid EventId,
    long TimestampMs,
    ItemKey Item,
    string DisplayName,
    int Quantity,
    ItemEventKind Kind,
    int TotalAfter,
    ItemEndpoint Source,
    ItemEndpoint Destination,
    string Sign);

public sealed record ItemNotification(
    Guid EventId,
    long TimestampMs,
    ItemKey Item,
    string DisplayName,
    int Quantity,
    int TotalAfter,
    ItemEventKind Kind,
    string Sign);
