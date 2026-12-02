using SeraphQoL.Common;

namespace SeraphQoL.Loot;

/// <summary>
/// Resolves which profile drops apply to one entity and tier set. Pure domain.
/// </summary>
public static class LootProfilePlanner
{
    private const string GameDomain = "game";

    public static IReadOnlyList<PlannedLootDrop> BuildAdditions(
        LootProfileDefinition profile,
        string entityCode,
        IReadOnlyList<string> availableTierKeys,
        IReadOnlySet<string> existingCodes,
        Func<string, bool> itemExists)
    {
        var additions = new List<PlannedLootDrop>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (LootEntityRule entityRule in profile.Entities ?? [])
        {
            if (entityRule?.EntityPatterns == null) continue;
            if (!CodePatternMatcher.MatchesAny(entityCode, entityRule.EntityPatterns)) continue;

            foreach (LootTierRule tierRule in entityRule.Tiers ?? [])
            {
                if (tierRule?.TierPatterns == null) continue;

                foreach (string tierKey in availableTierKeys)
                {
                    if (!CodePatternMatcher.MatchesAny(tierKey, tierRule.TierPatterns)) continue;

                    foreach (LootDropDefinition drop in tierRule.Drops ?? [])
                    {
                        if (drop == null) continue;
                        string code = QualifyCode(drop.Code);
                        if (code.Length == 0) continue;
                        if (!itemExists(code)) continue;
                        if (existingCodes.Contains(code)) continue;
                        if (!seen.Add($"{tierKey}|{code}")) continue;

                        additions.Add(new PlannedLootDrop(
                            tierKey,
                            NormalizeType(drop.Type),
                            code,
                            drop.Avg,
                            drop.Var,
                            string.IsNullOrWhiteSpace(drop.DropModByStat) ? null : drop.DropModByStat.Trim()));
                    }
                }
            }
        }

        return additions;
    }

    public static string QualifyCode(string? code)
    {
        if (string.IsNullOrWhiteSpace(code)) return string.Empty;
        string trimmed = code.Trim();
        return trimmed.Contains(':') ? trimmed : $"{GameDomain}:{trimmed}";
    }

    private static string NormalizeType(string? type) =>
        string.Equals(type, "block", StringComparison.OrdinalIgnoreCase) ? "block" : "item";
}
