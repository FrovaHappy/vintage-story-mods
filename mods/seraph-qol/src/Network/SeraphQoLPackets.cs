using System.ComponentModel;
using ProtoBuf;
using SeraphQoL.Alloy;
using SeraphQoL.PlayerState;
using SeraphQoL.Policy;
using Vintagestory.API.MathTools;

namespace SeraphQoL.Network;

[ProtoContract]
public sealed class ServerPolicySyncPacket
{
    [ProtoMember(1)] public bool EnableFaunaRebalance { get; set; }
    [ProtoMember(2)] public double SmallPreyHealthMultiplier { get; set; }
    [ProtoMember(3)] public double MediumLargePreyHealthMultiplier { get; set; }
    [ProtoMember(4)] public double PredatorHealthMultiplier { get; set; }
    [ProtoMember(5)] public double MeatDropMultiplier { get; set; }
    [ProtoMember(6)] public double FatDropMultiplier { get; set; }
    [ProtoMember(7)] public double HideDropMultiplier { get; set; }
    [ProtoMember(8)] public double ByproductDropMultiplier { get; set; }
    [ProtoMember(9)] public bool ScaleDomesticatedHealth { get; set; }
    [ProtoMember(10)] public bool ScaleDomesticatedDrops { get; set; }
    [ProtoMember(11)] public bool EnableInventoryManagement { get; set; }
    [ProtoMember(12)] public bool EnableStoreNearby { get; set; }
    [ProtoMember(13)] public int StoreNearbyRadius { get; set; }
    [ProtoMember(14)] public bool RequireLandClaimPermission { get; set; }
    [ProtoMember(15)] public bool AllowHotbarRefill { get; set; }
    [ProtoMember(16)] public bool AllowProjectileTracker { get; set; }
    [ProtoMember(17)] public bool EnableStackSizeModifier { get; set; }
    [ProtoMember(18)] public double GlobalStackMultiplier { get; set; } = 1.0;
    [ProtoMember(19)] public double BuildingBlocksStackMultiplier { get; set; } = 1.0;
    [ProtoMember(20)] public double ResourcesStackMultiplier { get; set; } = 1.0;
    [ProtoMember(21)] public double FoodStackMultiplier { get; set; } = 1.0;
    [ProtoMember(22)] public double MiscStackMultiplier { get; set; } = 1.0;
    [ProtoMember(23)] public bool AllowUnstackableContainersAndFurniture { get; set; }
    [ProtoMember(24)] public int EmptyContainersMaxStack { get; set; } = 1;
    [ProtoMember(25)] public int FurnitureUtilityMaxStack { get; set; } = 1;
    [ProtoMember(26)] public int ClothingMaxStack { get; set; } = 1;
    [ProtoMember(27)] public int MaxStackSizeCap { get; set; } = 512;
    [ProtoMember(28)] public List<string> StackSizeBlacklist { get; set; } = new();
    [ProtoMember(29)] public List<string> StackSizeOverridePatterns { get; set; } = new();
    [ProtoMember(30)] public List<int> StackSizeOverrideValues { get; set; } = new();
    [ProtoMember(31)] public bool EnableBackpackExpansion { get; set; }
    [ProtoMember(32)] public double GlobalBackpackMultiplier { get; set; } = 1.0;
    [ProtoMember(33)] public double StandardBackpacksMultiplier { get; set; } = 1.0;
    [ProtoMember(34)] public double SpecializedBagsMultiplier { get; set; } = 1.0;
    [ProtoMember(35)] public double SaddlebagsMultiplier { get; set; } = 1.0;
    [ProtoMember(36)] public double ModdedBackpacksMultiplier { get; set; } = 1.0;
    [ProtoMember(37)] public int MaxBackpackSlotsCap { get; set; } = 64;
    [ProtoMember(38)] public List<string> BackpackBlacklist { get; set; } = new();
    [ProtoMember(39)] public List<string> BackpackOverridePatterns { get; set; } = new();
    [ProtoMember(40)] public List<int> BackpackOverrideValues { get; set; } = new();
    [ProtoMember(41)] public bool AllowHandbookNearbyCrafting { get; set; } = true;
    [ProtoMember(42)] public bool EnableAutoLoot { get; set; }
    [ProtoMember(43)] public bool AutoLootRequireSneak { get; set; }
    [ProtoMember(44)] public bool AutoLootSkipPlayerCorpses { get; set; }
    [ProtoMember(45)] public int AutoLootMaxDistance { get; set; } = 6;
    [ProtoMember(46)] public List<string> AutoLootBlacklist { get; set; } = new();
    [ProtoMember(47)] public bool AllowSortingRuinedContainers { get; set; }
    [ProtoMember(49)] public bool EnableBloomeryCalculator { get; set; } = true;
    [ProtoMember(50)] public int BloomeryCapacityMultiplier { get; set; } = 1;
    [ProtoMember(51), DefaultValue(true)] public bool BloomeryMixedFuelEnabled { get; set; } = true;
    [ProtoMember(52)] public bool BloomeryAllowMenuWhileBurning { get; set; }
    [ProtoMember(53)] public bool BloomeryAllowEarlyExtinguish { get; set; }
    [ProtoMember(54)] public bool BloomeryFastIgnition { get; set; }
    [ProtoMember(48)] public uint Version { get; set; }

    public static ServerPolicySyncPacket FromPolicy(SharedPolicy policy)
    {
        FaunaPolicy fauna = policy.Fauna;
        StackPolicy stacks = policy.Stacks;
        BackpackPolicy backpacks = policy.Backpacks;
        InventoryPolicy inventory = policy.Inventory;
        AutoLootPolicy autoLoot = policy.AutoLoot;
        (List<string> overridePatterns, List<int> overrideValues) = SplitOverrideDictionary(stacks.Overrides);
        (List<string> backpackPatterns, List<int> backpackValues) = SplitOverrideDictionary(backpacks.Overrides);

        return new ServerPolicySyncPacket
        {
            Version = policy.Version,
            EnableFaunaRebalance = fauna.Enabled,
            SmallPreyHealthMultiplier = fauna.SmallPreyHealthMultiplier,
            MediumLargePreyHealthMultiplier = fauna.MediumLargePreyHealthMultiplier,
            PredatorHealthMultiplier = fauna.PredatorHealthMultiplier,
            MeatDropMultiplier = fauna.MeatDropMultiplier,
            FatDropMultiplier = fauna.FatDropMultiplier,
            HideDropMultiplier = fauna.HideDropMultiplier,
            ByproductDropMultiplier = fauna.ByproductDropMultiplier,
            ScaleDomesticatedHealth = fauna.ScaleDomesticatedHealth,
            ScaleDomesticatedDrops = fauna.ScaleDomesticatedDrops,
            EnableInventoryManagement = inventory.Enabled,
            EnableStoreNearby = inventory.StoreNearbyEnabled,
            StoreNearbyRadius = inventory.StoreNearbyRadius,
            RequireLandClaimPermission = inventory.RequireLandClaimPermission,
            AllowHotbarRefill = inventory.AllowHotbarRefill,
            AllowProjectileTracker = inventory.AllowProjectileTracker,
            EnableStackSizeModifier = stacks.Enabled,
            GlobalStackMultiplier = stacks.GlobalMultiplier,
            BuildingBlocksStackMultiplier = stacks.BuildingBlocksMultiplier,
            ResourcesStackMultiplier = stacks.ResourcesMultiplier,
            FoodStackMultiplier = stacks.FoodMultiplier,
            MiscStackMultiplier = stacks.MiscMultiplier,
            AllowUnstackableContainersAndFurniture = stacks.AllowUnstackableContainersAndFurniture,
            EmptyContainersMaxStack = stacks.EmptyContainersMaxStack,
            FurnitureUtilityMaxStack = stacks.FurnitureUtilityMaxStack,
            ClothingMaxStack = stacks.ClothingMaxStack,
            MaxStackSizeCap = stacks.MaxStackSizeCap,
            StackSizeBlacklist = stacks.Blacklist.ToList(),
            StackSizeOverridePatterns = overridePatterns,
            StackSizeOverrideValues = overrideValues,
            EnableBackpackExpansion = backpacks.Enabled,
            GlobalBackpackMultiplier = backpacks.GlobalMultiplier,
            StandardBackpacksMultiplier = backpacks.StandardBackpacksMultiplier,
            SpecializedBagsMultiplier = backpacks.SpecializedBagsMultiplier,
            SaddlebagsMultiplier = backpacks.SaddlebagsMultiplier,
            ModdedBackpacksMultiplier = backpacks.ModdedBackpacksMultiplier,
            MaxBackpackSlotsCap = backpacks.MaxSlotsCap,
            BackpackBlacklist = backpacks.Blacklist.ToList(),
            BackpackOverridePatterns = backpackPatterns,
            BackpackOverrideValues = backpackValues,
            AllowHandbookNearbyCrafting = inventory.AllowHandbookNearbyCrafting,
            EnableAutoLoot = autoLoot.Enabled,
            AutoLootRequireSneak = autoLoot.RequireSneak,
            AutoLootSkipPlayerCorpses = autoLoot.SkipPlayerCorpses,
            AutoLootMaxDistance = autoLoot.MaxDistance,
            AutoLootBlacklist = autoLoot.Blacklist.ToList(),
            AllowSortingRuinedContainers = inventory.AllowSortingRuinedContainers,
            EnableBloomeryCalculator = inventory.BloomeryCalculatorEnabled,
            BloomeryCapacityMultiplier = inventory.BloomeryCapacityMultiplier,
            BloomeryMixedFuelEnabled = inventory.BloomeryMixedFuelEnabled,
            BloomeryAllowMenuWhileBurning = inventory.BloomeryAllowMenuWhileBurning,
            BloomeryAllowEarlyExtinguish = inventory.BloomeryAllowEarlyExtinguish,
            BloomeryFastIgnition = inventory.BloomeryFastIgnition
        };
    }

    public SharedPolicy ToPolicy()
    {
        Dictionary<string, int> overrides = MergeOverrideDictionary(StackSizeOverridePatterns, StackSizeOverrideValues);
        Dictionary<string, int> backpackOverrides = MergeOverrideDictionary(BackpackOverridePatterns, BackpackOverrideValues);

        return new SharedPolicy
        {
            Version = Version,
            Fauna = new FaunaPolicy
            {
                Enabled = EnableFaunaRebalance,
                SmallPreyHealthMultiplier = SmallPreyHealthMultiplier,
                MediumLargePreyHealthMultiplier = MediumLargePreyHealthMultiplier,
                PredatorHealthMultiplier = PredatorHealthMultiplier,
                MeatDropMultiplier = MeatDropMultiplier,
                FatDropMultiplier = FatDropMultiplier,
                HideDropMultiplier = HideDropMultiplier,
                ByproductDropMultiplier = ByproductDropMultiplier,
                ScaleDomesticatedHealth = ScaleDomesticatedHealth,
                ScaleDomesticatedDrops = ScaleDomesticatedDrops,
                IncludeAquaticFauna = false,
                Whitelist = new HashSet<string>(),
                Blacklist = new HashSet<string>()
            },
            Stacks = new StackPolicy
            {
                Enabled = EnableStackSizeModifier,
                GlobalMultiplier = GlobalStackMultiplier,
                BuildingBlocksMultiplier = BuildingBlocksStackMultiplier,
                ResourcesMultiplier = ResourcesStackMultiplier,
                FoodMultiplier = FoodStackMultiplier,
                MiscMultiplier = MiscStackMultiplier,
                AllowUnstackableContainersAndFurniture = AllowUnstackableContainersAndFurniture,
                EmptyContainersMaxStack = EmptyContainersMaxStack,
                FurnitureUtilityMaxStack = FurnitureUtilityMaxStack,
                ClothingMaxStack = ClothingMaxStack,
                MaxStackSizeCap = MaxStackSizeCap,
                Blacklist = new HashSet<string>(StackSizeBlacklist, StringComparer.OrdinalIgnoreCase),
                Overrides = overrides
            },
            Backpacks = new BackpackPolicy
            {
                Enabled = EnableBackpackExpansion,
                GlobalMultiplier = GlobalBackpackMultiplier,
                StandardBackpacksMultiplier = StandardBackpacksMultiplier,
                SpecializedBagsMultiplier = SpecializedBagsMultiplier,
                SaddlebagsMultiplier = SaddlebagsMultiplier,
                ModdedBackpacksMultiplier = ModdedBackpacksMultiplier,
                MaxSlotsCap = MaxBackpackSlotsCap,
                Blacklist = new HashSet<string>(BackpackBlacklist, StringComparer.OrdinalIgnoreCase),
                Overrides = backpackOverrides
            },
            Inventory = new InventoryPolicy
            {
                Enabled = EnableInventoryManagement,
                StoreNearbyEnabled = EnableStoreNearby,
                StoreNearbyRadius = StoreNearbyRadius,
                RequireLandClaimPermission = RequireLandClaimPermission,
                AdditionalContainerWhitelist = new HashSet<string>(),
                ContainerBlacklist = new HashSet<string>(),
                AllowHotbarRefill = AllowHotbarRefill,
                AllowProjectileTracker = AllowProjectileTracker,
                AllowHandbookNearbyCrafting = AllowHandbookNearbyCrafting,
                AllowSortingRuinedContainers = AllowSortingRuinedContainers,
                BloomeryCalculatorEnabled = EnableBloomeryCalculator,
                BloomeryCapacityMultiplier = BloomeryCapacityMultiplier,
                BloomeryMixedFuelEnabled = BloomeryMixedFuelEnabled,
                BloomeryAllowMenuWhileBurning = BloomeryAllowMenuWhileBurning,
                BloomeryAllowEarlyExtinguish = BloomeryAllowEarlyExtinguish,
                BloomeryFastIgnition = BloomeryFastIgnition
            },
            AutoLoot = new AutoLootPolicy
            {
                Enabled = EnableAutoLoot,
                RequireSneak = AutoLootRequireSneak,
                SkipPlayerCorpses = AutoLootSkipPlayerCorpses,
                MaxDistance = AutoLootMaxDistance,
                Blacklist = new HashSet<string>(AutoLootBlacklist, StringComparer.OrdinalIgnoreCase)
            }
        };
    }

    private static (List<string> Patterns, List<int> Values) SplitOverrideDictionary(IReadOnlyDictionary<string, int> source)
    {
        var patterns = new List<string>(source.Count);
        var values = new List<int>(source.Count);
        foreach ((string pattern, int value) in source)
        {
            patterns.Add(pattern);
            values.Add(value);
        }
        return (patterns, values);
    }

    private static Dictionary<string, int> MergeOverrideDictionary(IReadOnlyList<string> patterns, IReadOnlyList<int> values)
    {
        var result = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        int count = Math.Min(patterns.Count, values.Count);
        for (int i = 0; i < count; i++)
        {
            string pattern = patterns[i];
            if (!string.IsNullOrWhiteSpace(pattern))
            {
                result[pattern] = values[i];
            }
        }
        return result;
    }
}

[ProtoContract]
public sealed class SortInventoryPacket
{
    [ProtoMember(1)] public string InventoryId { get; set; } = string.Empty;
    [ProtoMember(2)] public int SortOrder { get; set; }
    [ProtoMember(3)] public bool SortHotbarWithBackpack { get; set; }
    [ProtoMember(4)] public bool StackPerishables { get; set; }
    [ProtoMember(5)] public bool SkipFavoritesWhenSorting { get; set; }
}

[ProtoContract]
public sealed class QuickStorePacket
{
    [ProtoMember(1)] public string InventoryId { get; set; } = string.Empty;
    [ProtoMember(2)] public bool StackPerishables { get; set; }
    [ProtoMember(3)] public bool IncludeHotbar { get; set; }
}

[ProtoContract]
public sealed class StoreNearbyPacket
{
    [ProtoMember(1)] public bool StackPerishables { get; set; }
    [ProtoMember(2)] public bool IncludeHotbar { get; set; }
}

[ProtoContract]
public sealed class UpdateFavoritePacket
{
    [ProtoMember(1)] public string ItemCode { get; set; } = string.Empty;
    [ProtoMember(2)] public bool IsFavorite { get; set; }
}

[ProtoContract]
public sealed class UpdateLockedSlotsPacket
{
    [ProtoMember(1)] public string InventoryClass { get; set; } = string.Empty;
    [ProtoMember(2)] public List<int> SlotIndices { get; set; } = new();
}

[ProtoContract]
public sealed class PlayerLockedSlotsPacket
{
    [ProtoMember(1)] public string InventoryClass { get; set; } = string.Empty;
    [ProtoMember(2)] public List<int> SlotIndices { get; set; } = new();
}

[ProtoContract]
public sealed class PlayerStateSyncPacket
{
    [ProtoMember(1)] public uint Version { get; set; }
    [ProtoMember(2)] public List<string> Favorites { get; set; } = new();
    [ProtoMember(3)] public List<PlayerLockedSlotsPacket> LockedSlots { get; set; } = new();

    public static PlayerStateSyncPacket FromSnapshot(PlayerStateSnapshot snapshot)
    {
        var packet = new PlayerStateSyncPacket
        {
            Version = snapshot.Version,
            Favorites = snapshot.Favorites.ToList()
        };

        foreach (KeyValuePair<string, IReadOnlySet<int>> entry in snapshot.LockedSlots)
        {
            packet.LockedSlots.Add(new PlayerLockedSlotsPacket
            {
                InventoryClass = entry.Key,
                SlotIndices = entry.Value.Order().ToList()
            });
        }

        return packet;
    }

    public PlayerStateSnapshot ToSnapshot()
    {
        var lockedSlots = new Dictionary<string, IReadOnlySet<int>>(StringComparer.OrdinalIgnoreCase);
        foreach (PlayerLockedSlotsPacket entry in LockedSlots ?? new List<PlayerLockedSlotsPacket>())
        {
            if (string.IsNullOrWhiteSpace(entry.InventoryClass) || entry.SlotIndices == null)
            {
                continue;
            }

            lockedSlots[entry.InventoryClass] = entry.SlotIndices.ToHashSet();
        }

        return new PlayerStateSnapshot
        {
            Version = Version,
            Favorites = new HashSet<string>(Favorites ?? new List<string>(), StringComparer.OrdinalIgnoreCase),
            LockedSlots = lockedSlots
        };
    }
}

[ProtoContract]
public sealed class RemeshContainersPacket
{
    [ProtoMember(1)] public List<BlockPos> Positions { get; set; } = new();
}

[ProtoContract]
public sealed class HotbarRefillPacket
{
    [ProtoMember(1)] public int HotbarSlotIndex { get; set; }
    [ProtoMember(2)] public int BackpackSlotIndex { get; set; }
    [ProtoMember(3)] public string ExpectedItemCode { get; set; } = string.Empty;
    [ProtoMember(4)] public bool IsPreventiveToolSwap { get; set; }
}

[ProtoContract]
public sealed class SwapSlotsPacket
{
    [ProtoMember(1)] public string SourceInventoryClass { get; set; } = string.Empty;
    [ProtoMember(2)] public int SourceSlotIndex { get; set; }
    [ProtoMember(3)] public string TargetInventoryClass { get; set; } = string.Empty;
    [ProtoMember(4)] public int TargetSlotIndex { get; set; }
}

[ProtoContract]
public sealed class ProjectileWaypointPacket
{
    [ProtoMember(1)] public bool Remove { get; set; }
    [ProtoMember(2)] public string WaypointKey { get; set; } = string.Empty;
    [ProtoMember(3)] public double X { get; set; }
    [ProtoMember(4)] public double Y { get; set; }
    [ProtoMember(5)] public double Z { get; set; }
    [ProtoMember(6)] public string Title { get; set; } = string.Empty;
}

[ProtoContract]
public sealed class RequestAlloyScanPacket
{
    [ProtoMember(1)] public BlockPos FirepitPos { get; set; } = new(0);
    [ProtoMember(2)] public int SearchRadius { get; set; } = 6;
}

[ProtoContract]
public sealed class AlloyScanResultPacket
{
    [ProtoMember(1)] public BlockPos FirepitPos { get; set; } = new(0);
    [ProtoMember(2)] public int SearchRadius { get; set; }
    [ProtoMember(3)] public List<string> ItemCodes { get; set; } = new();
    [ProtoMember(4)] public List<int> ItemCounts { get; set; } = new();
}

[ProtoContract]
public sealed class AlloyDepositPacket
{
    [ProtoMember(1)] public BlockPos FirepitPos { get; set; } = new(0);
    [ProtoMember(2)] public bool DepositItems { get; set; }
    [ProtoMember(3)] public bool DepositFuel { get; set; }
    [ProtoMember(4)] public bool IncludeNearby { get; set; }
    [ProtoMember(5)] public int SearchRadius { get; set; } = 6;
    [ProtoMember(6)] public List<string> MetalCodes { get; set; } = new();
    [ProtoMember(7)] public List<int> MetalItemsNeeded { get; set; } = new();
    [ProtoMember(8)] public string FuelItemCode { get; set; } = string.Empty;
    [ProtoMember(9)] public int FuelPiecesNeeded { get; set; }
    [ProtoMember(10)] public List<int> MetalMaxItemsAllowed { get; set; } = new();

    internal static AlloyDepositPacket FromPlan(AlloyBatchPlan plan, bool hasCrucibleItems)
    {
        var packet = new AlloyDepositPacket();
        foreach (AlloyIngredientNeed need in plan.Needs)
        {
            int total = (int)Math.Ceiling((double)need.TargetUnits / Math.Max(1, need.UnitsPerItem));
            packet.MetalCodes.Add(need.MetalCode);
            packet.MetalItemsNeeded.Add(Math.Max(0, need.ItemsToDeposit));
            packet.MetalMaxItemsAllowed.Add(Math.Max(0, total));
            packet.DepositItems |= hasCrucibleItems || need.ItemsToDeposit > 0;
        }
        return packet;
    }
}

[ProtoContract]
public sealed class AlloyDepositResultPacket
{
    [ProtoMember(1)] public BlockPos FirepitPos { get; set; } = new(0);
    [ProtoMember(2)] public int MovedItems { get; set; }
    [ProtoMember(3)] public int MovedFuel { get; set; }
    [ProtoMember(4)] public bool InsufficientSpace { get; set; }
}

[ProtoContract]
public sealed class RequestBloomeryScanPacket
{
    [ProtoMember(1)] public BlockPos Pos { get; set; } = new(0);
}

[ProtoContract]
public sealed class BloomeryScanResultPacket
{
    [ProtoMember(1)] public BlockPos Pos { get; set; } = new(0);
    [ProtoMember(2)] public bool Valid { get; set; }
    [ProtoMember(4)] public bool FeatureEnabled { get; set; }
    [ProtoMember(5)] public bool IsBurning { get; set; }
    [ProtoMember(6)] public bool HasOutput { get; set; }
    [ProtoMember(7)] public int OreCount { get; set; }
    [ProtoMember(8)] public string OreCode { get; set; } = string.Empty;
    [ProtoMember(9)] public int FuelCount { get; set; }
    [ProtoMember(10)] public string FuelCode { get; set; } = string.Empty;
    [ProtoMember(11)] public int EffectiveRatio { get; set; } = 1;
    [ProtoMember(12)] public int CapacityMultiplier { get; set; } = 1;
    [ProtoMember(13)] public bool HasChimney { get; set; }
    [ProtoMember(14)] public string MessageKey { get; set; } = string.Empty;
    [ProtoMember(15)] public int FuelSecondaryCount { get; set; }
    [ProtoMember(16)] public string FuelSecondaryCode { get; set; } = string.Empty;
    [ProtoMember(17)] public bool IsReadOnly { get; set; }
    [ProtoMember(18)] public double BurningStartTotalDays { get; set; }
    [ProtoMember(19)] public double BurningUntilTotalDays { get; set; }
    [ProtoMember(20)] public bool CanExtinguish { get; set; }
    [ProtoMember(21), DefaultValue(true)] public bool MixedFuelEnabled { get; set; } = true;
    [ProtoMember(22)] public int OreSecondaryCount { get; set; }
    [ProtoMember(23)] public string OreSecondaryCode { get; set; } = string.Empty;
    [ProtoMember(24)] public int OreTertiaryCount { get; set; }
    [ProtoMember(25)] public string OreTertiaryCode { get; set; } = string.Empty;
}

[ProtoContract]
public sealed class BloomeryClosePacket
{
    [ProtoMember(1)] public BlockPos Pos { get; set; } = new(0);
}

[ProtoContract]
public sealed class BloomeryExtinguishPacket
{
    [ProtoMember(1)] public BlockPos Pos { get; set; } = new(0);
}

[ProtoContract]
public sealed class RequestHandbookScanPacket
{
    [ProtoMember(1)] public int SearchRadius { get; set; } = 6;
}

[ProtoContract]
public sealed class HandbookScanResultPacket
{
    [ProtoMember(1)] public int SearchRadius { get; set; }
    [ProtoMember(2)] public List<string> ItemCodes { get; set; } = new();
    [ProtoMember(3)] public List<int> ItemCounts { get; set; } = new();
    [ProtoMember(4)] public List<int> MaxRemainingDurabilities { get; set; } = new();
}

[ProtoContract]
public sealed class HandbookRecipeCandidatePacket
{
    [ProtoMember(1)] public int RecipeId { get; set; }
    [ProtoMember(2)] public string OutputCode { get; set; } = string.Empty;
    [ProtoMember(3)] public int Width { get; set; }
    [ProtoMember(4)] public int Height { get; set; }
    [ProtoMember(5)] public bool Shapeless { get; set; }
    [ProtoMember(6)] public List<string> SlotIngredientCodes { get; set; } = new();
}

[ProtoContract]
public sealed class HandbookFillGridPacket
{
    [ProtoMember(1)] public bool FillMax { get; set; }
    [ProtoMember(2)] public bool IncludeNearby { get; set; }
    [ProtoMember(3)] public int SearchRadius { get; set; } = 6;
    [ProtoMember(4)] public List<HandbookRecipeCandidatePacket> Candidates { get; set; } = new();
}

[ProtoContract]
public sealed class HandbookFillResultPacket
{
    [ProtoMember(1)] public bool Success { get; set; }
}

[ProtoContract]
public sealed class AutoLootedItemPacket
{
    [ProtoMember(1)] public int ItemId { get; set; }
    [ProtoMember(2)] public string ItemClass { get; set; } = "item";
    [ProtoMember(3)] public string? Code { get; set; }
    [ProtoMember(4)] public int Quantity { get; set; }
    [ProtoMember(5)] public string? AttributesBase64 { get; set; }
}

[ProtoContract]
public sealed class AutoLootCompletedPacket
{
    [ProtoMember(1)] public long EntityId { get; set; }
    [ProtoMember(2)] public List<AutoLootedItemPacket> Items { get; set; } = new();
    [ProtoMember(3)] public bool HasLeftovers { get; set; }
    [ProtoMember(4)] public string? OperationId { get; set; }
    [ProtoMember(5)] public long RequestId { get; set; }
    [ProtoMember(6)] public Loot.AutoLootReason Reason { get; set; }
}

[ProtoContract]
public sealed class AutoLootRequestPacket
{
    [ProtoMember(1)] public long EntityId { get; set; }
    [ProtoMember(2)] public long RequestId { get; set; }
}
