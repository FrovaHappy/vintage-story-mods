using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Modules.Setting;

internal sealed class EditHistory<T>(int limit = 64, int budget = 4 * 1024 * 1024)
{
    private readonly List<(T Before, T After, int Size)> entries = [];
    private int cursor, size;
    internal void Clear()
    {
        entries.Clear();
        cursor = size = 0;
    }

    internal void RemoveLast()
    {
        if (cursor == 0 || cursor != entries.Count) return;
        size -= entries[^1].Size;
        entries.RemoveAt(--cursor);
    }

    internal void Push(T before, T after, int bytes, bool replace = false)
    {
        if (replace) RemoveLast();
        while (entries.Count > cursor)
        {
            size -= entries[^1].Size;
            entries.RemoveAt(entries.Count - 1);
        }
        if (bytes > budget) { Clear(); return; }
        entries.Add((before, after, bytes));
        size += bytes;
        while (size > budget || entries.Count > limit)
        {
            size -= entries[0].Size;
            entries.RemoveAt(0);
        }
        cursor = entries.Count;
    }

    internal bool Move(bool redo, out T value)
    {
        if (redo ? cursor == entries.Count : cursor == 0)
        {
            value = default!;
            return false;
        }
        value = redo ? entries[cursor++].After : entries[--cursor].Before;
        return true;
    }
}

internal sealed record SettingDiff(string Path, JToken? Before, JToken? After)
{
    internal static IEnumerable<SettingDiff> Compare(JToken? before, JToken? after, string path = "")
    {
        if (JToken.DeepEquals(before, after)) yield break;
        if (before is JObject a && after is JObject b)
        {
            foreach (var name in a.Properties().Concat(b.Properties()).Select(p => p.Name).Distinct())
            {
                var child = path + "/" + name.Replace("~", "~0").Replace("/", "~1");
                foreach (var diff in Compare(a[name], b[name], child)) yield return diff;
            }
        }
        else if (before is JArray left && after is JArray right)
        {
            for (int i = 0; i < Math.Max(left.Count, right.Count); i++)
                foreach (var diff in Compare(i < left.Count ? left[i] : null, i < right.Count ? right[i] : null, $"{path}/{i}"))
                    yield return diff;
        }
        else yield return new(path, before, after);
    }
}

public sealed partial class SettingsDraft
{
    private sealed record Entry(string Id, JToken Value, bool Inherit, bool Conflict)
    {
        internal int Bytes => 96 + 2 * (Id.Length + Value.ToString(Formatting.None, []).Length);
    }

    private readonly EditHistory<Entry[]> history = new();
    private string? editing;
    private Entry[]? initial;

    public SettingDescriptor? Blocker(string id)
    {
        SettingDescriptor? blocker = null;
        var field = Workspace.Field(id);
        while (field?.Requires is { } parent)
        {
            field = Workspace.Field(parent);
            if (Values[parent].Value<bool>() != true) blocker = field;
        }
        return blocker;
    }

    public bool CanEdit(string id) => !IsReadOnly(id) && Blocker(id) == null;
    internal string? Example(SettingDescriptor field)
    {
        if (field.Example == null) return null;
        try { return field.Example(Values[field.EffectiveId].Value<double>()); }
        catch (Exception ex)
        {
            SettingLog.Write("Settings", $"Example failed for {field.EffectiveId}: {ex.Message}");
            return null;
        }
    }

    internal bool Edit(string id, SettingRawValue raw, bool continuous) =>
        CanEdit(id) && Change(() => SetCore(id, raw), continuous ? id : null);

    internal void FinishEdit() { editing = null; initial = null; }
    internal void ClearHistory() { FinishEdit(); history.Clear(); }
    private Entry Capture(string id) => new(id, Values[id], Inherited.Contains(id), Conflicts.Contains(id));
    private bool Changed(Entry e) => !JToken.DeepEquals(Values[e.Id], e.Value) ||
        Inherited.Contains(e.Id) != e.Inherit || Conflicts.Contains(e.Id) != e.Conflict;

    private bool Change(Func<bool> action, string? group = null)
    {
        // Normalization replaces tokens. Keep references only for comparison, clone retained deltas.
        var before = Values.Keys.Select(Capture).ToArray();
        if (!action()) return false;
        if (!before.Any(Changed)) return true;
        bool merge = group != null && editing == group && initial != null;
        if (merge) before = initial!;
        editing = group;
        initial = group == null ? null : before;
        var changes = before.Where(Changed).ToArray();
        if (changes.Length == 0)
        {
            history.RemoveLast();
            FinishEdit();
            return true;
        }
        var after = changes.Select(e => Capture(e.Id)).ToArray();
        int size = changes.Sum(e => e.Bytes) + after.Sum(e => e.Bytes);
        static Entry Copy(Entry e) => e with { Value = e.Value.DeepClone() };
        history.Push(changes.Select(Copy).ToArray(), after.Select(Copy).ToArray(), size, merge);
        return true;
    }

    public bool Undo() => Restore(false);
    public bool Redo() => Restore(true);
    private bool Restore(bool redo)
    {
        FinishEdit();
        if (Workspace.Blocked || !history.Move(redo, out var changes)) return false;
        if (changes.Any(e => IsReadOnly(e.Id))) { ClearHistory(); return false; }
        foreach (var e in changes)
        {
            Values[e.Id] = e.Value.DeepClone();
            if (e.Inherit) Inherited.Add(e.Id); else Inherited.Remove(e.Id);
            if (e.Conflict) Conflicts.Add(e.Id); else Conflicts.Remove(e.Id);
        }
        return true;
    }

    public bool Revert(string id) => Values.ContainsKey(id) && IsPending(id) && !IsReadOnly(id) && Change(() =>
    {
        Values[id] = Baseline[id].DeepClone();
        Inherited.Remove(id);
        Conflicts.Remove(id);
        Workspace.NormalizeDraft(this, null);
        return true;
    });
}
