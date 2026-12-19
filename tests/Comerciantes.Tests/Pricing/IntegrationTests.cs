using Vintagestory.API.Common;
using Xunit;

namespace Comerciantes.Tests;

public class IntegrationTests
{
    [Fact]
    public void DomainSettingsRespectAdminLimitsAndResolveConflictsBySource()
    {
        var catalog = new MarketCatalog();
        catalog.Traders["smith"] = new();
        catalog.Categories["base_metals"] = new(16, .15);
        var packs = new Dictionary<string, EconomyPack>
        {
            ["b"] = new() { Affinities = new() { ["smith"] = new() { ["base_metals"] = .5, ["typo"] = 1 } },
                Groups = new() { ["alt"] = ["m:iron"] }, Caps = new() { ["group:iron"] = new() { MaxUnits = 2 } } },
            ["a"] = new() { Affinities = new() { ["smith"] = new() { ["base_metals"] = 1.25 } },
                Groups = new() { ["iron"] = ["m:iron"] }, Caps = new() { ["group:iron"] = new() { MaxUnits = 8 } } }
        };
        foreach (var files in new[] { packs.AsEnumerable(), packs.Reverse() })
        {
            var caps = new SaturationCapRegistry();
            var groups = new SaturationGroupRegistry();
            var affinity = new TraderAffinityMatrix();
            var warnings = new List<string>();
            EconomyPack.ApplyPolicies(files, catalog, affinity, groups, caps, (key, _) => warnings.Add(key));
            Assert.Equal(3, warnings.Count(w => w == "market-conflict"));
            Assert.Contains("market-invalid-rule", warnings);
            Assert.Equal(1.25, catalog.Resolve(affinity, "smith", "base_metals").Affinity);
            Assert.Equal("group:iron", groups.Resolve("m:iron"));
            Assert.Equal(8, caps.Resolve("group:iron", new()).MaxUnits);
            var cfg = new ComerciantesConfig { SaturationCaps = new() { ["group:iron"] = new() { MaxUnits = 3 } } };
            Assert.Equal(3, caps.Configure(cfg).Resolve("group:iron", cfg).MaxUnits);
        }
    }

    [Fact]
    public void PublishedPackResolvesEveryAdapterAndIdentifiesWinningRules()
    {
        string file = Path.Combine(TestRepoPaths.RepoRoot, "mods", "comerciantes", "examples", "economy.json");
        var pack = Newtonsoft.Json.JsonConvert.DeserializeObject<EconomyPack>(File.ReadAllText(file))!;
        var registry = new ItemValuationRegistry();
        registry.Index([KeyValuePair.Create("example:config/traderseconomy/economy.json", pack)], Assert.Fail);
        var values = registry.Configure(new());
        Assert.Equal("example:ore-*", values.Resolve("example:ore-tin").Rule);
        Assert.Equal("example:ore-copper", values.Resolve("example:ore-copper").Rule);
        Assert.Equal("excluded", values.Resolve("example:token").Source);
        Assert.Equal(2, values.Resolve("example:bar").Value);
        Assert.Equal(4.1, values.Resolve("example:blade").Value, 5);
        Assert.Equal(4.6, values.Resolve("example:knife").Value, 5);
        Assert.Equal(.25, values.Resolve("example:flour").Value);
        Assert.Equal(.75, values.Resolve("example:bread").Value);
        Assert.Equal(4, values.Resolve("example:bundle").Definition!.EquivalentUnits);
        Assert.Equal(0, values.Resolve("example:missing").Value);
        Assert.Equal("example:*", registry.Configure(new() { ItemValueOverrides = new() { ["example:*"] = 1 } })
            .Resolve("example:ore-tin").Rule);
    }

    [Fact]
    public void ReversiblePackingInheritsFamilyAndSettingsAreStaged()
    {
        var registry = new ItemValuationRegistry();
        registry.Index([KeyValuePair.Create("mine", new EconomyPack
        {
            Products = [new("mine:dust", .5, "fuel", "coal", 2, 80, .1)],
            Processes = [
                new("grid", new() { ["mine:dust"] = 4 }, new() { ["mine:briquette"] = 1 }),
                new("grid", new() { ["mine:briquette"] = 1 }, new() { ["mine:dust"] = 4 }),
                new("grid", new() { ["mine:briquette"] = 2 }, new() { ["mine:box"] = 1 }),
                new("grid", new() { ["mine:box"] = 1 }, new() { ["mine:briquette"] = 2 })]
        })], Assert.Fail);
        var active = registry.Configure(new());
        var box = active.Resolve("mine:box");
        Assert.Equal(4, box.Value);
        Assert.Equal("recipe", box.Source);
        Assert.Equal("coal", box.Definition!.EconomicGroup);
        Assert.Equal(16, box.Definition.EquivalentUnits);
        Assert.Equal(80, box.Definition.DemandCapacity);
        var changed = active.Configure(new() { ItemValueOverrides = new() { ["mine:dust"] = .25 } });
        Assert.Equal(2, changed.Resolve("mine:box").Value);
        var strict = changed.Configure(new() { AllowInferredValues = false });
        Assert.Equal("unknown", strict.Resolve("mine:box").Source);
        Assert.Equal(.5, strict.Resolve("mine:dust").Value);
        Assert.Equal(4, active.Resolve("mine:box").Value);
        Assert.Equal(0, registry.Resolve("mine:box").Value);
    }

    [Fact]
    public void MissingCategoryAndConflictingFamilyPolicyAreDiagnosed()
    {
        var registry = new ItemValuationRegistry();
        var warnings = new List<string>();
        registry.Index([KeyValuePair.Create("mine", new EconomyPack
        {
            Products = [new("mine:bad", 1, "typo"), new("mine:one", 2, "fuel", "shared", 1, 4),
                new("mine:two", 2, "fuel", "shared", 1, 50)]
        })], warnings.Add, category => category == "fuel");
        Assert.Equal(2, warnings.Count);
        Assert.Equal("unknown", registry.Resolve("mine:bad").Source);
        Assert.Equal(2, registry.Resolve("mine:one").Value);
        Assert.Equal("unknown", registry.Resolve("mine:two").Source);
    }

    [Fact]
    public void ConflictingGroupsAreDeterministicWithAdminPrecedence()
    {
        var groups = new SaturationGroupRegistry();
        groups.ApplyAssetGroups(new Dictionary<string, List<string>> {
            ["z"] = ["m:ore-*","m:ore-iron"], ["b"] = ["m:ore-iron"] });
        groups.ApplyConfigGroups(new Dictionary<string, List<string>> { ["custom"] = ["m:ore-*","m:ore-iron"] });
        Assert.Equal("group:custom", groups.Resolve("m:ore-iron"));
        Assert.Equal("group:custom", groups.Resolve("m:ore-gold"));
    }

    [Fact]
    public void MalformedEconomyDataNeverBecomesAFreeOffer()
    {
        var registry = new ItemValuationRegistry();
        var warnings = new List<string>();
        registry.Index([KeyValuePair.Create("m", new EconomyPack
        {
            Products = [new("m::coin", 2), new("m:ore", 1, EconomicGroup: " "), new("m:dust", 1, Category: "")],
            Processes = [new("forge", new() { ["m:"] = 1 }, new() { ["m:bar"] = 1 })]
        })], warnings.Add);
        Assert.Equal(4, warnings.Count);
        Assert.Equal("unknown", registry.Resolve("m:ore").Source);
        var catalog = new MarketCatalog();
        catalog.Categories["fuel"] = new(2, double.NaN, Winter: double.NaN);
        Assert.Equal(1, catalog.Season("fuel", "Winter", 1));
        Assert.True(double.IsFinite(catalog.Resolve(new(), "m", "fuel").Rate));
    }

    [Fact]
    public void SpecificityAndPriorityAreStableAndCurrencyIsNeverAnIngredient()
    {
        var registry = new ItemValuationRegistry();
        var warnings = new List<string>();
        var packs = new Dictionary<string, EconomyPack>
        {
            ["z"] = new() { Products = [new("other:coal*", 1), new("other:coal-b*", 2), new("other:coal-big", 5, "fuel", "carbon", 5)] },
            ["a"] = new() { Products = [new("other:coal*", 3), new("other:bad", double.NaN), new("other:fake", 1, Tradeable: false)] }
        };
        registry.Index(packs, warnings.Add);
        Assert.Equal(2, warnings.Count);
        Assert.Equal(3, registry.Resolve("other:coal").Value);
        Assert.Equal(2, registry.Resolve("other:coal-b").Value);
        Assert.Equal(5, registry.Resolve("other:coal-big").Definition!.EquivalentUnits);
        registry.ApplyConfigOverrides(new Dictionary<string, double> { ["other:*"] = 4, ["game:gear-rusty"] = 1 });
        Assert.Equal(4, registry.Resolve("other:coal-big").Value);
        Assert.Equal(0, registry.Resolve("game:gear-rusty").Value);
        registry.Index(packs.Reverse(), _ => { });
        registry.ApplyConfigOverrides(new Dictionary<string, double>());
        Assert.Equal(3, registry.Resolve("other:coal").Value);
        Assert.Equal("excluded", registry.Resolve("other:fake").Source);
        for (int i = 0; i < 1000; i++)
            Assert.Equal(0, registry.GetBaseValue(new ItemStack(new TestItem($"game:ingot-unknown{i}"), 1)));
    }

    [Theory]
    [InlineData("grid")]
    [InlineData("cook")]
    [InlineData("smelt")]
    [InlineData("forge")]
    [InlineData("mill:grind")]
    public void CheapestResolvedPathAccountsForWearReturnsAndCoproducts(string kind)
    {
        ProcessCost[] recipes = [
            new(kind, new() { ["m:b"] = 2 }, new() { ["m:c"] = 1 }),
            new(kind, new() { ["m:a"] = 1 }, new() { ["m:b"] = 1 }),
            new(kind, new() { ["m:a"] = 1, ["m:jar"] = 1 }, new() { ["m:b"] = 2, ["m:by"] = 2 },
                new() { ["m:jar"] = 1 }, new() { ["m:tool"] = .1 }, 1, 1),
            new(kind, new() { ["m:unknown"] = 1 }, new() { ["m:b"] = 99 }),
            new(kind, new() { ["m:x"] = 1 }, new() { ["m:y"] = 1 }),
            new(kind, new() { ["m:y"] = 1 }, new() { ["m:x"] = 1 })
        ];
        foreach (var order in new[] { recipes, recipes.Reverse() })
        {
            var values = ProcessCost.Calculate(order, code => code switch
                { "m:a" => 8, "m:jar" => 1, "m:tool" => 20, _ => 0 });
            Assert.Equal(3, values["m:b"]);
            Assert.Equal(3, values["m:by"]);
            Assert.Equal(6, values["m:c"]);
            Assert.False(values.ContainsKey("m:y"));
        }
    }
}
