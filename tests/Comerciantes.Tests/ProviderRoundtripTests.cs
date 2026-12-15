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
        ComerciantesConfig defaults = SettingConfigMapper.Parse<ComerciantesConfig>(ws.ExportEffectiveJson(), schema, () => new ComerciantesConfig(), SettingAuthority.Server);
        Assert.Equal(EconomyMode.Balanced, defaults.EconomyMode);
        Assert.Equal(1.0, defaults.BuyPriceMultiplier);
        Assert.Equal(0.10, defaults.SaturationMinFloor);

        SettingsDraft draft = ws.CreateDraft();
        Assert.True(draft.SetValue("EconomyMode", SettingRawValue.From("Stingy")));
        Assert.Equal(1.25, draft.GetValue("BuyPriceMultiplier").Token!.Value<double>());
        Assert.Equal(0.75, draft.GetValue("SellPayoutMultiplier").Token!.Value<double>());
        Assert.True(draft.SetValue("ItemValueOverrides", SettingRawValue.From(JObject.Parse("{\"game:pickaxe-*\":2.5}"))));
        Assert.True(draft.SetValue("SaturationGroups", SettingRawValue.From(JObject.Parse("{\"ores\":[\"game:ore-*\"]}"))));
        Assert.False(draft.SetValue("ItemValueOverrides", SettingRawValue.From("not-a-map")));
        Assert.True(draft.Save().Success);

        ComerciantesConfig committed = SettingConfigMapper.Parse<ComerciantesConfig>(ws.ExportEffectiveJson(), schema, () => new ComerciantesConfig(), SettingAuthority.Server);
        Assert.Equal(EconomyMode.Stingy, committed.EconomyMode);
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
