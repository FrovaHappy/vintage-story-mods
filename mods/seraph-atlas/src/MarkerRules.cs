namespace SeraphAtlas;

internal readonly record struct MarkerPolicy(bool Auto, bool Style, bool MoveDialog)
{
    public static MarkerPolicy Detect(Func<string, bool> loaded) => new(
        !loaded("egocaribautomapmarkers"),
        !loaded("altmapiconrenderercontinued") && !loaded("altmapiconrenderer") && !loaded("waypointsnextgen"),
        !loaded("mwi") && !loaded("morewaypointicons") && !loaded("waypointsnextgen"));
}

internal readonly partial record struct MarkerRule(string Fallback, string? Preferred = null,
    string Profile = "Trader", string? Local = null)
{
    public string Icon(Func<string, bool> available) =>
        Preferred != null && available(Preferred) ? Preferred : Local != null && available(Local) ? Local :
        available(Fallback) ? Fallback : "circle";

    public static MarkerRule? Match(string code, AtlasClientConfig config, bool farmland = false, string? fruit = null)
    {
        var parts = code.Split('-');
        if (parts.Length < 2) return null;
        string kind = parts[0], type = parts[1];
        if (type.Length == 0) return null;
        if (kind == "boat" && config.MarkBoats && type is "raft" or "sailed")
            return new("vessel", Profile: type == "raft" ? "Raft" : "Sailboat", Local: "atlasboat");
        if (kind == "trader" && config.MarkTraders)
        {
            string job = type is "male" or "female" && parts.Length > 2 ? parts[2] : type;
            string profile = MarkerProfile.Groups["people"].FirstOrDefault(key =>
                key.AsSpan(6).Equals(job, StringComparison.OrdinalIgnoreCase)) ?? "Trader";
            return new("trader", "trader_" + (job switch
            {
                "buildmaterials" => "buildingMaterials", "survivalgoods" => "survivalGoods",
                "treasurehunter" => "treasure", _ => job
            }), profile);
        }
        if (config.MarkOres && kind is "ore" or "looseores")
        {
            string ore = Ore(parts);
            string metal = ore switch
            {
                "nativecopper" or "malachite" => "copper", "cassiterite" => "tin",
                "hematite" or "magnetite" or "limonite" => "iron", "galena" => "lead",
                "sphalerite" => "zinc", "bismuthinite" => "bismuth", "pentlandite" => "nickel",
                "nativegold" => "gold", "nativesilver" => "silver", "bituminouscoal" or "lignite" => "coal",
                _ => ore
            };
            string group = metal switch { "gold" => "Gold", "silver" => "Silver", "copper" => "Copper", _ => "Ore" };
            return new(kind == "ore" ? "pick" : "rocks", "ore_" + metal,
                (kind == "ore" ? "Deep" : "Surface") + group, kind == "ore" ? "atlasvein" : "atlasnugget");
        }
        if (config.MarkDeposits && kind == "peat") return new("rocks", "other_peat", "Peat", "atlaspeat");
        if (config.MarkDeposits && kind == "rawclay") return new("rocks", Profile: "Clay", Local: "atlasclay");
        if (!config.MarkPlants || farmland && config.IgnoreFarmland) return null;
        return kind switch
        {
            "wildbeehive" => new("bee", Profile: "Bees"),
            "smallberrybush" or "bigberrybush" or "fruitingbush" => new("berries", "food_berry_" +
                (code.Contains("currant", StringComparison.Ordinal) ? "black_red_white_currant" :
                kind == "fruitingbush" && parts.Length > 2 ? parts[2] : type), "Berries"),
            "mushroom" => Mushroom(type),
            "log" when type is "resin" or "resinharvested" => new("tree", "other_resin", "Resin", "resin"),
            "flower" or "aquatic" when kind == "flower" || type == "lilyflower" =>
                new("star1", Profile: "Flowers", Local: "atlasflower"),
            "crop" => new("grain", Profile: "Crops"),
            "fruittree" => new("apple", Profile: MarkerProfile.Groups["fruits"].FirstOrDefault(k =>
                k.Equals(fruit, StringComparison.OrdinalIgnoreCase)) ?? "Fruit"),
            "tallplant" when type is "coopersreed" or "papyrus" or "tule" or "brownsedge" =>
                new("grain", Profile: "Reeds", Local: "atlasreed"),
            _ => null
        };
    }
}

internal readonly record struct MarkerTarget(string Name, int X, int Y, int Z)
{
    public bool Covered(string? title, double x, double y, double z, int radius) =>
        (x-X)*(x-X) + (y-Y)*(y-Y) + (z-Z)*(z-Z) <= radius * radius &&
        (title == Name || (title != null && title.StartsWith(Name, StringComparison.Ordinal) &&
            title.AsSpan(Name.Length).StartsWith(" [", StringComparison.Ordinal) && title.EndsWith(']')));
}

internal sealed class MarkerCooldown
{
    private readonly Queue<(MarkerTarget Point, long Time)> pending = new();
    private long next;

    public bool Accept(MarkerTarget target, int radius, long now)
    {
        if (now < next) return false;
        while (pending.TryPeek(out var item) && now - item.Time >= 15000) pending.Dequeue();
        foreach (var (p, _) in pending)
            if (target.Covered(p.Name, p.X, p.Y, p.Z, radius)) return false;
        pending.Enqueue((target, now));
        next = now + 750;
        return true;
    }
}
