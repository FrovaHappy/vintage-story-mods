using System.Collections.Frozen;

namespace SeraphQoL.Policy;

/// <summary>
/// Immutable fauna rebalance policy shared by the authoritative server and its clients.
/// </summary>
public sealed record FaunaPolicy
{
    private IReadOnlySet<string> _whitelist = FrozenSet<string>.Empty;
    private IReadOnlySet<string> _blacklist = FrozenSet<string>.Empty;

    public bool Enabled { get; init; }
    public double SmallPreyHealthMultiplier { get; init; } = 1.0;
    public double MediumLargePreyHealthMultiplier { get; init; } = 1.0;
    public double PredatorHealthMultiplier { get; init; } = 1.0;
    public double MeatDropMultiplier { get; init; } = 1.0;
    public double FatDropMultiplier { get; init; } = 1.0;
    public double HideDropMultiplier { get; init; } = 1.0;
    public double ByproductDropMultiplier { get; init; } = 1.0;
    public bool ScaleDomesticatedHealth { get; init; }
    public bool ScaleDomesticatedDrops { get; init; }
    public bool IncludeAquaticFauna { get; init; }

    public IReadOnlySet<string> Whitelist
    {
        get => _whitelist;
        init => _whitelist = FreezeSet(value);
    }

    public IReadOnlySet<string> Blacklist
    {
        get => _blacklist;
        init => _blacklist = FreezeSet(value);
    }

    public static FaunaPolicy Vanilla { get; } = new();

    private static IReadOnlySet<string> FreezeSet(IReadOnlySet<string>? value) =>
        value == null || value.Count == 0
            ? FrozenSet<string>.Empty
            : value.ToFrozenSet(StringComparer.OrdinalIgnoreCase);
}

/// <summary>
/// Immutable stack-size policy.
/// </summary>
public sealed record StackPolicy
{
    private IReadOnlySet<string> _blacklist = FrozenSet<string>.Empty;
    private IReadOnlyDictionary<string, int> _overrides = FrozenDictionary<string, int>.Empty;

    public bool Enabled { get; init; }
    public double GlobalMultiplier { get; init; } = 1.0;
    public double BuildingBlocksMultiplier { get; init; } = 1.0;
    public double ResourcesMultiplier { get; init; } = 1.0;
    public double FoodMultiplier { get; init; } = 1.0;
    public double MiscMultiplier { get; init; } = 1.0;
    public bool AllowUnstackableContainersAndFurniture { get; init; }
    public int EmptyContainersMaxStack { get; init; } = 1;
    public int FurnitureUtilityMaxStack { get; init; } = 1;
    public int ClothingMaxStack { get; init; } = 1;
    public int MaxStackSizeCap { get; init; } = 512;

    public IReadOnlySet<string> Blacklist
    {
        get => _blacklist;
        init => _blacklist = FreezeSet(value);
    }

    public IReadOnlyDictionary<string, int> Overrides
    {
        get => _overrides;
        init => _overrides = FreezeDictionary(value);
    }

    public static StackPolicy Vanilla { get; } = new();

    private static IReadOnlySet<string> FreezeSet(IReadOnlySet<string>? value) =>
        value == null || value.Count == 0
            ? FrozenSet<string>.Empty
            : value.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    private static IReadOnlyDictionary<string, int> FreezeDictionary(IReadOnlyDictionary<string, int>? value) =>
        value == null || value.Count == 0
            ? FrozenDictionary<string, int>.Empty
            : value.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);
}

/// <summary>
/// Immutable backpack capacity policy.
/// </summary>
public sealed record BackpackPolicy
{
    private IReadOnlySet<string> _blacklist = FrozenSet<string>.Empty;
    private IReadOnlyDictionary<string, int> _overrides = FrozenDictionary<string, int>.Empty;

    public bool Enabled { get; init; }
    public double GlobalMultiplier { get; init; } = 1.0;
    public double StandardBackpacksMultiplier { get; init; } = 1.0;
    public double SpecializedBagsMultiplier { get; init; } = 1.0;
    public double SaddlebagsMultiplier { get; init; } = 1.0;
    public double ModdedBackpacksMultiplier { get; init; } = 1.0;
    public int MaxSlotsCap { get; init; } = 64;

    public IReadOnlySet<string> Blacklist
    {
        get => _blacklist;
        init => _blacklist = FreezeSet(value);
    }

    public IReadOnlyDictionary<string, int> Overrides
    {
        get => _overrides;
        init => _overrides = FreezeDictionary(value);
    }

    public static BackpackPolicy Vanilla { get; } = new();

    private static IReadOnlySet<string> FreezeSet(IReadOnlySet<string>? value) =>
        value == null || value.Count == 0
            ? FrozenSet<string>.Empty
            : value.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    private static IReadOnlyDictionary<string, int> FreezeDictionary(IReadOnlyDictionary<string, int>? value) =>
        value == null || value.Count == 0
            ? FrozenDictionary<string, int>.Empty
            : value.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);
}

/// <summary>
/// Immutable inventory interaction policy.
/// </summary>
public sealed record InventoryPolicy
{
    private IReadOnlySet<string> _additionalContainerWhitelist = FrozenSet<string>.Empty;
    private IReadOnlySet<string> _containerBlacklist = FrozenSet<string>.Empty;

    public bool Enabled { get; init; } = true;
    public bool StoreNearbyEnabled { get; init; } = true;
    public int StoreNearbyRadius { get; init; } = 6;
    public bool RequireLandClaimPermission { get; init; } = true;
    public bool AllowHotbarRefill { get; init; } = true;
    public bool AllowProjectileTracker { get; init; } = true;
    public bool AllowHandbookNearbyCrafting { get; init; } = true;
    public bool AllowSortingRuinedContainers { get; init; }
    public bool BloomeryCalculatorEnabled { get; init; } = true;
    public int BloomeryCapacityMultiplier { get; init; } = 1;
    public bool BloomeryMixedFuelEnabled { get; init; } = true;
    public bool BloomeryAllowMenuWhileBurning { get; init; }
    public bool BloomeryAllowEarlyExtinguish { get; init; }
    public bool BloomeryFastIgnition { get; init; }

    public IReadOnlySet<string> AdditionalContainerWhitelist
    {
        get => _additionalContainerWhitelist;
        init => _additionalContainerWhitelist = FreezeSet(value);
    }

    public IReadOnlySet<string> ContainerBlacklist
    {
        get => _containerBlacklist;
        init => _containerBlacklist = FreezeSet(value);
    }

    public static InventoryPolicy Default { get; } = new();

    private static IReadOnlySet<string> FreezeSet(IReadOnlySet<string>? value) =>
        value == null || value.Count == 0
            ? FrozenSet<string>.Empty
            : value.ToFrozenSet(StringComparer.OrdinalIgnoreCase);
}

/// <summary>
/// Immutable auto-loot policy.
/// </summary>
public sealed record AutoLootPolicy
{
    private IReadOnlySet<string> _blacklist = FrozenSet<string>.Empty;

    public bool Enabled { get; init; }
    public bool RequireSneak { get; init; }
    public bool SkipPlayerCorpses { get; init; } = true;
    public int MaxDistance { get; init; } = 6;

    public IReadOnlySet<string> Blacklist
    {
        get => _blacklist;
        init => _blacklist = FreezeSet(value);
    }

    public static AutoLootPolicy Disabled { get; } = new();

    private static IReadOnlySet<string> FreezeSet(IReadOnlySet<string>? value) =>
        value == null || value.Count == 0
            ? FrozenSet<string>.Empty
            : value.ToFrozenSet(StringComparer.OrdinalIgnoreCase);
}

/// <summary>
/// Authoritative, versioned snapshot of every policy datum shared with clients.
/// </summary>
public sealed record SharedPolicy
{
    public uint Version { get; init; }
    public FaunaPolicy Fauna { get; init; } = FaunaPolicy.Vanilla;
    public StackPolicy Stacks { get; init; } = StackPolicy.Vanilla;
    public BackpackPolicy Backpacks { get; init; } = BackpackPolicy.Vanilla;
    public InventoryPolicy Inventory { get; init; } = InventoryPolicy.Default;
    public AutoLootPolicy AutoLoot { get; init; } = AutoLootPolicy.Disabled;

    public static SharedPolicy Vanilla { get; } = new();
}
