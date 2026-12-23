namespace SeraphAtlas;

// Client-side catalog. A trailing wildcard matches variants in one explicit domain.
internal sealed class ExtraMarker
{
    public const string FileName = "seraphatlas-markers.json";
    public string Code { get; set; } = "";
    public string Kind { get; set; } = "block";
    public string Name { get; set; } = "";
    public string Icon { get; set; } = "star1";
    public string Color { get; set; } = "#FFDF68";
    public int Radius { get; set; }
    public bool Pin { get; set; }

    internal bool Valid => Code is { Length: > 2 and <= 256 } && Code.IndexOf(':') > 0 &&
        (Code.IndexOf('*') == -1 || Code.IndexOf('*') == Code.Length - 1) &&
        Kind is "block" or "entity" && Radius is >= 0 and <= 128 &&
        MarkerRule.ValidName(Name) && MarkerRule.ValidIcon(Icon) && MarkerRule.ValidColor(Color);

    public static MarkerStyle? Match(ExtraMarker[] rules, string code, bool entity, int radius,
        Func<string, bool> available)
    {
        foreach (var rule in rules)
        {
            if (rule == null || rule.Kind != (entity ? "entity" : "block") || !rule.Valid) continue;
            bool matches = rule.Code.EndsWith('*')
                ? code.AsSpan().StartsWith(rule.Code.AsSpan(0, rule.Code.Length - 1), StringComparison.Ordinal)
                : code == rule.Code;
            if (matches && available(rule.Icon))
                return new(rule.Name.Trim(), rule.Icon, rule.Color, rule.Radius == 0 ? radius : rule.Radius, rule.Pin);
        }
        return null;
    }
}
