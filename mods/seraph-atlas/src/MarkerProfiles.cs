namespace SeraphAtlas;

internal sealed class MarkerProfile
{
    public static readonly Dictionary<string, string[]> Groups = new()
    {
        ["flora"] = ["Berries", "Flowers", "Crops", "Reeds", "Bees", "Resin"],
        ["fruits"] = ["Pinkapple", "Redapple", "Yellowapple", "Cherry", "Mango", "Olive", "Orange",
            "Peach", "Pear", "Breadfruit", "Lychee", "Pomegranate", "Fruit"],
        ["fungi"] = ["Mushrooms", "Psychedelic", "Toxic", "ToxicPsychedelic"],
        ["minerals"] = ["SurfaceCopper", "SurfaceGold", "SurfaceSilver", "SurfaceOre",
            "DeepCopper", "DeepGold", "DeepSilver", "DeepOre"],
        ["deposits"] = ["Clay", "Peat"],
        ["people"] = ["TraderAgriculture", "TraderArtisan", "TraderBuildmaterials", "TraderClothing",
            "TraderCommodities", "TraderFurniture", "TraderLuxuries", "TraderSurvivalgoods", "TraderTreasurehunter", "Trader"],
        ["travel"] = ["Raft", "Sailboat"]
    };

    public static readonly Dictionary<string, string> GroupOf = Groups
        .SelectMany(g => g.Value.Select(key => (key, g.Key))).ToDictionary(p => p.key, p => p.Key);

    public static string DefaultColor(string key) => key switch
    {
        "Berries" => "#F179AF", "Flowers" => "#F2A7FF", "Crops" => "#FDD759", "Reeds" => "#A4DA78",
        "Bees" => "#EFFD5F", "Resin" => "#FFDE98", "Peat" => "#BF9C86", "Clay" => "#7698CF",
        "Pinkapple" => "#FF91B9", "Redapple" => "#EC4949", "Yellowapple" => "#FFDD52",
        "Mushrooms" => "#94C948", "Psychedelic" => "#CA91ED", "Toxic" or "ToxicPsychedelic" => "#E65050",
        "DeepGold" or "SurfaceGold" => "#FFD750", "DeepSilver" or "SurfaceSilver" => "#DAE6F0",
        "Raft" or "Sailboat" => "#64C5F3",
        _ => GroupOf[key] switch
        {
            "fruits" => "#FD8959", "people" => "#FDBB3A", "minerals" => "#F47832", _ => "#FFDF68"
        }
    };

    public static string NameHint(string key) => key is "Clay" or "Flowers" or "Berries" or "Crops" or "Reeds"
        || GroupOf[key] is "fungi" or "minerals" ? "config-variant" : "config-" + key;

    public static string DefaultIcon(string key) => key switch
    {
        "Berries" => "berries", "Flowers" => "atlasflower", "Crops" => "grain", "Reeds" => "reeds",
        "Bees" => "bee", "Resin" => "resin", "Fruit" => "orchard",
        "Pinkapple" or "Redapple" or "Yellowapple" => "apple",
        "Mushrooms" => "mushroom_edible_non_psychedelic", "Psychedelic" => "mushroom_edible_psychedelic",
        "Toxic" => "mushroom_poisonous_non_psychedelic", "ToxicPsychedelic" => "mushroom_poisonous_psychedelic",
        "SurfaceCopper" or "DeepCopper" => "copper", "SurfaceGold" or "DeepGold" => "gold",
        "SurfaceSilver" or "DeepSilver" => "silver", "SurfaceOre" => "atlasnugget", "DeepOre" => "atlasvein",
        "Clay" => "atlasclay", "Peat" => "atlaspeat", "Trader" => "trader",
        "TraderBuildmaterials" => "trader_buildingmaterials", "TraderTreasurehunter" => "trader_treasure",
        _ when key.StartsWith("Trader", StringComparison.Ordinal) => "trader_" + key[6..].ToLowerInvariant(),
        _ => key.ToLowerInvariant()
    };

    public bool Enabled = true;
    public string Name = "*", Color = "*", Icon = "*";
    public int Radius;
    public bool Pin;
}

internal readonly record struct MarkerStyle(string Name, string Icon, string Color, int Radius, bool Pin);

internal readonly partial record struct MarkerRule
{
    public string Color => MarkerProfile.DefaultColor(Profile);

    public string Family(string code, Func<string, string?> translate)
    {
        var parts = code.Split('-');
        string type = parts.ElementAtOrDefault(1) ?? "";
        string? name = parts[0] switch
        {
            "rawclay" when type == "fire" => translate("seraphatlas:fire-clay"),
            "rawclay" => translate("item-clay-" + type),
            "ore" or "looseores" => translate("ore-" + Ore(parts)),
            "smallberrybush" or "bigberrybush" => translate("item-fruit-" + type),
            "fruitingbush" => translate("item-fruit-" + (parts.ElementAtOrDefault(2) ?? type)),
            "mushroom" => translate($"block-mushroom-{type}-normal"),
            "crop" => translate("item-vegetable-" + type) ?? translate("meal-ingredient-porridge-primary-grain-" + type)
                ?? translate("item-grain-" + type) ?? translate("item-fruit-" + type),
            "tallplant" => translate($"block-tallplant-{type}-normal"),
            "flower" or "aquatic" => translate("block-" + code),
            _ => null
        };
        return name?.Split(" (", 2)[0].Trim() ?? translate("seraphatlas:config-" + Profile) ?? Profile;
    }

    private static string Ore(string[] parts) =>
        (parts.Length > 2 && parts[1] is "poor" or "medium" or "rich" or "bountiful" ? parts[2] : parts[1]).Split('_')[^1];

    public MarkerStyle? Resolve(AtlasClientConfig config, string label, Func<string, bool> available)
    {
        var p = config.Profiles[Profile];
        if (!p.Enabled) return null;
        string name = p.Name != "*" && ValidName(p.Name) ? p.Name : label;
        if (!ValidName(name)) return null;
        var group = config.Profiles[MarkerProfile.GroupOf[Profile]];
        string icon = ValidIcon(group.Icon) && available(group.Icon) ? group.Icon :
            ValidIcon(p.Icon) && available(p.Icon) ? p.Icon : Icon(available);
        if (!available(icon)) return null;
        string color = ValidColor(group.Color) ? group.Color : ValidColor(p.Color) ? p.Color : Color;
        return new(name, icon, color, p.Radius is > 0 and <= 128 ? p.Radius : config.MarkerRadius,
            config.PinMarkers || p.Pin);
    }

    internal static bool ValidName(string? text) => text is { Length: > 0 and <= 128 } &&
        !string.IsNullOrWhiteSpace(text) && !text.Any(char.IsControl);
    internal static bool ValidIcon(string? id) => id is { Length: > 0 and <= 64 } &&
        id.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-');
    internal static bool ValidColor(string? value) => value is { Length: 7 } &&
        value[0] == '#' && value.Skip(1).All(char.IsAsciiHexDigit);

    private static MarkerRule Mushroom(string species)
    {
        bool toxic = species is "flyagaric" or "earthball" or "deathcap" or "elfinsaddle" or "jackolantern"
            or "devilbolete" or "bitterbolete" or "devilstooth" or "golddropmilkcap" or "laughingjim"
            or "foolsconecap" or "sickener";
        bool psychedelic = species is "flyagaric" or "goldcap" or "libertycap" or "wavycap" or "bluemeanie" or "laughingjim";
        return new(toxic ? "skull_and_crossbones" : "mushroom",
            Profile: toxic ? psychedelic ? "ToxicPsychedelic" : "Toxic" : psychedelic ? "Psychedelic" : "Mushrooms");
    }
}
