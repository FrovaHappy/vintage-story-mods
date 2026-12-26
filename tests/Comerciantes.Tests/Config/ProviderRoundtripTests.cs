using Modules.Setting;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Comerciantes.Tests;

public sealed class ProviderRoundtripTests
{
    private sealed class Host(SettingProviderBridge bridge)
    {
        public string GetProviderSchemaJson() => bridge.GetSchemaJson();
        public string GetSettingExample(string id, double value) => bridge.GetSettingExample(id, value);
        public string TryNormalizeDescriptorJson(string id, string? json, bool present) =>
            bridge.TryNormalizeDescriptorJson(id, json, present);
        public string NormalizeProviderJson(string json, string? key, bool changed, string authority, string context) =>
            bridge.NormalizeProviderJson(json, key, changed, authority, context);
        public string MigrateProviderLayerJson(string json, int from, int to, string authority) =>
            bridge.MigrateProviderLayerJson(json, from, to, authority);
        public void OnProviderCommittedJson(string json, string authority, string context) =>
            bridge.OnProviderCommittedJson(json, authority, context);
    }

    [Fact]
    public void RemotePriceUsesDraftAndProsperityRequiresSwitch()
    {
        var bridge = new SettingProviderBridge(new ComerciantesSettingsProvider());
        var manager = new SettingManager(new InMemorySettingsStorage());
        Assert.True(manager.RegisterProvider(new RemoteProviderAdapter(new Host(bridge), bridge.GetMetadataJson()), out _));
        var draft = manager.OpenSingleplayer("tradersoverhaul", "w")!.CreateDraft();
        var buy = draft.Workspace.VisibleDescriptors.Single(d => d.Id == "BuyPriceMultiplier");
        draft.SetValue(buy.Id, SettingRawValue.From(1.5));
        Assert.Equal("15", draft.Example(buy));
        draft.SetValue("ProsperityEnabled", SettingRawValue.From(false));
        Assert.False(draft.CanEdit("Prosperity"));
        Assert.True(draft.CanEdit("Requests"));
    }

    [Fact]
    public void RemoteEditorsKeepContractsAndCancelPreservesPendingWorldEdit()
    {
        var bridge = new SettingProviderBridge(new ComerciantesSettingsProvider());
        var manager = new SettingManager(new InMemorySettingsStorage());
        Assert.True(manager.RegisterProvider(new RemoteProviderAdapter(new Host(bridge), bridge.GetMetadataJson()), out var error), error);
        var ws = manager.OpenSingleplayer("tradersoverhaul", "world")!;
        var draft = ws.CreateDraft();
        foreach (var d in ws.VisibleDescriptors.Where(d => d.Editor != null))
            Assert.True(new JsonEditSession(d.Editor!, draft.GetValue(d.Id).Token!).Validate(), d.Id);
        Assert.Equal(5, ws.VisibleDescriptors.Count(d => d.Editor != null));
        Assert.All(ws.VisibleDescriptors.Where(d => d.Editor != null), d => Assert.True(d.Advanced));
        Assert.True(ws.VisibleDescriptors.Single(d => d.Id == "SaturationGroups").Editor!.Item!.Item!.AllowPrefix);
        string profile = draft.ExportSettings(SettingAuthority.Server);
        Assert.DoesNotContain("SaturationS50", profile);
        Assert.Null(draft.Profile(profile, SettingAuthority.Server).Error);
        const string id = "ItemValueOverrides";
        var field = ws.VisibleDescriptors.Single(d => d.Id == id).Editor!;
        Assert.True(field.PickCode);
        var edit = new JsonEditSession(field, draft.GetValue(id).Token!);
        var contract = new JsonContract(field, k => k, "integer");
        Assert.Contains("Record<string, number>", contract.Rows[0].Text);
        Assert.Same(contract.Rows[0].Property, contract.Keys("""{"game:iron":3.5}""").Single().Property);
        Assert.True(edit.Load("""{"game:iron":3.5}"""));
        Assert.True(draft.SetValue(id, SettingRawValue.From(edit.Root)));
        var cancelled = new JsonEditSession(field, draft.GetValue(id).Token!);
        Assert.True(cancelled.Load("{}"));
        Assert.True(cancelled.Dirty);
        Assert.Null(ws.CreateDraft().GetValue(id).Token!["game:iron"]);
        Assert.Equal(3.5, (double)draft.GetValue(id).Token!["game:iron"]!);
        Assert.True(draft.Save().Success);
        Assert.Equal(3.5, (double)manager.OpenSingleplayer("tradersoverhaul", "world")!.CreateDraft().GetValue(id).Token!["game:iron"]!);
    }

    [Fact]
    public void ServerChecksPermissionAndSchemaBeforeCoercion()
    {
        var manager = new SettingManager(new InMemorySettingsStorage());
        Assert.True(manager.RegisterProvider(new ComerciantesSettingsProvider(), out _));
        var ws = manager.OpenMultiplayerServer("tradersoverhaul", "world", true)!;
        var patch = JObject.Parse("{ItemValueOverrides:{'game:iron':2}}");
        Assert.False(ws.CommitServerSettings(patch, false).Success);
        Assert.True(ws.CommitServerSettings(patch, true).Success);
        patch["ItemValueOverrides"]!["game:iron"] = "3";
        Assert.False(ws.CommitServerSettings(patch, true).Success);
        Assert.False(ws.CommitServerSettings(JObject.Parse("{Requests:{EventDays:2,Extra:1}}"), true).Success);
        var client = manager.OpenMultiplayerClient("tradersoverhaul", "world", false)!;
        Assert.True(client.CreateDraft().IsReadOnly("Requests"));
        var guest = client.CreateDraft();
        Assert.DoesNotContain("Requests", guest.ExportSettings(SettingAuthority.Server));
        Assert.NotNull(guest.Profile(ws.CreateDraft().ExportSettings(SettingAuthority.Server), SettingAuthority.Server).Error);
    }

    [Theory]
    [InlineData("Prosperity", "Levels", "[1,2,3]", "[2,2,3]")]
    [InlineData("Requests", "EventDays", "1", "0")]
    [InlineData("SaturationCaps", "game:ore-*", "{\"MaxUnits\":0}", "{\"MaxUnits\":21}")]
    [InlineData("SaturationGroups", "ores", "[\"game:ore-*\"]", "[]")]
    [InlineData("ItemValueOverrides", "game:iron", "1000000", "1000001")]
    public void AdvancedEditors(string id, string key, string good, string bad)
    {
        var manager = new SettingManager(new InMemorySettingsStorage());
        Assert.True(manager.RegisterProvider(new ComerciantesSettingsProvider(), out _));
        var ws = manager.OpenSingleplayer("tradersoverhaul", "world")!;
        var descriptor = ws.Schema.Descriptors.Single(d => d.Id == id);
        Assert.NotNull(descriptor.Editor);
        var draft = ws.CreateDraft();
        var source = draft.GetValue(id).Token!;
        var edit = new JsonEditSession(descriptor.Editor!, source);
        if (id == "Prosperity")
        {
            Assert.Single(JsonPages.Split(edit.Formatted));
            Assert.Contains("\"Levels\": [6,", edit.Formatted);
            Assert.Contains("\"CycleDays\": 7", edit.Formatted);
        }
        edit.Root[key] = JToken.Parse(good);
        Assert.True(edit.Load(edit.Formatted));
        Assert.False(draft.IsDirty);
        Assert.True(draft.SetValue(id, SettingRawValue.From(edit.Root)));
        edit.Root[key] = JToken.Parse(bad);
        Assert.False(edit.Validate() && descriptor.TryNormalize(SettingRawValue.From(edit.Root), out _));
        Assert.True(draft.Save().Success);
        Assert.True(JToken.DeepEquals(draft.GetValue(id).Token, ws.CreateDraft().GetValue(id).Token));
    }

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
