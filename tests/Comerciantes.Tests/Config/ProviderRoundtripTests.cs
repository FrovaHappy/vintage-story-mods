using Modules.Setting;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Comerciantes.Tests;

public sealed class ProviderRoundtripTests
{
    [Fact]
    public void RoundTrip_PreservesDefaultsAndComplexCodecs()
    {
        var manager = new SettingManager(new InMemorySettingsStorage());
        Assert.True(manager.RegisterProvider(new ComerciantesSettingsProvider(), out string? error), error);
        SettingsWorkspace ws = manager.OpenSingleplayer("tradersoverhaul", "world")!;
        SettingRegistry schema = ws.Schema;
        var visible = schema.Descriptors.Where(d => d.IsVisible).ToArray();
        Assert.DoesNotContain(visible, d => d.LabelKey == "config-saturation-s50");
        Assert.Equal("advanced", visible.Single(d => d.LabelKey == "config-requests").SectionId);
        Assert.Equal("rules", visible.Single(d => d.LabelKey == "config-enable-instant-trade").SectionId);
        ComerciantesConfig defaults = SettingConfigMapper.Parse<ComerciantesConfig>(ws.ExportEffectiveJson(), schema, () => new ComerciantesConfig(), SettingAuthority.Server);
        Assert.Equal(EconomyMode.Normal, defaults.EconomyMode);
        Assert.Equal(1.0, defaults.BuyPriceMultiplier);
        Assert.Equal(0.10, defaults.SaturationMinFloor);

        SettingsDraft draft = ws.CreateDraft();
        Assert.True(draft.SetValue("Requests", SettingRawValue.From(JObject.Parse("""{"EventDays":3,"EventUnits":4}"""))));
        Assert.False(draft.SetValue("Requests", SettingRawValue.From(JObject.Parse("""{"OrderBudgetShare":2}"""))));
        Assert.True(draft.SetValue("ProsperityEnabled", SettingRawValue.From(false)));
        Assert.True(draft.SetValue("Prosperity", SettingRawValue.From(JObject.Parse("""{"CycleDays":4}"""))));
        Assert.False(draft.SetValue("Prosperity", SettingRawValue.From(JObject.Parse("""{"Levels":[10,5,7]}"""))));
        Assert.True(draft.SetValue("PreserveProsperityOnInactivity", SettingRawValue.From(false)));
        Assert.True(draft.SetValue("EconomyMode", SettingRawValue.From("Hard")));
        Assert.Equal(1.2, draft.GetValue("BuyPriceMultiplier").Token!.Value<double>());
        Assert.Equal(0.8, draft.GetValue("SellPayoutMultiplier").Token!.Value<double>());
        Assert.True(draft.SetValue("ItemValueOverrides", SettingRawValue.From(JObject.Parse("{\"game:pickaxe-*\":2.5}"))));
        Assert.True(draft.SetValue("SaturationGroups", SettingRawValue.From(JObject.Parse("{\"ores\":[\"game:ore-*\"]}"))));
        Assert.False(draft.SetValue("ItemValueOverrides", SettingRawValue.From("not-a-map")));
        Assert.False(draft.SetValue("ItemValueOverrides", SettingRawValue.From("""{"game:iron":1,"game:iron":2}""")));
        Assert.False(draft.SetValue("ItemValueOverrides", SettingRawValue.From("""{"game:*axe":2}""")));
        Assert.False(draft.SetValue("ItemValueOverrides", SettingRawValue.From("""{"game:iron":1e10}""")));
        Assert.False(draft.SetValue("SaturationGroups", SettingRawValue.From(JObject.Parse("""{"a":["game:x"],"b":["game:x"]}"""))));
        Assert.False(draft.SetValue("SaturationCaps", SettingRawValue.From(JObject.Parse("""{"fuel":{"MaxDemandRecoveryDays":-1}}"""))));
        Assert.True(draft.SetValue("AllowInferredValues", SettingRawValue.From(false)));
        Assert.True(draft.Save().Success);

        ComerciantesConfig committed = SettingConfigMapper.Parse<ComerciantesConfig>(ws.ExportEffectiveJson(), schema, () => new ComerciantesConfig(), SettingAuthority.Server);
        Assert.Equal(EconomyMode.Hard, committed.EconomyMode);
        Assert.False(committed.PreserveProsperityOnInactivity);
        Assert.False(committed.ProsperityEnabled);
        Assert.Equal(4, committed.Prosperity.CycleDays);
        Assert.Equal(3, committed.Requests.EventDays);
        Assert.Equal(4, committed.Requests.EventUnits);
        Assert.Equal(2.5, committed.ItemValueOverrides["game:pickaxe-*"]);
        Assert.Equal(["game:ore-*"], committed.SaturationGroups["ores"]);
    }

    [Fact]
    public void ShowValuationTooltip_IsClientAuthority()
    {
        var manager = new SettingManager(new InMemorySettingsStorage());
        Assert.True(manager.RegisterProvider(new ComerciantesSettingsProvider(), out _));
        SettingsWorkspace ws = manager.OpenSingleplayer("tradersoverhaul", "world")!;
        SettingDescriptor tip = ws.Schema.Descriptors.Single(d => d.Id == nameof(ComerciantesConfig.ShowValuationInInventoryTooltip));
        Assert.Equal(SettingAuthority.Client, tip.Authority);
        SettingDescriptor mode = ws.Schema.Descriptors.Single(d => d.Id == nameof(ComerciantesConfig.EconomyMode));
        Assert.Equal(SettingAuthority.Server, mode.Authority);
    }
}
