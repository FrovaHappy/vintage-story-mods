using Xunit;

namespace Comerciantes.Tests;

public sealed class MaterialCoverageTests
{
    private readonly ItemValuationRegistry _registry = new();

    public MaterialCoverageTests() => _registry.ApplyExplicitConfig(TestRepoPaths.LoadItemValuesFile());

    [Fact]
    public void StartupMaterialsMatchTheirFamilies()
    {
        Assert.Equal(Price("treeseed-maple"), Price("treeseed-crimsonkingmaple"));
        Assert.Equal(Price("knife-generic-flint"), Price("chisel-flint"));
        foreach (string variant in new[] { "eurasian-adult", "eurasian-elder", "redriver-adult", "warthog-adult" })
        {
            int count = variant == "warthog-adult" ? 4 : 5;
            for (int i = 1; i <= count; i++)
                Assert.Equal(Price($"tusk-pig-{variant}"), Price($"tusk-pig-{variant}-{i:00}"));
        }
    }

    private double Price(string path)
    {
        var result = _registry.Resolve($"game:{path}");
        Assert.True(result.Value > 0, path);
        return result.Value;
    }

    [Theory]
    [InlineData("ingot", "bismuth bismuthbronze blackbronze brass chromium copper cupronickel electrum gold iron meteoriciron lead molybdochalkos platinum nickel silver stainlesssteel steel tin tinbronze titanium uranium zinc blistersteel leadsolder silversolder")]
    [InlineData("armor-body", "plate-iron scale-steel lamellar-copper chain-gold brigandine-meteoriciron jerkin-leather tailored-red-linen hide-bear-sun")]
    [InlineData("arrow", "flint obsidian copper tinbronze bismuthbronze blackbronze iron meteoriciron steel")]
    [InlineData("hide", "prepared-medium raw-small pelt-bear-black-complete oiled-raccoon-common")]
    [InlineData("plank", "oak pine purpleheart aged")]
    [InlineData("nugget", "nativecopper limonite nativegold galena cassiterite chromite ilmenite sphalerite nativesilver bismuthinite magnetite hematite malachite pentlandite uranium wolframite rhodochrosite")]
    [InlineData("ore", "alum lapislazuli corundum anthracite borax cinnabar lignite bituminouscoal sylvite quartz olivine sulfur fluorite graphite kernite phosphorite")]
    [InlineData("crushed", "alum quartz bauxite olivine peridotite ilmenite cassiterite chromite galena lapislazuli cinnabar iron sphalerite")]
    [InlineData("powder", "charcoal flint sulfur borax sylvite alum cinnabar lapislazuli iron-raw iron-oxide")]
    [InlineData("stone", "andesite chalk chert conglomerate limestone claystone granite sandstone shale basalt peridotite phyllite slate obsidian kimberlite scoria tuff bauxite halite suevite whitemarble redmarble greenmarble travertine meteorite-iron")]
    [InlineData("gem", "diamond-rough emerald-rough olivine_peridot-rough")]
    public void ResourceVariantsHavePrices(string prefix, string variants)
    {
        foreach (var name in variants.Split(' ')) Price($"{prefix}-{name}");
    }

    [Theory]
    [InlineData("nativecopper", "nativecopper", 3, 4, 5, 7)]
    [InlineData("cassiterite", "cassiterite", 1, 2, 3, 4)]
    [InlineData("hematite", "hematite", 4, 5, 6, 8)]
    [InlineData("quartz_nativegold", "nativegold", 1, 2, 3, 4)]
    [InlineData("quartz_nativesilver", "nativesilver", 2, 3, 4, 5)]
    [InlineData("galena_nativesilver", "nativesilver", 3, 4, 5, 7)]
    public void GradedOreTracksRecoverableMetal(string ore, string nugget, params int[] counts)
    {
        string[] grades = ["poor", "medium", "rich", "bountiful"];
        for (int i = 0; i < grades.Length; i++)
        {
            var path = $"{grades[i]}-{ore}-granite";
            double raw = Price($"ore-{path}");
            Assert.Equal(Price($"nugget-{nugget}") * counts[i] * .9, raw, 8);
            Assert.Equal(2 * raw, Price($"crystalizedore-{path}"), 8);
            Assert.Equal(counts[i] / 20d, _registry.Resolve($"game:ore-{path}").Definition!.EquivalentUnits);
        }
    }

    [Fact]
    public void VanillaOreCatalogCoversEveryGradeAndHost()
    {
        foreach (string mineral in "bismuthinite cassiterite chromite galena galena_nativesilver hematite ilmenite limonite magnetite malachite nativecopper pentlandite quartz_nativegold quartz_nativesilver rhodochrosite sphalerite stibnite uranium wolframite".Split())
        foreach (string grade in "poor medium rich bountiful".Split())
        foreach (string host in "andesite basalt chalk chert claystone conglomerate granite greenmarble kimberlite limestone peridotite phyllite redmarble sandstone shale slate whitemarble".Split())
        {
            string suffix = $"{grade}-{mineral}-{host}";
            Assert.Equal(2 * Price("ore-" + suffix), Price("crystalizedore-" + suffix), 8);
        }
    }

    [Fact]
    public void ResourcesRequireKnownIdentifiers()
    {
        foreach (string id in new[] { "game:ore-poor-fake-granite", "game:ore-rich-hematite-newrock",
            "other:ore-rich-hematite-granite", "game:ore-new", "game:ore-rich-fake_nativegold-granite" })
            Assert.Equal(0, _registry.Resolve(id).Value);
        Assert.True(Price("ore-lignite") < Price("ore-bituminouscoal"));
        Assert.True(Price("ore-bituminouscoal") < Price("ore-anthracite"));
        Assert.True(Price("stone-meteorite-iron") > Price("stone-granite"));
    }

    [Fact]
    public void MetalWorkReflectsInputAndProcessing()
    {
        foreach (string metal in "copper tinbronze bismuthbronze blackbronze iron meteoriciron steel".Split())
        {
            double ingot = Price("ingot-" + metal);
            Assert.True(Price("metalplate-" + metal) > 2 * ingot);
            Assert.True(Price("rod-" + metal) > .5 * ingot);
            Assert.Equal(ingot, Price("metalbit-" + metal) * 20, 10);
            Assert.True(Price("pickaxehead-" + metal) < Price("pickaxe-" + metal));
            Assert.True(Price("armor-head-plate-" + metal) < Price("armor-body-plate-" + metal));
            foreach (string part in "metalchain metalnailsandstrips metallamellae metalscale hammer chisel saw shovel hoe spear-generic knife-generic scythe shears prospectingpick".Split())
                Price(part + "-" + metal);
        }
        Assert.True(Price("ingot-iron") < Price("ingot-meteoriciron"));
        Assert.True(Price("ingot-meteoriciron") < Price("ingot-steel"));
        Assert.True(Price("axe-flint") < Price("axe-felling-copper"));
        Assert.Equal(0, _registry.Resolve("game:blade-falx-admin").Value);
        Assert.Equal(0, _registry.Resolve("game:random-iron").Value);
        Assert.Equal(0, _registry.Resolve("other:hammer-iron").Value);
        Assert.Equal(0, _registry.Resolve("game:hammer-newmetal").Value);
        _registry.ApplyConfigOverrides(new Dictionary<string, double> { ["game:hammer-iron"] = 13 });
        Assert.Equal(13, Price("hammer-iron"));
    }

    [Fact]
    public void ShieldUsesItsMetalAttribute()
    {
        var shield = new Vintagestory.API.Common.ItemStack(new TestItem("game:shield-metal"));
        shield.Attributes.SetString("metal", "steel");
        Assert.Equal(_registry.Resolve("game:shield-metal", "steel").Value, _registry.GetBaseValue(shield));
        Assert.True(_registry.GetBaseValue(shield) > Price("shield-metal"));
    }

    [Fact]
    public void AuditReportsMissingVariantsOnceWithoutPricingModsOrExcludedItems()
    {
        string[] codes = ["game:ore-new", "game:nugget-new", "other:ore-new", "game:ore-new",
            "game:ore-borax", "game:metalplate-copper", "game:gear-rusty", "game:blade-falx-admin",
            "game:armor-head-plate-new", "game:hammer-new", "game:stone-new", "game:powder-new",
            "game:ore-rich-new-granite", "game:plank-new"];
        _registry.ApplyConfigOverrides(new Dictionary<string, double> { ["game:hammer-new"] = 1 });
        Assert.Equal(new[] { "game:armor-head-plate-new", "game:nugget-new", "game:ore-new", "game:ore-rich-new-granite",
            "game:plank-new", "game:powder-new", "game:stone-new" }, _registry.MissingMaterials(codes));
    }

    [Fact]
    public void FuelAndIndustrialMineralsUseAppropriateMarkets()
    {
        Assert.Equal("fuel", TraderAffinityMatrix.ClassifyPath("ore-anthracite"));
        Assert.Equal("artisan_raw", TraderAffinityMatrix.ClassifyPath("ore-borax"));
        Assert.Equal("base_metals", TraderAffinityMatrix.ClassifyPath("metalbit-iron"));
    }
}
