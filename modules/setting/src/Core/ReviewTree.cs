namespace Modules.Setting;

internal sealed record ReviewRow(string Label, int Depth, string? Branch, int Count,
    SearchResult Entry, SettingDiff? Diff = null, bool IsField = false);

internal static class ReviewTree
{
    internal static List<ReviewRow> Build(IReadOnlyList<SearchResult> entries, SettingsDraft draft, HashSet<string> collapsed)
    {
        var rows = new List<ReviewRow>();
        Visit(entries.Where(e => draft.IsPending(e.Field.EffectiveId)), 0, 0, "", "");
        return rows;

        void Visit(IEnumerable<SearchResult> fields, int level, int depth, string prefix, string parent)
        {
            if (level == 3)
            {
                foreach (var entry in fields) AddField(entry, depth);
                return;
            }

            foreach (var group in fields.GroupBy(e => level switch
            {
                0 => e.Field.TabId, 1 => e.Field.SubTabId, _ => e.Field.SectionId
            }))
            {
                var first = group.First();
                string key = $"{prefix}/{group.Key.Length}:{group.Key}";
                string label = first.Groups[level];
                if (string.IsNullOrWhiteSpace(label) || label == parent)
                {
                    Visit(group, level + 1, depth, key, parent);
                    continue;
                }
                rows.Add(new(label, depth, key, group.Count(), first));
                if (!collapsed.Contains(key)) Visit(group, level + 1, depth + 1, key, label);
            }
        }

        void AddField(SearchResult entry, int depth)
        {
            string id = entry.Field.EffectiveId;
            var before = draft.Baseline[id];
            var after = draft.Values[id];
            var changes = SettingDiff.Compare(before, after).DefaultIfEmpty(new("", before, after)).ToList();
            if (changes[0].Path == "")
            {
                rows.Add(new(entry.Label, depth, null, 0, entry, changes[0], IsField: true));
                return;
            }
            string key = "field:" + id;
            rows.Add(new(entry.Label, depth, key, changes.Count, entry, IsField: true));
            if (collapsed.Contains(key)) return;
            foreach (var diff in changes)
                rows.Add(new(diff.Path, depth + 1, null, 0, entry, diff));
        }
    }
}
