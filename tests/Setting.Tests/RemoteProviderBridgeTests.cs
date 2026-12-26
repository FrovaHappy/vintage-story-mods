using Modules.Setting;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Setting.Tests;

public sealed class RemoteProviderBridgeTests
{
    private sealed class PresetConfig
    {
        public string Preset { get; set; } = "Balanced";
        public double Multiplier { get; set; } = 1.0;
    }

    private sealed class PresetProvider : SettingsProvider<PresetConfig>
    {
        public bool Committed { get; private set; }
        public string? LastChangedKey { get; private set; }

        public override string ModId => "remotemod";
        public override string DisplayName => "Remote Mod";
        public override string LogoAsset => "remotemod:textures/gui/modicon.png";

        protected override void RegisterDescriptors(ISettingRegistry registry)
        {
            registry.AddTab("main", "tab-main", 0);
            registry.AddSubTab("main", "general", "tab-general", 0);
            registry.AddSection("main", "general", "general", "section-general", 0);
            registry.AddDescriptor(new SettingDescriptor<PresetConfig, string>
            {
                Id = "Preset", JsonKey = "Preset", TabId = "main", SubTabId = "general", SectionId = "general",
                Default = "Balanced", Constraints = SettingConstraints.Choice("Balanced", "Aggressive"),
                Primitive = new StringSettingPrimitive(), Get = c => c.Preset, Set = (c, v) => c.Preset = v
            });
            registry.AddDescriptor(new SettingDescriptor<PresetConfig, double>
            {
                Id = "Multiplier", JsonKey = "Multiplier", TabId = "main", SubTabId = "general", SectionId = "general",
                Default = 1.0, Constraints = SettingConstraints.Range(0.1, 10.0, 0.1),
                Editor = new("number") { Min = 0.1, Max = 10 },
                Applies = SettingApplication.Restart, Unit = "x",
                Example = v => (v * 10).ToString("0"),
                Primitive = new FloatSettingPrimitive(), Get = c => c.Multiplier, Set = (c, v) => c.Multiplier = v
            });
        }

        protected override PresetConfig CreateConfig() => new();

        protected override void ApplyDomainChange(string? changedKey, PresetConfig config, SettingAuthority authority)
        {
            if (changedKey == "Preset" && config.Preset == "Aggressive")
            {
                config.Multiplier = 2.5;
            }
        }

        protected override void NormalizeConfig(PresetConfig config)
        {
            config.Multiplier = Math.Clamp(config.Multiplier, 0.1, 10.0);
        }

        protected override void OnCommitted(PresetConfig config, SettingAuthority authority, SettingCommitContext context)
        {
            Committed = true;
            LastChangedKey = context.ChangedKey;
        }
    }

    public sealed class FakeRemoteHost
    {
        private readonly SettingProviderBridge _bridge;
        public FakeRemoteHost(SettingProviderBridge bridge) => _bridge = bridge;
        public string GetProviderMetadataJson() => _bridge.GetMetadataJson();
        public string GetProviderSchemaJson() => _bridge.GetSchemaJson();
        public string GetSettingExample(string id, double value) => _bridge.GetSettingExample(id, value);
        public string TryNormalizeDescriptorJson(string descriptorId, string? rawJson, bool hasToken) =>
            _bridge.TryNormalizeDescriptorJson(descriptorId, rawJson, hasToken);
        public string NormalizeProviderJson(string fullJson, string? changedKey, bool hasChangedKey, string authorityName, string contextJson) =>
            _bridge.NormalizeProviderJson(fullJson, changedKey, hasChangedKey, authorityName, contextJson);
        public string MigrateProviderLayerJson(string json, int fromVersion, int toVersion, string authorityName) =>
            _bridge.MigrateProviderLayerJson(json, fromVersion, toVersion, authorityName);
        public void OnProviderCommittedJson(string json, string authorityName, string contextJson) =>
            _bridge.OnProviderCommittedJson(json, authorityName, contextJson);
    }

    [Fact]
    public void RemoteProviderAdapter_RoundTripsSchemaNormalizationAndCommit()
    {
        var provider = new PresetProvider();
        var bridge = new SettingProviderBridge(provider);
        var remoteHost = new FakeRemoteHost(bridge);
        var adapter = new RemoteProviderAdapter(remoteHost, bridge.GetMetadataJson());
        var manager = new SettingManager(new InMemorySettingsStorage());
        Assert.True(manager.RegisterProvider(adapter, out string? error), error);

        SettingsWorkspace workspace = manager.OpenSingleplayer("remotemod", "world")!;
        SettingRegistry schema = workspace.Schema;
        Assert.Equal(2, schema.Descriptors.Count);
        Assert.Null(schema.Descriptors.Single(d => d.EffectiveId == "Preset").Editor);
        Assert.Equal(10d, schema.Descriptors.Single(d => d.EffectiveId == "Multiplier").Editor!.Max);
        Assert.Contains(schema.Descriptors, d => d.EffectiveId == "Preset");
        Assert.Equal(SettingPrimitiveKind.Float, schema.Descriptors.Single(d => d.EffectiveId == "Multiplier").PrimitiveKind);

        SettingsDraft draft = workspace.CreateDraft();
        Assert.True(draft.SetValue("Preset", SettingRawValue.From("Aggressive")));
        Assert.Equal(2.5, draft.GetValue("Multiplier").Token!.Value<double>());
        var multiplier = schema.Descriptors.Single(d => d.EffectiveId == "Multiplier");
        Assert.Equal(SettingApplication.Restart, multiplier.Applies);
        Assert.Equal("x", multiplier.Unit);
        Assert.Equal("25", draft.Example(multiplier));
        Assert.True(draft.Undo());
        Assert.False(draft.IsDirty);
        Assert.True(draft.Redo());
        Assert.Equal("25", draft.Example(multiplier));
        Assert.True(draft.SetValue("Preset", SettingRawValue.From("NotAChoice")));
        Assert.Equal("Balanced", draft.GetValue("Preset").Token!.Value<string>());
        Assert.True(draft.SetValue("Preset", SettingRawValue.From("Aggressive")));
        Assert.True(draft.SetValue("Multiplier", SettingRawValue.From(99.0)));
        Assert.Equal(10.0, draft.GetValue("Multiplier").Token!.Value<double>());
        Assert.True(draft.Save().Success);
        Assert.True(provider.Committed);
    }

    [Fact]
    public void RemoteProviderAdapter_InvokesMigrationHook()
    {
        var provider = new PresetProvider();
        var bridge = new SettingProviderBridge(provider);
        var remoteHost = new FakeRemoteHost(bridge);
        var adapter = new RemoteProviderAdapter(remoteHost, bridge.GetMetadataJson());
        JObject result = adapter.MigrateLayer(new JObject { ["Preset"] = "Aggressive" }, 0, 1, SettingAuthority.Server);
        Assert.Equal("Aggressive", result.Value<string>("Preset"));
    }
}
