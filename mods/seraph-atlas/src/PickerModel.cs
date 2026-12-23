namespace SeraphAtlas;

internal sealed record IconPage(string Group, int[][] Sheets)
{
    public static IconPage[] Build(string[] icons) => Enumerable.Range(0, icons.Length)
        .Where(i => VisibleIndex(icons, i) == i)
        .GroupBy(i => Category(icons[i]))
        .Select(group => new IconPage(group.Key, group.Chunk(24).ToArray()))
        .ToArray();

    // Keep saved IDs registered and preserve the native callback's original indices.
    public static int VisibleIndex(string[] icons, int index)
    {
        string? replacement = icons[index] switch
        {
            "wng_circle" or "wng_skull_and_crossbones" or "wng_spiral" or "wng_star1" or "wng_star2" or "wng_x"
                => icons[index][4..],
            "atlasresin" => "resin",
            _ => null
        };
        int match = replacement == null ? -1 : Array.IndexOf(icons, replacement);
        return match >= 0 ? match : index;
    }

    public const int Bar = Modules.Setting.GridLayout.Bar;
    public const int GridTop = Modules.Setting.GridLayout.Top;
    public static int PagerHit(int x, int y, int width) => Modules.Setting.GridLayout.PagerHit(x, y, width);

    public static int GridHit(int x, int y, int width, int groups) =>
        x < 0 || x >= width || y < 0 || y >= Bar ? -1 : x * groups / width;

    public string Symbol => Group switch
    {
        "nature" => "tree", "food" => "apple", "animals" => "bear", "places" => "home",
        "resources" => "pick", "trade" => "trader", "items" => "gear", _ => "star1"
    };

    private static string Category(string id) => id switch
    {
        _ when id.StartsWith("wng_", StringComparison.Ordinal) => Category(id[4..]),
        "home" or "cave" or "gravestone" or "ruins" or "village" or "apiary" or "bakery" or "blacksmith"
            or "bridge" or "campfire" or "harbor" or "butcher" or "coral_reef" or "distillery" or "farmland"
            or "fisherman" or "granary" or "homestead" or "hunter" or "library" or "lighthouse" or "orchard"
            or "rapid" or "sawmill" or "stables" or "tailor" or "tavern" or "warehouse" or "watermill" or "windmill" => "places",
        "atlasclay" or "atlaspeat" or "atlasnugget" or "atlasvein" or "atlasresin" or "pick"
            or "propick" or "rocks" or "peat" or "resin" or "copper" or "iron" or "tin" or "aluminum" or "bismuth"
            or "borax" or "chromium" or "cinnabar" or "coal" or "fluorite" or "gold" or "iron_meteoritic"
            or "lead" or "magnesium" or "manganese" or "nickel" or "phosphorus" or "platinum" or "potassium"
            or "rhodium" or "silicon" or "silver" or "sodium" or "sulfur" or "titanium" or "uranium" or "zinc" => "resources",
        "bear" or "bee" or "bighorn_sheep" or "boar" or "cat" or "chicken" or "deer" or "dog" or "duck"
            or "elephant" or "fish" or "fox" or "gazelle" or "goat" or "hare" or "horse" or "hyena" or "lion"
            or "moose" or "raccoon" or "sheep" or "snake" or "spider" or "swan" or "termites" or "wolf" => "animals",
        "turnip" or "grain" or "apple" or "berries" or "mushroom" or "currant" or "blueberry" or "beautyberry"
            or "blackberry" or "cloudberry" or "cranberry" or "raspberry" or "strawberry" or "breadfruit" or "cherry"
            or "lychee" or "mango" or "olive" or "orange" or "peach" or "pear" or "pineapple" or "pomegranate"
            or "amaranth" or "cassava" or "corn" or "flax" or "rice" or "rye" or "spelt" or "sunflower"
            or "cabbage" or "carrot" or "fennel" or "licorice" or "onion" or "parsnip" or "peanut" or "pumpkin" or "soybean" => "food",
        _ when id.StartsWith("mushroom_", StringComparison.Ordinal) => "food",
        "tree" or "tree2" or "atlasflower" or "atlasreed" or "reeds" or "tule" or "acacia" or "aged_tree"
            or "bald_cypress" or "bamboo" or "birch" or "ebony" or "kapok" or "larch" or "maple" or "oak" or "palm"
            or "pine" or "purpleheart" or "redwood" or "walnut" or "bluebell" or "catmint" or "cornflower"
            or "cow_parsley" or "croton" or "daffodil" or "dwarf_furze" or "edelweiss" or "forget_me_not"
            or "ghost_pipe" or "golden_poppy" or "heather" or "horsetail" or "lily_of_the_valley" or "lupine"
            or "mugwort" or "orange_mallow" or "rafflesia" or "redtop_grass" or "wild_daisy" or "woad" => "nature",
        "trader" or "atlasboat" or "caravan" or "raft" or "sailboat" or "mount_horse" or "mount_moose" => "trade",
        _ when id.StartsWith("trader_", StringComparison.Ordinal) => "trade",
        "anchor" or "book" or "chest" or "crystal" or "gear" or "high_fertility_soil" or "ladder" or "powder" or "vessel" => "items",
        _ => "other"
    };
}

// Waypoint colors use #RRGGBB, unlike the byte order of terrain textures.
internal readonly record struct PickerColor(double H, double S, double V)
{
    public static PickerColor From(int argb)
    {
        double r = (argb >> 16 & 255) / 255d, g = (argb >> 8 & 255) / 255d, b = (argb & 255) / 255d;
        double max = Math.Max(r, Math.Max(g, b)), delta = max - Math.Min(r, Math.Min(g, b));
        if (delta == 0) return new(0, 0, max);
        double sector = max == r ? (g - b) / delta : max == g ? 2 + (b - r) / delta : 4 + (r - g) / delta;
        return new((sector + 6) % 6 / 6, delta / max, max);
    }

    public int Argb
    {
        get
        {
            var (h, s, v) = this;
            int Channel(int offset)
            {
                double k = (h * 6 + offset) % 6;
                return (int)Math.Round(255 * v * (1 - s * Math.Clamp(Math.Min(k, 4 - k), 0, 1)));
            }
            return -16777216 | Channel(5) << 16 | Channel(3) << 8 | Channel(1);
        }
    }
}
