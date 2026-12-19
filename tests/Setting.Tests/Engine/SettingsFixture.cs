using Modules.Setting;
using Xunit;

namespace Setting.Tests;

internal static class SettingsFixture
{
    internal sealed class TestConfig
    {
        public bool Enabled { get; set; } = true;
        public int Count { get; set; } = 5;
        public double Scale { get; set; } = 1.5;
        public string Label { get; set; } = "alpha";
        public string ClientFlag { get; set; } = "one";
        public List<string> Tags { get; set; } = [];
    }

    internal class TestProvider : SettingsProvider<TestConfig>
    {
        public override string ModId => "testmod";
        public override string DisplayName => "Test Mod";
        public override string LogoAsset => "testmod:textures/gui/modicon.png";

        protected override void RegisterDescriptors(ISettingRegistry registry)
        {
            registry.AddTab("main", "tab-main", 0);
            registry.AddSubTab("main", "general", "tab-general", 0);
            registry.AddSection("main", "general", "general", "section-general", 0);
            registry.AddDescriptor(new SettingDescriptor<TestConfig, bool>
            {
                Id = "Enabled", JsonKey = "Enabled", TabId = "main", SubTabId = "general", SectionId = "general",
                Default = true, Primitive = new BoolSettingPrimitive(), Get = c => c.Enabled, Set = (c, v) => c.Enabled = v
            });
            registry.AddDescriptor(new SettingDescriptor<TestConfig, int>
            {
                Id = "Count", JsonKey = "Count", TabId = "main", SubTabId = "general", SectionId = "general",
                Default = 5, Constraints = SettingConstraints.Range(1, 10), Primitive = new IntSettingPrimitive(),
                Get = c => c.Count, Set = (c, v) => c.Count = v
            });
            registry.AddDescriptor(new SettingDescriptor<TestConfig, double>
            {
                Id = "Scale", JsonKey = "Scale", TabId = "main", SubTabId = "general", SectionId = "general",
                Default = 1.5, Constraints = SettingConstraints.Range(0.5, 4), Primitive = new FloatSettingPrimitive(),
                Get = c => c.Scale, Set = (c, v) => c.Scale = v
            });
            registry.AddDescriptor(new SettingDescriptor<TestConfig, string>
            {
                Id = "Label", JsonKey = "Label", TabId = "main", SubTabId = "general", SectionId = "general",
                Default = "alpha", Constraints = SettingConstraints.Choice("alpha", "beta"), Primitive = new StringSettingPrimitive(),
                Get = c => c.Label, Set = (c, v) => c.Label = v
            });
            registry.AddDescriptor(new SettingDescriptor<TestConfig, string>
            {
                Id = "ClientFlag", JsonKey = "ClientFlag", TabId = "main", SubTabId = "general", SectionId = "general",
                Authority = SettingAuthority.Client, Default = "one", Constraints = SettingConstraints.Choice("one", "two"),
                Primitive = new StringSettingPrimitive(), Get = c => c.ClientFlag, Set = (c, v) => c.ClientFlag = v
            });
        }

        protected override TestConfig CreateConfig() => new();
        protected override void NormalizeConfig(TestConfig config) { }
    }

    internal static (SettingManager Manager, InMemorySettingsStorage Storage) CreateManager()
    {
        var storage = new InMemorySettingsStorage();
        var manager = new SettingManager(storage);
        Assert.True(manager.RegisterProvider(new TestProvider(), out string? error), error);
        return (manager, storage);
    }
}
