using System.Globalization;

namespace SeraphQoL.Inventory;

public static class ItemActivityLogFormatter
{
    public static string FormatScan(
        long tick,
        int dirty,
        int scanned,
        int totalSlots,
        string? container,
        double elapsedMs,
        int deltaCount,
        bool fullScan)
    {
        return string.Format(
            CultureInfo.InvariantCulture,
            "tick={0} dirty={1} scanned={2} totalSlots={3} fullScan={4} container={5} elapsed={6:0.00}ms deltas={7}",
            tick,
            dirty,
            scanned,
            totalSlots,
            fullScan ? "true" : "false",
            string.IsNullOrWhiteSpace(container) ? "none" : container,
            elapsedMs,
            deltaCount);
    }

    public static string FormatDelta(ItemActivityRecord record, bool merged, string slots)
    {
        char sign = record.ActivityType is ItemActivityType.PickedUp or ItemActivityType.RetrievedFromContainer
            ? '+'
            : '-';
        string code = record.Item.Code ?? $"{record.Item.ItemClass}:{record.Item.ItemId}";

        return string.Format(
            CultureInfo.InvariantCulture,
            "event=#{0} {1}{2} '{3}' code={4} total={5} source={6} slots={7} merged={8}",
            record.EventId,
            sign,
            record.Quantity,
            record.DisplayName,
            code,
            record.TotalInPossession,
            record.ActivityType,
            string.IsNullOrWhiteSpace(slots) ? "unknown" : slots,
            merged ? "true" : "false");
    }

    public static string FormatOverlay(
        int queue,
        int visible,
        long cacheHits,
        long cacheMisses,
        long evictions,
        int textures,
        bool limitReached)
    {
        return string.Format(
            CultureInfo.InvariantCulture,
            "queue={0} visible={1} cacheHits={2} cacheMisses={3} evictions={4} textures={5} limitReached={6}",
            queue,
            visible,
            cacheHits,
            cacheMisses,
            evictions,
            textures,
            limitReached ? "true" : "false");
    }

    public static string FormatHistory(string action, long? eventId, int records)
    {
        return string.Format(
            CultureInfo.InvariantCulture,
            "action={0} event={1} records={2}",
            action,
            eventId.HasValue ? $"#{eventId.Value}" : "none",
            records);
    }
}
