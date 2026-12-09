using System.Text;
using Modules.Utils.Inventory;
using Vintagestory.API.Datastructures;

namespace SeraphQoL.Inventory;

/// <summary>
/// Builds the merge identity used to decide whether two stacks may collapse during sorting.
/// It mirrors every stack property except temperature, which is always blended by quantity when
/// stacks merge. Perishables additionally ignore durability and the perish transition state
/// because the planner compares freshness and temperature separately.
/// </summary>
public static class ItemMergeIdentity
{
    private const string PerishTransitionKey = "transitionstate";

    private static readonly HashSet<string> TransientAttributeKeys =
        new(StringComparer.Ordinal) { "temperature" };

    private static readonly HashSet<string> PerishableIgnoredAttributeKeys =
        new(StringComparer.Ordinal) { "temperature", PerishTransitionKey };

    public static string Build(
        string stackClass,
        int collectibleId,
        ITreeAttribute? attributes,
        int remainingDurability,
        bool isPerishable)
    {
        var builder = new StringBuilder(64);
        builder.Append(stackClass).Append(':').Append(collectibleId);

        if (!isPerishable)
        {
            builder.Append("|dur=").Append(remainingDurability);
        }

        string? serializedAttributes = ItemStackResolver.SerializeAttributes(
            attributes,
            isPerishable ? PerishableIgnoredAttributeKeys : TransientAttributeKeys);

        if (serializedAttributes != null)
        {
            builder.Append('|').Append(serializedAttributes);
        }

        return builder.ToString();
    }
}
