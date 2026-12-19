using Vintagestory.API.Common;
using Vintagestory.GameContent;

namespace Comerciantes;

public sealed class ItemValuesFile
{
    public List<string> BlacklistPrefixes { get; set; } = [];
    public Dictionary<string, string> Nuggets { get; set; } = [];
    public Dictionary<string, int[]> OreYields { get; set; } = [];
    public Dictionary<string, double[]> MetalWork { get; set; } = [];
    public Dictionary<string, double> MaterialPrices { get; set; } = [];
    public Dictionary<string, double> Values { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

public sealed record InventoryValuationHint(bool IsValuable, double BaseValue, int LotSize, int LotGearPayout);

public sealed class ItemValuationRegistry
{
    private ItemValuesFile _table = new();
    private readonly Dictionary<string, ProductDefinition> _nuggets = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, double> _materials = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, double> _prices = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, ProductDefinition> _products = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, ProductDefinition> _conversions = [];
    private ProductDefinition[] _patterns = [];
    private List<ProcessCost> _processes = [];
    private ProcessCost[] _gameRoutes = [];
    private Dictionary<string, double> _recipes = [];
    private Dictionary<string, double> _admin = new(StringComparer.OrdinalIgnoreCase);
    private KeyValuePair<string, double>[] _overrides = [];

    public void LoadFromAssets(ICoreAPI api, MarketCatalog catalog, IEnumerable<KeyValuePair<string, EconomyPack>> packs)
    {
        ApplyExplicitConfig(api.Assets.TryGet(new AssetLocation("tradersoverhaul", "config/item_values.json"))
            ?.ToObject<ItemValuesFile>() ?? new());
        Index(packs,
            message => api.Logger.Warning("[TradersOverhaul] {0}", message), catalog.Categories.ContainsKey,
            (key, args) => ComerciantesLang.Get(key, args));
        _prices.Clear();
        var lists = api.Assets.GetMany<TradeProperties>(api.Logger, "config/tradelists/").Values;
        foreach (var list in lists) Sample(list.Selling?.List, .5);
        var retail = _prices.Keys.ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var list in lists) Sample(list.Buying?.List, 1, retail);
        void Sample(TradeItem[]? items, double factor, HashSet<string>? skip = null)
        {
            if (items == null) return;
            foreach (var item in items)
            {
                if (item?.Code == null || item.Price == null || item.StackSize <= 0) continue;
                string code = item.Code.ToString();
                if (skip?.Contains(code) == true) continue;
                double price = factor * item.Price.avg / item.StackSize;
                if (price is > 0 and <= 1e6) _prices[code] = Math.Min(price, _prices.GetValueOrDefault(code, double.PositiveInfinity));
            }
        }
        _gameRoutes = GameProcesses(api).ToArray();
    }

    public void ApplyExplicitConfig(ItemValuesFile parsed)
    {
        _table = parsed;
        _materials.Clear();
        foreach (var (paths, price) in parsed.MaterialPrices ?? [])
            foreach (string pattern in paths.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                foreach (string path in Expand(pattern))
                    _materials["game:" + path] = price;
        _nuggets.Clear();
        foreach (var (code, price) in parsed.Values ?? [])
            if (code.StartsWith("game:nugget-", StringComparison.Ordinal) && price is > 0 and <= 1e6)
                _nuggets[code] = new(code, price, "base_metals", EquivalentUnits: .05);
        foreach (var (ore, metal) in parsed.Nuggets ?? [])
        {
            if (parsed.Values?.TryGetValue($"game:ingot-{metal}", out double ingot) != true || !(ingot > 0)) continue;
            string code = $"game:nugget-{ore}";
            // Raw ore leaves a processing margin for smelting and bloom work.
            _nuggets[code] = new(code, ingot * (metal == "iron" ? .5 : .75) / 20,
                TraderAffinityMatrix.ClassifyPath($"ingot-{metal}"), EquivalentUnits: 1d / 20);
        }
    }

    // Expand only finite lists from the bundled table, never an arbitrary game or mod suffix.
    private static IEnumerable<string> Expand(string pattern)
    {
        int open = pattern.IndexOf('{');
        if (open < 0) return [pattern];
        int end = pattern.IndexOf('}', open);
        if (end < 0 || pattern.Count(c => c == '{') > 3) return [];
        var suffixes = Expand(pattern[(end + 1)..]).ToArray();
        var options = pattern[(open + 1)..end].Split(',');
        if ((long)options.Length * suffixes.Length > 1024) return [];
        return options.SelectMany(option => suffixes, (option, suffix) => pattern[..open] + option + suffix);
    }

    private ProductDefinition? MetalWork(string code, string? material)
    {
        if (!code.StartsWith("game:", StringComparison.Ordinal) || _table.MetalWork == null) return null;
        string path = code[5..];
        int split = path.LastIndexOf('-');
        if (split <= 0) return null;
        bool shield = path is "shield-metal" or "shield-woodmetal" or "shield-woodmetalleather";
        string metal = shield ? material ?? "copper" : path[(split + 1)..];
        string part = shield ? path : path[..split];
        if (!_table.MetalWork.TryGetValue(part, out var rule) || rule is not [> 0 and <= 100, >= 0 and <= 100]
            || _table.Values?.TryGetValue("game:ingot-" + metal, out var ingot) != true || !(ingot > 0)) return null;
        // One unit of labor includes heat, tool wear and assembly.
        double price = ingot * rule[0] + rule[1] * (.25 + .125 * ingot);
        bool component = part.StartsWith("metal", StringComparison.Ordinal) || part is "rod" or "wire";
        return new(code, price, component ? TraderAffinityMatrix.ClassifyPath("ingot-" + metal) : null,
            EquivalentUnits: component ? rule[0] : 1);
    }

    private ProductDefinition? GradedOre(string code)
    {
        bool crystal = code.StartsWith("game:crystalizedore-", StringComparison.Ordinal);
        if (!crystal && !code.StartsWith("game:ore-", StringComparison.Ordinal)) return null;
        var parts = code.Split('-', 4);
        if (parts.Length != 4 || _table.Values?.ContainsKey("game:stone-" + parts[3]) != true) return null;
        int grade = parts[1] switch { "poor" => 0, "medium" => 1, "rich" => 2, "bountiful" => 3, _ => -1 };
        var ore = parts[2] switch
        {
            "quartz_nativegold" => "nativegold",
            "quartz_nativesilver" or "galena_nativesilver" => "nativesilver",
            _ => parts[2]
        };
        if (grade < 0 || !_nuggets.TryGetValue("game:nugget-" + ore, out var nugget)) return null;
        var yields = _table.OreYields?.GetValueOrDefault(parts[2]) ?? _table.OreYields?.GetValueOrDefault("default");
        if (yields is not { Length: 4 } || yields[grade] is not (> 0 and <= 100)) return null;
        int count = yields[grade] * (crystal ? 2 : 1);
        return new(code, nugget.BaseValue * count * .9, nugget.Category, EquivalentUnits: count / 20d);
    }

    public void Index(IEnumerable<KeyValuePair<string, EconomyPack>> files, Action<string> warn,
        System.Func<string, bool>? categoryExists = null, System.Func<string, object[], string>? localize = null)
    {
        _products = new(StringComparer.OrdinalIgnoreCase);
        _processes = [];
        _recipes = [];
        _conversions = [];
        var origins = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var families = new Dictionary<string, ProductDefinition>(StringComparer.OrdinalIgnoreCase);
        void Report(string key, params object[] args) =>
            warn(localize?.Invoke(key, args) ?? $"{key}: {string.Join(", ", args)}");
        foreach (var (source, pack) in files.OrderBy(p => p.Key, StringComparer.Ordinal))
        {
            foreach (var entry in pack?.Products ?? [])
            {
                if (entry?.Valid != true || entry.Category != null && categoryExists?.Invoke(entry.Category) == false)
                {
                    Report("market-invalid-rule", source, entry?.Pattern ?? "products");
                    continue;
                }
                string? family = entry.PreviousGroup ?? entry.EconomicGroup;
                if (origins.TryGetValue(entry.Pattern, out var winner))
                    Report("market-conflict", entry.Pattern, winner, source);
                else if (family != null && families.TryGetValue(family, out var policy) &&
                    (policy.DemandCapacity != entry.DemandCapacity || policy.DailyConsumption != entry.DailyConsumption
                     || policy.Category != entry.Category))
                    Report("market-conflict", family, origins[policy.Pattern], source);
                else
                {
                    _products.Add(entry.Pattern, entry);
                    origins.Add(entry.Pattern, source);
                    if (family != null) families[family] = entry;
                }
            }
            foreach (var process in pack?.Processes ?? [])
                if (process?.Complete == true) _processes.Add(process);
                else Report("market-invalid-rule", source, process?.Kind ?? "processes");
        }
        _patterns = _products.Values.Where(p => p.Pattern.EndsWith('*')).OrderByDescending(p => p.Pattern.Length).ToArray();
    }

    public void ApplyConfigOverrides(IReadOnlyDictionary<string, double> overrides)
    {
        _admin = new(overrides, StringComparer.OrdinalIgnoreCase);
        _overrides = _admin.Where(p => p.Key.EndsWith('*')).OrderByDescending(p => p.Key.Length).ToArray();
    }

    public string[] MissingMaterials(IEnumerable<string> codes)
    {
        static string Root(string path)
        {
            int end = path.IndexOf('-');
            return end < 0 ? path : path[..end];
        }
        var roots = new HashSet<string>(StringComparer.Ordinal) { "game:crystalizedore", "game:nugget" };
        foreach (string path in _materials.Keys) roots.Add(Root(path));
        foreach (string part in _table.MetalWork?.Keys.AsEnumerable() ?? []) roots.Add(Root("game:" + part));
        foreach (string path in _table.Values?.Keys.AsEnumerable() ?? [])
            if (path.StartsWith("game:", StringComparison.Ordinal) && !path.StartsWith("game:clothes-", StringComparison.Ordinal))
                roots.Add(Root(path));
        return codes.Where(code => code.StartsWith("game:", StringComparison.Ordinal)
                && roots.Contains(Root(code))
                && Resolve(code).Source == "unknown")
            .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
    }

    public Appraisal Resolve(string code, string? material = null)
    {
        if (string.IsNullOrWhiteSpace(code) || code.Equals("game:gear-rusty", StringComparison.OrdinalIgnoreCase)
            || code.StartsWith("game:", StringComparison.Ordinal) && code.EndsWith("-admin", StringComparison.Ordinal)
            || code.StartsWith("tradersoverhaul:", StringComparison.OrdinalIgnoreCase)
            || _table.BlacklistPrefixes?.Any(p => !string.IsNullOrEmpty(p) && code.StartsWith(p, StringComparison.OrdinalIgnoreCase)) == true)
            return new(0, "excluded");
        var definition = _products.GetValueOrDefault(code)
            ?? _patterns.FirstOrDefault(p => code.StartsWith(p.Pattern[..^1], StringComparison.OrdinalIgnoreCase));
        var builtIn = _nuggets.GetValueOrDefault(code) ?? GradedOre(code) ?? MetalWork(code, material);
        Appraisal Value(double v, string source, string? pattern = null) => v is > 0 and <= 1e6
            ? new(v, source, _conversions.GetValueOrDefault(code) ?? definition ?? builtIn, pattern ?? code)
            : new(0, "excluded", Rule: pattern ?? code);
        if (_admin.TryGetValue(code, out double price)) return Value(price, "admin");
        foreach (var rule in _overrides)
            if (code.StartsWith(rule.Key[..^1], StringComparison.OrdinalIgnoreCase)) return Value(rule.Value, "admin", rule.Key);
        if (definition != null) return Value(definition.Tradeable ? definition.BaseValue : 0, "integration", definition.Pattern);
        if (material != null && _table.Values?.TryGetValue(code + "@" + material, out price) == true)
            return Value(price, "table", code + "@" + material);
        if (_table.Values?.TryGetValue(code, out price) == true) return Value(price, "table");
        if (_materials.TryGetValue(code, out price)) return Value(price, "table");
        if (builtIn != null) return Value(builtIn.BaseValue, "table");
        if (_prices.TryGetValue(code, out price)) return Value(price, "list");
        return _recipes.TryGetValue(code, out price) ? Value(price, "recipe") : new(0, "unknown");
    }

    public ItemValuationRegistry Configure(ComerciantesConfig cfg, ICoreAPI? reload = null)
    {
        // Share the asset indexes, but build all derived indexes before replacing the active registry.
        var next = (ItemValuationRegistry)MemberwiseClone();
        next.ApplyConfigOverrides(cfg.ItemValueOverrides);
        next._recipes = [];
        next._conversions = [];
        if (reload != null) next._gameRoutes = GameProcesses(reload).ToArray();
        var routes = next._processes.Concat(next._gameRoutes).Where(p => p.Complete).ToArray();
        if (cfg.AllowInferredValues)
            next._recipes = ProcessCost.Calculate(routes, code =>
            {
                var a = next.Resolve(code);
                return a.Source == "excluded" ? -1 : a.Value;
            });
        next._conversions = ConversionGroups.Build(routes, code => next.Resolve(code));
        return next;
    }

    private static IEnumerable<ProcessCost> GameProcesses(ICoreAPI api)
    {
        if (api.World == null) yield break;
        foreach (var recipe in api.World.GridRecipes ?? [])
            if (recipe.Enabled && Grid(recipe) is { } route) yield return route;
        foreach (var item in api.World.Collectibles ?? [])
        {
            if (item?.Code == null || item.CombustibleProps is not { SmeltedRatio: > 0 } props
                || props.SmeltedStack?.ResolvedItemStack is not { } output || output.Collectible?.Code == null) continue;
            yield return new("smelt", new() { [item.Code.ToString()] = props.SmeltedRatio },
                new() { [output.Collectible.Code.ToString()] = output.StackSize });
        }
    }

    private static ProcessCost? Grid(GridRecipe recipe)
    {
        if (recipe.Output?.ResolvedItemStack is not { } result || result.Collectible?.Code == null
            || recipe.ResolvedIngredients == null) return null;
        Dictionary<string, double> inputs = [], wear = [], returns = [];
        foreach (var part in recipe.ResolvedIngredients)
        {
            if (part == null) continue;
            if (part.ResolvedItemStack is not { } stack || stack.Collectible?.Code == null || part.Quantity <= 0) return null;
            string code = stack.Collectible.Code.ToString();
            if (part.IsTool)
            {
                if (part.ToolDurabilityCost == 0) continue;
                int max = stack.Collectible.GetMaxDurability(stack);
                if (max <= 0) return null;
                wear[code] = wear.GetValueOrDefault(code) + (double)part.ToolDurabilityCost / max;
            }
            else inputs[code] = inputs.GetValueOrDefault(code) + part.Quantity;
            if (part.ReturnedStack == null) continue;
            if (part.ReturnedStack.ResolvedItemStack is not { } returned || returned.Collectible?.Code == null) return null;
            string key = returned.Collectible.Code.ToString();
            returns[key] = returns.GetValueOrDefault(key) + returned.StackSize;
        }
        return new("grid", inputs, new() { [result.Collectible.Code.ToString()] = result.StackSize },
            returns.Count == 0 ? null : returns, wear.Count == 0 ? null : wear);
    }

    private static bool Restricted(ItemStack stack) => stack.Attributes.HasAttribute("contents")
        || stack.Attributes.HasAttribute("inventory") || stack.Attributes.HasAttribute("ownerUID")
        || stack.Attributes.HasAttribute("boundTo");

    internal static string? Material(ItemStack stack) => stack.Attributes?.GetString("material")
        ?? stack.Attributes?.GetString("metal");

    public double GetBaseValue(ItemStack? stack) => stack?.Collectible?.Code == null || Restricted(stack) ? 0
        : Resolve(stack.Collectible.Code.ToString(), Material(stack)).Value;

    public InventoryValuationHint GetInventoryValuationHint(ItemStack? stack)
    {
        double value = GetBaseValue(stack);
        if (stack == null || value < 1e-6) return new(false, 0, 0, 0);
        int lot = (int)Math.Ceiling(1 / value);
        return new(true, value, lot, (int)Math.Floor(lot * value + 1e-9));
    }

    public double GetConditionMultiplier(ItemStack stack, ComerciantesConfig config)
    {
        if (stack?.Collectible == null || Restricted(stack)) return 0;
        int max = stack.Collectible.GetMaxDurability(stack);
        if (max <= 0) return 1;
        double ratio = (double)stack.Collectible.GetRemainingDurability(stack) / max;
        return ratio < config.MinDurabilityRatio ? 0 : Math.Clamp(ratio, 0, 1);
    }
}
