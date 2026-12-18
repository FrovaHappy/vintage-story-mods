using System.Runtime.CompilerServices;
using SeraphQoL.Network;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;

namespace SeraphQoL.Inventory;

/// <summary>
/// Gestiona los items favoritos del jugador persistidos en WatchedAttributes y sincronizados al servidor.
/// </summary>
public sealed class FavoritesManager
{
    public const string FavoritesAttributeKey = "seraphQolFavorites";

    private static readonly ConditionalWeakTable<CollectibleObject, string> ItemCodeCache = new();

    public bool IsFavoriteModeActive { get; set; }

    public static void EnsureInitialized(IPlayer player)
    {
        if (player.Entity?.WatchedAttributes is { } attributes) EnsureInitialized(attributes);
    }

    public static bool TrySetFavoriteServer(IPlayer player, string itemCode, bool isFavorite)
    {
        if (player.Entity?.WatchedAttributes is not { } attributes) return false;
        EnsureInitialized(attributes);
        return TrySetFavoriteServer(attributes, itemCode, isFavorite);
    }

    public static IReadOnlySet<string> GetFavoriteKeys(IPlayer? player) =>
        GetFavoriteKeys(player?.Entity?.WatchedAttributes);

    internal static void EnsureInitialized(SyncedTreeAttribute attributes)
    {
        if (attributes.GetTreeAttribute(FavoritesAttributeKey) == null)
        {
            attributes.SetAttribute(FavoritesAttributeKey, new TreeAttribute());
            attributes.MarkPathDirty(FavoritesAttributeKey);
        }
    }

    public static bool IsFavorite(IPlayer? player, ItemStack? stack)
    {
        if (player?.Entity?.WatchedAttributes == null || stack?.Collectible?.Code == null)
        {
            return false;
        }

        ITreeAttribute? tree = player.Entity.WatchedAttributes.GetTreeAttribute(FavoritesAttributeKey);
        return tree != null && tree.GetBool(GetItemKey(stack));
    }

    internal static bool TrySetFavoriteServer(SyncedTreeAttribute attributes, string itemCode, bool isFavorite)
    {
        if (!ClientInputLimits.IsValidFavoriteKey(itemCode)) return false;

        ITreeAttribute? tree = attributes.GetTreeAttribute(FavoritesAttributeKey);
        if (tree == null) return false;

        bool alreadyStored = tree.GetBool(itemCode);
        if (alreadyStored == isFavorite) return false;
        if (isFavorite && !ClientInputLimits.CanStoreFavorite(tree.Count, alreadyStored)) return false;

        if (isFavorite)
        {
            tree.SetBool(itemCode, true);
        }
        else
        {
            tree.RemoveAttribute(itemCode);
        }

        attributes.MarkPathDirty(FavoritesAttributeKey);
        return true;
    }

    internal static IReadOnlySet<string> GetFavoriteKeys(SyncedTreeAttribute? attributes)
    {
        var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        ITreeAttribute? tree = attributes?.GetTreeAttribute(FavoritesAttributeKey);
        if (tree == null) return result;

        foreach (KeyValuePair<string, IAttribute> entry in tree)
        {
            if (entry.Value?.GetValue() is true)
            {
                result.Add(entry.Key);
            }
        }

        return result;
    }

    public static void ToggleFavoriteClient(
        ICoreClientAPI capi,
        PlayerState.PlayerStateRegistry state,
        ItemStack stack)
    {
        if (stack.Collectible?.Code == null) return;

        string key = GetItemKey(stack);
        if (!ClientInputLimits.IsValidFavoriteKey(key)) return;

        bool nextState = !state.IsFavorite(key);
        capi.Network.GetChannel("seraphqol")?.SendPacket(new UpdateFavoritePacket
        {
            ItemCode = key,
            IsFavorite = nextState
        });
    }

    public static string GetItemKey(ItemStack stack)
    {
        CollectibleObject? collectible = stack.Collectible;
        if (collectible?.Code == null) return string.Empty;
        return ItemCodeCache.GetValue(collectible, static value => value.Code?.ToString() ?? string.Empty);
    }
}
