using Modules.Setting;
using Newtonsoft.Json.Linq;
using SeraphQoL.Config;
using SeraphQoL.Fauna;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Datastructures;
using Vintagestory.API.Server;

namespace SeraphQoL.Loot;

/// <summary>
/// Applies an opt-in loot profile to harvestable entity behavior JSON at world load.
/// </summary>
public sealed class LootProfileService
{
    internal SettingsApplication PrepareChange(ICoreServerAPI api, SeraphQoLServerConfig before, SeraphQoLServerConfig after)
    {
        if (after.EnableLootProfile && (api.ModLoader.IsModEnabled("betterloot")
            || LootProfileLoader.Load(api.Assets, after.LootProfileId) == null))
            throw new InvalidOperationException("settings-error-loot-profile");
        return new(() => ApplyToEntityTypes(api, after), () => ApplyToEntityTypes(api, before));
    }

    private const string HarvestableBehaviorCode = "harvestable";
    private const string DropsByTypeKey = "dropsByType";

    private readonly List<(JArray Drops, JObject Entry)> _appliedDrops = new();

    public int ApplyToEntityTypes(ICoreServerAPI sapi, SeraphQoLServerConfig config)
    {
        Revert();

        if (!config.EnableLootProfile) return 0;

        if (sapi.ModLoader.IsModEnabled("betterloot"))
        {
            sapi.Logger.Warning(
                "[SeraphQoL] Loot profile '{0}' skipped: 'betterloot' is enabled and already patches the same harvest tables.",
                config.LootProfileId);
            return 0;
        }

        LootProfileDefinition? profile = LootProfileLoader.Load(sapi.Assets, config.LootProfileId);
        if (profile == null)
        {
            sapi.Logger.Warning("[SeraphQoL] Loot profile '{0}' could not be loaded or is invalid.", config.LootProfileId);
            return 0;
        }

        int addedDrops = 0;
        foreach (EntityProperties entityType in sapi.World.EntityTypes)
        {
            JsonObject? harvestable = FaunaAssetsService.FindServerBehavior(entityType, HarvestableBehaviorCode);
            if (harvestable?.Token?[DropsByTypeKey] is not JObject dropsByType) continue;

            string entityCode = entityType.Code?.ToString() ?? string.Empty;
            List<string> tierKeys = dropsByType.Properties().Select(p => p.Name).ToList();
            HashSet<string> existingCodes = CollectExistingCodes(dropsByType);

            IReadOnlyList<PlannedLootDrop> plan = LootProfilePlanner.BuildAdditions(
                profile,
                entityCode,
                tierKeys,
                existingCodes,
                code => CollectibleExists(sapi.World, code));

            foreach (PlannedLootDrop drop in plan)
            {
                if (dropsByType[drop.TierKey] is not JArray tierDrops) continue;

                JObject entry = BuildEntry(drop);
                tierDrops.Add(entry);
                _appliedDrops.Add((tierDrops, entry));
                addedDrops++;
            }
        }

        sapi.Logger.Notification(
            "[SeraphQoL] Loot profile '{0}' applied: {1} drop entries added.",
            profile.Id,
            addedDrops);
        return addedDrops;
    }

    public void Revert()
    {
        foreach ((JArray drops, JObject entry) in _appliedDrops)
        {
            drops.Remove(entry);
        }

        _appliedDrops.Clear();
    }

    private static HashSet<string> CollectExistingCodes(JObject dropsByType)
    {
        var codes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (JProperty tier in dropsByType.Properties())
        {
            if (tier.Value is not JArray drops) continue;
            foreach (JObject drop in drops.OfType<JObject>())
            {
                string? code = drop["code"]?.ToString();
                if (!string.IsNullOrWhiteSpace(code))
                {
                    codes.Add(LootProfilePlanner.QualifyCode(code));
                }
            }
        }

        return codes;
    }

    private static bool CollectibleExists(IWorldAccessor world, string code)
    {
        var location = new AssetLocation(code);
        return world.GetItem(location) != null || world.GetBlock(location) != null;
    }

    private static JObject BuildEntry(PlannedLootDrop drop)
    {
        var entry = new JObject
        {
            ["type"] = drop.Type,
            ["code"] = drop.Code,
            ["quantity"] = new JObject
            {
                ["avg"] = drop.Avg,
                ["var"] = drop.Var
            }
        };

        if (!string.IsNullOrWhiteSpace(drop.DropModByStat))
        {
            entry["dropModbyStat"] = drop.DropModByStat;
        }

        return entry;
    }
}
