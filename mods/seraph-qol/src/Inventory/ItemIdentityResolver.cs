using Modules.Utils.Inventory;
using Vintagestory.API.Common;

namespace SeraphQoL.Inventory;

/// <summary>
/// Shared conversion from a game item stack to the identity used for possession and
/// world-item correlation.
/// </summary>
public static class ItemIdentityResolver
{
    public static ItemIdentity FromItemStack(ItemStack? stack)
    {
        if (stack == null) return default;

        string itemClass = stack.Class == EnumItemClass.Item ? "item" : "block";
        string? attributesBase64 = ItemStackResolver.SerializeIdentityAttributes(stack.Attributes);

        return new ItemIdentity(
            stack.Id,
            itemClass,
            stack.Collectible?.Code?.ToShortString(),
            AttributesBase64: attributesBase64);
    }
}
