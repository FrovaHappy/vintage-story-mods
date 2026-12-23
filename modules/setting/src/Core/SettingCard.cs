namespace Modules.Setting;

internal static class SettingCard
{
    public static List<List<SettingDescriptor>> Rows(IEnumerable<SettingDescriptor> fields, double width)
    {
        int columns = Math.Max(1, (int)(width / 280));
        var rows = new List<List<SettingDescriptor>>();
        foreach (var field in fields)
        {
            if (field.CardRow <= 0 || rows.Count == 0 || rows[^1].Count >= columns ||
                rows[^1][0].CardRow != field.CardRow)
                rows.Add([]);
            rows[^1].Add(field);
        }
        return rows;
    }
}

// Icon and Group are registered GUI icon names. Label is optional localized search text.
public sealed record SettingGridChoice(string Value, string Icon, string Group, string Label = "");

internal sealed class SettingGrid
{
    private const int Capacity = 24;
    private readonly SettingGridChoice[] all;
    private SettingGridChoice[] matches = [];
    public string Selected { get; set; }
    public string[] Groups { get; }
    public string? Group { get; private set; }
    public int Page { get; private set; }
    public int Pages => Math.Max(1, (matches.Length + Capacity - 1) / Capacity);
    public SettingGridChoice[] Visible => matches.Skip(Page * Capacity).Take(Capacity).ToArray();

    public SettingGrid(SettingGridChoice[] choices, string current)
    {
        all = choices.DistinctBy(c => c.Value).ToArray();
        Groups = all.Select(c => c.Group).Distinct().ToArray();
        Selected = current;
        Show(all.FirstOrDefault(c => c.Value == current)?.Group ?? Groups.FirstOrDefault());
    }

    public void Show(string? group)
    {
        Group = group;
        matches = all.Where(c => c.Group == group).ToArray();
        Page = Math.Max(0, Array.FindIndex(matches, c => c.Value == Selected)) / Capacity;
    }

    public void Search(string query)
    {
        Group = null;
        string term = query.Trim();
        matches = all.Where(c => c.Value.Contains(term, StringComparison.OrdinalIgnoreCase) ||
            c.Label.Contains(term, StringComparison.CurrentCultureIgnoreCase)).ToArray();
        Page = 0;
    }

    public void Move(int direction) => Page = (Page + direction + Pages) % Pages;
}
