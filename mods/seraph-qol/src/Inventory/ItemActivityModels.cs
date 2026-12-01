namespace SeraphQoL.Inventory;

/// <summary>
/// Categorization of inventory item activity events.
/// </summary>
public enum ItemActivityType
{
    /// <summary>Item picked up from the world, harvested, or acquired.</summary>
    PickedUp,

    /// <summary>Item explicitly dropped or thrown into the world.</summary>
    Dropped,

    /// <summary>Item transferred from player possession into an external storage container.</summary>
    StoredInContainer,

    /// <summary>Item transferred from an external storage container into player possession.</summary>
    RetrievedFromContainer
}

/// <summary>
/// Unique identifier for an item or block type.
/// </summary>
public readonly record struct ItemIdentity(
    int ItemId,
    string ItemClass,
    string? Code = null,
    string? DisplayName = null,
    string? AttributesBase64 = null)
{
    public bool IsValid => ItemId > 0 && !string.IsNullOrWhiteSpace(ItemClass);

    public override string ToString() =>
        $"{ItemClass}:{ItemId}"
        + (Code != null ? $" ({Code})" : string.Empty)
        + (DisplayName != null ? $" [{DisplayName}]" : string.Empty);
}

/// <summary>
/// Immutable snapshot of a single slot for delta reconciliation.
/// </summary>
public sealed record InventorySlotSnapshot(
    string InventoryClassName,
    int SlotId,
    ItemIdentity Item,
    int StackSize,
    int? Durability = null);

/// <summary>
/// Calculated difference between two possession snapshots.
/// </summary>
public sealed record ItemActivityDelta(
    ItemIdentity Item,
    int QuantityDelta,
    ItemActivityType ActivityType,
    int TotalRemainingInPossession);

/// <summary>
/// Persistent historical record of a single item activity event.
/// </summary>
public sealed record ItemActivityRecord(
    long EventId,
    ItemIdentity Item,
    string DisplayName,
    int Quantity,
    ItemActivityType ActivityType,
    long TimestampMs,
    int TotalInPossession);
