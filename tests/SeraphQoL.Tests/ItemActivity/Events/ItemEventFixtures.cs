using SeraphQoL.Inventory.ItemEvents;

namespace SeraphQoL.Tests;

/// <summary>
/// Synthetic observation fixtures for the ItemEvent pipeline (Phase 0).
/// These mirror the scenarios from odd/tasks/archive/item-event-history.md without
/// requiring the game runtime.
/// </summary>
public static class ItemEventFixtures
{
    public static readonly ItemEndpoint World = new(ItemEndpointKind.World, "world", null, null, null);
    public static readonly ItemEndpoint Hotbar0 = new(ItemEndpointKind.Hotbar, "hotbar", 0, "player-1", null);
    public static readonly ItemEndpoint Hotbar1 = new(ItemEndpointKind.Hotbar, "hotbar", 1, "player-1", null);
    public static readonly ItemEndpoint Backpack0 = new(ItemEndpointKind.Backpack, "backpack", 0, "player-1", null);
    public static readonly ItemEndpoint Character = new(ItemEndpointKind.Character, "character", 1, "player-1", null);
    public static readonly ItemEndpoint ContainerChest = new(ItemEndpointKind.Container, "chest-1", 3, null, null);
    public static readonly ItemEndpoint TradeVendor = new(ItemEndpointKind.Trade, "vendor-1", null, null, null);
    public static readonly ItemEndpoint CraftingGrid = new(ItemEndpointKind.Crafting, "crafting-grid", 0, "player-1", null);
    public static readonly ItemEndpoint PlayerInventory = new(ItemEndpointKind.PlayerInventory, "player-inventory", null, "player-1", null);

    public static readonly ItemKey Flint = new("101", "item", "game:flint", "");
    public static readonly ItemKey Stick = new("102", "item", "game:stick", "");
    public static readonly ItemKey BackpackItem = new("201", "item", "game:backpack-wood", "");
    public static readonly ItemKey Shirt = new("301", "clothes", "game:shirt-basic", "");

    public static ItemObservation Obs(
        long timestampMs,
        ItemKey item,
        int quantity,
        ItemEndpoint endpoint,
        ItemObservationDirection direction,
        ItemObservationOrigin origin = ItemObservationOrigin.Inferred,
        string? correlationId = null,
        string? transactionId = null)
        => new(timestampMs, item, quantity, endpoint, direction, origin, correlationId, transactionId);

    /// <summary>Regression 1: opening/closing vanilla creative re-emits worn/backpack gear with no credible pair.</summary>
    public static IReadOnlyList<ItemObservation> CreativeOpenClose() =>
    [
        Obs(10, BackpackItem, 1, Backpack0, ItemObservationDirection.EnteringPlayer),
        Obs(11, Shirt, 1, Character, ItemObservationDirection.EnteringPlayer),
    ];

    /// <summary>Regression 2: opening/closing a vendor GUI with no balanced legs.</summary>
    public static IReadOnlyList<ItemObservation> VendorOpenClose() =>
    [
        Obs(10, Flint, 1, TradeVendor, ItemObservationDirection.LeavingPlayer),
        Obs(11, Stick, 1, Backpack0, ItemObservationDirection.EnteringPlayer),
    ];

    /// <summary>Regression 4: world despawn + inventory gain.</summary>
    public static IReadOnlyList<ItemObservation> WorldPickup() =>
    [
        Obs(100, Flint, 5, World, ItemObservationDirection.LeavingPlayer, ItemObservationOrigin.Direct, correlationId: "pickup-1"),
        Obs(110, Flint, 5, Hotbar0, ItemObservationDirection.EnteringPlayer, correlationId: "pickup-1"),
    ];

    /// <summary>Authoritative direct-drop hook leaves a single credible LeavingPlayer leg.</summary>
    public static IReadOnlyList<ItemObservation> DirectDrop() =>
    [
        Obs(100, Flint, 2, Hotbar0, ItemObservationDirection.LeavingPlayer, ItemObservationOrigin.Direct),
    ];

    /// <summary>Regression 5: direct drop, then a balanced world pickup.</summary>
    public static IReadOnlyList<ItemObservation> DropAndRepickup() =>
    [
        Obs(100, Flint, 2, Hotbar0, ItemObservationDirection.LeavingPlayer, ItemObservationOrigin.Direct),
        Obs(200, Flint, 2, World, ItemObservationDirection.LeavingPlayer, ItemObservationOrigin.Direct),
        Obs(210, Flint, 2, Hotbar0, ItemObservationDirection.EnteringPlayer),
    ];

    /// <summary>Regression 7 (store): backpack leaves, chest gains.</summary>
    public static IReadOnlyList<ItemObservation> ContainerStore() =>
    [
        Obs(100, Flint, 3, Backpack0, ItemObservationDirection.LeavingPlayer),
        Obs(110, Flint, 3, ContainerChest, ItemObservationDirection.EnteringPlayer),
    ];

    /// <summary>Regression 7 (retrieve): chest leaves, backpack gains.</summary>
    public static IReadOnlyList<ItemObservation> ContainerRetrieve() =>
    [
        Obs(100, Flint, 3, ContainerChest, ItemObservationDirection.LeavingPlayer),
        Obs(110, Flint, 3, Backpack0, ItemObservationDirection.EnteringPlayer),
    ];

    /// <summary>Regression 6: complementary boundary legs between player slots.</summary>
    public static IReadOnlyList<ItemObservation> InternalMove() =>
    [
        Obs(100, Stick, 1, Hotbar0, ItemObservationDirection.LeavingPlayer),
        Obs(110, Stick, 1, Backpack0, ItemObservationDirection.EnteringPlayer),
    ];

    /// <summary>Regression 6 (variant): both legs reported as Internal moves.</summary>
    public static IReadOnlyList<ItemObservation> InternalMoveInternalDirections() =>
    [
        Obs(100, Stick, 1, Hotbar0, ItemObservationDirection.Internal),
        Obs(110, Stick, 1, Backpack0, ItemObservationDirection.Internal),
    ];

    /// <summary>Regression 8: GUI rewrites the same backpack slot in place.</summary>
    public static IReadOnlyList<ItemObservation> BackpackRewrite() =>
    [
        Obs(100, BackpackItem, 1, Backpack0, ItemObservationDirection.LeavingPlayer),
        Obs(110, BackpackItem, 1, Backpack0, ItemObservationDirection.EnteringPlayer),
    ];

    /// <summary>Rule 5: sides disagree on quantity, so there is no event at all.</summary>
    public static IReadOnlyList<ItemObservation> QuantityMismatch() =>
    [
        Obs(100, Flint, 5, World, ItemObservationDirection.LeavingPlayer, ItemObservationOrigin.Direct),
        Obs(110, Flint, 3, Hotbar0, ItemObservationDirection.EnteringPlayer),
    ];

    /// <summary>Regression 9: two pickups stay two canonical events.</summary>
    public static IReadOnlyList<ItemObservation> TwoPickups() =>
    [
        Obs(100, Flint, 5, World, ItemObservationDirection.LeavingPlayer, ItemObservationOrigin.Direct),
        Obs(110, Flint, 5, Hotbar0, ItemObservationDirection.EnteringPlayer),
        Obs(200, Flint, 2, World, ItemObservationDirection.LeavingPlayer, ItemObservationOrigin.Direct),
        Obs(210, Flint, 2, Hotbar0, ItemObservationDirection.EnteringPlayer),
    ];

    /// <summary>Regression 3 at reconciler level: one balanced trade leg pair.</summary>
    public static IReadOnlyList<ItemObservation> TradePair() =>
    [
        Obs(100, Flint, 1, TradeVendor, ItemObservationDirection.LeavingPlayer),
        Obs(110, Flint, 1, Backpack0, ItemObservationDirection.EnteringPlayer),
    ];

    /// <summary>Crafting leg pair: visible only through the future craft projection grouping.</summary>
    public static IReadOnlyList<ItemObservation> CraftPair() =>
    [
        Obs(100, Stick, 4, CraftingGrid, ItemObservationDirection.LeavingPlayer, transactionId: "craft-1"),
        Obs(110, Stick, 4, PlayerInventory, ItemObservationDirection.EnteringPlayer, transactionId: "craft-1"),
    ];
}
