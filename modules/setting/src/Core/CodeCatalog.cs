using Newtonsoft.Json.Linq;

namespace Modules.Setting;

internal sealed record CodeEntry(string Code, string Name, bool Block);

internal sealed class CodeCatalog(IEnumerable<CodeEntry> entries)
{
    private readonly CodeEntry[] all = entries.DistinctBy(e => e.Code, StringComparer.OrdinalIgnoreCase)
        .OrderBy(e => e.Name).ThenBy(e => e.Code).ToArray();

    internal List<CodeEntry> Find(string query, bool? block, string? pattern = null) => all.Where(e =>
        (block == null || block == e.Block) &&
        (e.Code.Contains(query, StringComparison.OrdinalIgnoreCase) || e.Name.Contains(query, StringComparison.CurrentCultureIgnoreCase)) &&
        (pattern == null || (pattern.EndsWith('*') ? e.Code.StartsWith(pattern[..^1], StringComparison.OrdinalIgnoreCase)
            : e.Code.Equals(pattern, StringComparison.OrdinalIgnoreCase)))).ToList();

    public static bool Valid(string? code, bool patterns) => code is { Length: > 0 and <= 256 }
        && !code.Any(char.IsWhiteSpace) && code.IndexOf(':') > 0 && code.IndexOf(':') == code.LastIndexOf(':')
        && code[^1] != ':' && !(patterns ? code[..^1] : code).Contains('*');

    internal static bool Insert(JObject map, string group, string code, double? price)
    {
        if (price is double n)
        {
            if (!double.IsFinite(n) || n is < 0 or > 1e6 || map.GetValue(code, StringComparison.OrdinalIgnoreCase) != null) return false;
            map[code] = n;
            return true;
        }
        if (group.Length is 0 or > 256 || group.Any(char.IsWhiteSpace) || group[..^1].Contains('*')) return false;
        var token = map.GetValue(group, StringComparison.OrdinalIgnoreCase);
        if (token == null) map[group] = new JArray(code);
        else if (token is JArray list && !list.Any(v => code.Equals(v.Value<string>(), StringComparison.OrdinalIgnoreCase))) list.Add(code);
        else return false;
        return true;
    }
}
