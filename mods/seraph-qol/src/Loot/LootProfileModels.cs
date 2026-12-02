using Newtonsoft.Json;

namespace SeraphQoL.Loot;

public sealed class LootProfileDefinition
{
    [JsonProperty("id")] public string Id { get; set; } = string.Empty;
    [JsonProperty("entities")] public List<LootEntityRule> Entities { get; set; } = new();
}

public sealed class LootEntityRule
{
    [JsonProperty("entityPatterns")] public List<string> EntityPatterns { get; set; } = new();
    [JsonProperty("tiers")] public List<LootTierRule> Tiers { get; set; } = new();
}

public sealed class LootTierRule
{
    [JsonProperty("tierPatterns")] public List<string> TierPatterns { get; set; } = new();
    [JsonProperty("drops")] public List<LootDropDefinition> Drops { get; set; } = new();
}

public sealed class LootDropDefinition
{
    [JsonProperty("type")] public string Type { get; set; } = "item";
    [JsonProperty("code")] public string Code { get; set; } = string.Empty;
    [JsonProperty("avg")] public double Avg { get; set; }
    [JsonProperty("var")] public double Var { get; set; }
    [JsonProperty("dropModByStat")] public string? DropModByStat { get; set; }
}

public sealed record PlannedLootDrop(
    string TierKey,
    string Type,
    string Code,
    double Avg,
    double Var,
    string? DropModByStat);
