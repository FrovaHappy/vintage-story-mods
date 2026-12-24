using Xunit;

namespace SeraphAtlas.Tests;

public class AutoMarkerTests
{
    [Theory]
    [InlineData("rawclay-red-none", "rawclay-red-verysparse", "item-clay-red")]
    [InlineData("rawclay-blue-none", "rawclay-blue-verysparse", "item-clay-blue")]
    [InlineData("rawclay-fire-none", "rawclay-fire-verysparse", "seraphatlas:fire-clay")]
    [InlineData("fruittree-branch", "fruittree-foliage", "seraphatlas:config-Pinkapple")]
    [InlineData("peat-none", "peat-verysparse", "seraphatlas:config-Peat")]
    [InlineData("ore-rich-cassiterite-granite", "ore-poor-cassiterite-basalt", "ore-cassiterite")]
    [InlineData("smallberrybush-blueberry-ripe", "fruitingbush-wild-blueberry-free", "item-fruit-blueberry")]
    public void FamilyDoesNotDependOnAppearance(string a, string b, string name)
    {
        foreach (string code in new[] { a, b })
        {
            var rule = MarkerRule.Match(code, new(), fruit: "pinkapple")!.Value;
            Assert.Equal(name, rule.Family(code, key => key));
            Assert.Equal(MarkerProfile.DefaultColor(rule.Profile), rule.Color);
        }
    }

    [Fact]
    public void DifferentFamiliesStayDistinctUnlessGivenAFixedName()
    {
        var config = new AtlasClientConfig();
        string? Name(string type)
        {
            string code = $"rawclay-{type}-verysparse";
            var rule = MarkerRule.Match(code, config)!.Value;
            return rule.Resolve(config, rule.Family(code, k => k), _ => true)?.Name;
        }
        Assert.NotEqual(Name("red"), Name("blue"));
        config.Profiles["Clay"].Name = "Pottery";
        Assert.Equal("Pottery", Name("red"));
        Assert.Equal(Name("red"), Name("blue"));
    }

    [Fact]
    public void JsonRulesRespectDomainKindOrderAndValidation()
    {
        const string json = """
        [
          {"Code":"trees:plum-*","Name":"Bad","Icon":"invalid icon"},
          {"Code":"trees:plum-*","Name":"Plum","Icon":"cherry","Color":"#bb2266","Radius":22,"Pin":true},
          {"Code":"trees:plum-wood","Name":"Wood"},
          {"Code":"zoo:lynx","Kind":"entity","Name":"Lynx"}
        ]
        """;
        var rules = Newtonsoft.Json.JsonConvert.DeserializeObject<ExtraMarker[]>(json)!;
        var style = ExtraMarker.Match(rules, "trees:plum-wood", false, 10, _ => true);
        Assert.Equal(new MarkerStyle("Plum", "cherry", "#bb2266", 22, true), style);
        Assert.Null(ExtraMarker.Match(rules, "other:plum-wood", false, 10, _ => true));
        Assert.Null(ExtraMarker.Match(rules, "zoo:lynx", false, 10, _ => true));
        Assert.Equal("Lynx", ExtraMarker.Match(rules, "zoo:lynx", true, 10, _ => true)?.Name);
        Assert.Null(ExtraMarker.Match(rules, "zoo:lynx-female", true, 10, _ => true));
        Assert.Null(ExtraMarker.Match(rules, "trees:plum-leaves", false, 10, _ => false));
        Assert.False(new ExtraMarker { Code = "game:rock-*", Name = "Rock\n/other" }.Valid);
        Assert.False(new ExtraMarker { Code = "game:rock-*", Name = "Rock", Color = "#FFFFFF x" }.Valid);
    }

    [Fact]
    public void GroupOverridesAreIndependentAndReversible()
    {
        var config = new AtlasClientConfig();
        var rule = MarkerRule.Match("trader-male-buildmaterials-cold", config)!.Value;
        MarkerStyle? Style() => rule.Resolve(config, "Trader", _ => true);
        Assert.Equal("trader_buildingmaterials", Style()?.Icon);
        config.Profiles[rule.Profile].Color = "#abcdef";
        config.Profiles["people"].Icon = "home";
        Assert.Equal("home", Style()?.Icon);
        Assert.Equal("#abcdef", Style()?.Color);
        config.Profiles["people"].Color = "#123456";
        config.Profiles["people"].Icon = "*";
        Assert.Equal("trader_buildingmaterials", Style()?.Icon);
        Assert.Equal("#123456", Style()?.Color);
        Assert.Equal("#abcdef", config.Profiles[rule.Profile].Color);
        Assert.Equal("gold", MarkerRule.Match("ore-rich-nativegold-granite", config)?.Resolve(config, "Gold", _ => true)?.Icon);
    }

    [Fact]
    public void FruitSpeciesAndFallbackShareGroup()
    {
        var config = new AtlasClientConfig();
        var pear = MarkerRule.Match("fruittree-foliage", config, fruit: "pear")!.Value;
        Assert.Equal("pear", pear.Resolve(config, "Pear", _ => true)?.Icon);
        config.Profiles["fruits"].Icon = "orchard";
        foreach (string species in new[] { "pinkapple", "pear", "unknown" })
            Assert.Equal("orchard", MarkerRule.Match("fruittree-branch", config, fruit: species)?.Resolve(config, "Fruit", _ => true)?.Icon);
    }

    [Fact]
    public void IgnoreFarmedPlantsWithoutSuppressingWildCrops()
    {
        var config = new AtlasClientConfig();
        Assert.Null(MarkerRule.Match("crop-flax-3", config, farmland: true));
        Assert.NotNull(MarkerRule.Match("crop-flax-3", config, farmland: false));
        Assert.NotNull(MarkerRule.Match("trader-female-artisan-cold", config, farmland: true));
        config.IgnoreFarmland = false;
        Assert.NotNull(MarkerRule.Match("crop-flax-3", config, farmland: true));
    }

    [Theory]
    [InlineData("fruitingbush-wild-blueberry-free", "Berries")]
    [InlineData("crop-flax-3", "Crops")]
    [InlineData("flower-lupine-free", "Flowers")]
    [InlineData("tallplant-tule-water-normal", "Reeds")]
    [InlineData("fruittree-branch", "Fruit")]
    [InlineData("boat-raft-oak", "Raft")]
    [InlineData("boat-sailed-pine", "Sailboat")]
    [InlineData("ore-rich-quartz_nativegold-granite", "DeepGold")]
    [InlineData("looseores-nativecopper-granite-free", "SurfaceCopper")]
    [InlineData("trader-male-artisan-temperate", "TraderArtisan")]
    [InlineData("mushroom-flyagaric-normal", "ToxicPsychedelic")]
    public void MatchResourceProfile(string code, string profile)
    {
        var config = new AtlasClientConfig();
        Assert.Equal(profile, MarkerRule.Match(code, config)?.Profile);
        Assert.True(config.Profiles.ContainsKey(profile));
    }

    [Fact]
    public void CustomizeWithoutInjectingCommandArguments()
    {
        var config = new AtlasClientConfig();
        var profile = config.Profiles["Berries"];
        profile.Name = "Food";
        profile.Color = "#8844aa";
        profile.Icon = "home";
        profile.Radius = 32;
        profile.Pin = true;
        var rule = MarkerRule.Match("fruitingbush-wild-blueberry-free", config)!.Value;
        var selected = rule.Resolve(config, "Blueberries", _ => true);
        Assert.Equal(new MarkerStyle("Food", "home", "#8844aa", 32, true), selected);
        profile.Name = "Name\n/other";
        profile.Color = "#ABCDEF unexpected";
        profile.Icon = "home unexpected";
        Assert.Equal("Blueberries", rule.Resolve(config, "Blueberries", _ => true)?.Name);
        Assert.Equal(rule.Color, rule.Resolve(config, "Blueberries", _ => true)?.Color);
        Assert.NotEqual(profile.Icon, rule.Resolve(config, "Blueberries", _ => true)?.Icon);
        profile.Enabled = false;
        Assert.Null(rule.Resolve(config, "Blueberries", _ => true));
    }

    [Fact]
    public void BorderWidthExpandsOnlyAroundTheGlyph()
    {
        int side = 32;
        var alpha = new byte[side * side];
        int center = side * 16 + 16;
        alpha[center] = 255;
        var pixels = MarkerShade.Outline(alpha, side, 4);
        Assert.Equal(255, pixels[center + 4]);
        Assert.Equal(0, pixels[center + 5]);
        Assert.Equal(0, pixels[center + 4 * side + 4]);
        Assert.Equal(0, pixels[center]);
        Assert.Equal(0, MarkerShade.Outline(alpha, side, 1)[center + 2]);
        Assert.All(MarkerShade.Outline(alpha, side, 0), x => Assert.Equal(0, x));
    }

    [Fact]
    public void DefaultsAndExternalModsPreserveVanillaControls()
    {
        var config = new AtlasClientConfig();
        Assert.False(config.AutoMarkers);
        Assert.Equal(100, config.WaypointSize);
        var policy = MarkerPolicy.Detect(id => id is "egocaribautomapmarkers" or "altmapiconrenderercontinued" or "mwi");
        Assert.False(policy.Auto);
        Assert.False(policy.Style);
        Assert.False(policy.MoveDialog);
        Assert.True(MarkerPolicy.Detect(_ => false).Auto);
    }

    [Theory]
    [InlineData("looseores-nativecopper-granite-free", "ore_copper", "rocks")]
    [InlineData("ore-rich-cassiterite-granite", "ore_tin", "pick")]
    [InlineData("peat-none", "other_peat", "rocks")]
    [InlineData("smallberrybush-blueberry-ripe", "food_berry_blueberry", "berries")]
    [InlineData("trader-agriculture", "trader_agriculture", "trader")]
    [InlineData("trader-female-buildmaterials-cold", "trader_buildingMaterials", "trader")]
    [InlineData("bigberrybush-redcurrant-empty", "food_berry_black_red_white_currant", "berries")]
    public void PreferRegisteredIconsAndFallBack(string code, string icon, string fallback)
    {
        var marker = MarkerRule.Match(code, new());
        Assert.NotNull(marker);
        Assert.Equal(icon, marker.Value.Icon(k => k == icon || k == fallback));
        Assert.Equal(fallback, marker.Value.Icon(k => k == fallback));
        Assert.Equal("circle", marker.Value.Icon(k => k == "circle"));
    }

    [Theory]
    [InlineData("egocaribautomapmarkers", false, true, true)]
    [InlineData("mwi", true, true, false)]
    [InlineData("altmapiconrenderercontinued", true, false, true)]
    public void OnlyYieldTheAffectedFeature(string mod, bool auto, bool scale, bool position) =>
        Assert.Equal(new MarkerPolicy(auto, scale, position), MarkerPolicy.Detect(id => id == mod));

    [Fact]
    public void IgnoreUnrelatedAndDisabledTargets()
    {
        Assert.Null(MarkerRule.Match("rock-granite", new()));
        Assert.Null(MarkerRule.Match("ore-rich-galena-basalt", new() { MarkOres = false }));
        Assert.Null(MarkerRule.Match("trader-artisan", new() { MarkTraders = false }));
        Assert.Null(MarkerRule.Match("wildbeehive-large", new() { MarkPlants = false }));
    }

    [Fact]
    public void DeduplicatePendingAndConfirmedWithinRadiusAcrossLabelFormats()
    {
        var point = new MarkerTarget("Copper", 20, 70, 10);
        Assert.True(point.Covered("Copper [10, 50, 5]", 23, 70, 14, 5));
        Assert.False(point.Covered("Copper ore", 20, 70, 10, 5));
        Assert.False(point.Covered("Copper", 20, 80, 10, 5));
        var queue = new MarkerCooldown();
        Assert.True(queue.Accept(point, 5, 100));
        Assert.False(queue.Accept(point with { X = 21 }, 5, 2200));
        Assert.True(queue.Accept(point, 5, 17000));
    }
}
