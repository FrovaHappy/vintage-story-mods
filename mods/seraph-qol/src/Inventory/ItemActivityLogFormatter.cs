using System.Globalization;

namespace SeraphQoL.Inventory;

public static class ItemActivityLogFormatter
{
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
