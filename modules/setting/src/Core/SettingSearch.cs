using System.Globalization;

namespace Modules.Setting;

internal enum SearchFilter { All, Modified, Customized, Server, Favorites }

internal sealed record SearchResult(string ModId, SettingDescriptor Field, string Label, string Path, string Text, string[] Groups);

internal sealed class SettingSearch
{
    public const string PathSeparator = " / ";
    private readonly List<SearchResult> entries = [];
    internal IReadOnlyList<SearchResult> Entries => entries;

    public static bool CanSearch(string query)
    {
        var elements = StringInfo.GetTextElementEnumerator(query);
        int count = 0;
        while (elements.MoveNext())
            if (!char.IsWhiteSpace(query[elements.ElementIndex]) && ++count == 2) return true;
        return false;
    }

    public void Add(string modId, string name, SettingRegistry schema, Func<string, string> translate)
    {
        string Local(string key, string fallback) => string.IsNullOrWhiteSpace(key) ? fallback : translate(key);
        static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

        foreach (var group in schema.Descriptors.Where(d => d.IsVisible)
                     .GroupBy(d => (d.TabId, d.SubTabId, d.SectionId)))
        {
            var (tab, sub, section) = group.Key;
            string[] parts =
            [
                name,
                Local(schema.Tabs.FirstOrDefault(t => Same(t.Id, tab))?.LabelKey ?? "", tab),
                Local(schema.SubTabs.FirstOrDefault(t => Same(t.TabId, tab) && Same(t.Id, sub))?.LabelKey ?? "", sub),
                Local(schema.Sections.FirstOrDefault(s => Same(s.TabId, tab) && Same(s.SubTabId, sub)
                    && Same(s.Id, section))?.LabelKey ?? "", section)
            ];
            string path = string.Join(PathSeparator, parts.Where(p => !string.IsNullOrWhiteSpace(p)).Distinct());
            string[] groups = parts[1..];
            foreach (var d in group.OrderBy(d => d.Order))
            {
                string label = Local(d.LabelKey, d.JsonKey);
                string text = $"{modId} {path} {label} {Local(d.HelpKey, "")} {d.EffectiveId} {d.JsonKey}";
                entries.Add(new(modId, d, label, path, text, groups));
            }
        }
    }

    public List<SearchResult> Find(string query, SearchFilter filter, SettingsDraft? draft = null, SettingPreferences? prefs = null)
    {
        if (!CanSearch(query) && !(filter == SearchFilter.Favorites && query.Length == 0)) return [];
        var terms = query.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        return entries.Where(entry =>
        {
            if (!terms.All(term => CultureInfo.InvariantCulture.CompareInfo.IndexOf(entry.Text, term,
                    CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0)) return false;
            var field = entry.Field;
            return filter switch
            {
                SearchFilter.Modified => draft?.IsPending(field.EffectiveId) == true,
                SearchFilter.Customized => draft?.GetState(field.EffectiveId).SavedNonDefault == true,
                SearchFilter.Server => field.Authority == SettingAuthority.Server,
                SearchFilter.Favorites => prefs?.Has(entry.ModId, field.EffectiveId) == true,
                _ => true
            };
        }).ToList();
    }
}
