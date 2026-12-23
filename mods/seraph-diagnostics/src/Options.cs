using Modules.Diagnostics;
using Modules.Setting;

namespace SeraphDiagnostics;

internal enum PanelKey { F8, F9, F10, F3 }

internal sealed class Options : ISettingsProvider
{
    public const string Id = "seraphdiagnostics";
    public string ModId => Id;
    public string DisplayName => "Seraph Diagnostics";
    public string LogoAsset => string.Empty;
    public string RequiredApiRange => "[1.0,2.0)";
    public bool ClientOnly => true;
    public Level Level = Level.Basic;
    public PanelKey Shortcut = PanelKey.F3;
    public bool ProcessMetrics = true;
    public bool Map = true;
    public bool Features = true;

    public void Register(ISettingRegistry registry)
    {
        registry.AddTab("client", "client", 0);
        registry.AddSubTab("client", "capture", "capture", 0);
        registry.AddSection("client", "capture", "capture", "capture", 0);
        int order = 0;
        void Add<T>(string key, ISettingPrimitive<T> primitive, T initial, SettingConstraints constraints,
            Func<Options,T> get, Action<Options,T> set) =>
            registry.AddDescriptor(new SettingDescriptor<Options,T>
            {
                Id = key, JsonKey = key, TabId = "client", SubTabId = "capture", SectionId = "capture",
                Authority = SettingAuthority.Client, Order = order++, LabelKey = key, HelpKey = key + "-help",
                Primitive = primitive, Default = initial, Constraints = constraints, Get = get, Set = set
            });
        Add("level", new EnumSettingPrimitive<Level>(), Level.Basic, SettingConstraints.Choice(Enum.GetNames<Level>()),
            o => o.Level, (o,v) => o.Level = v);
        Add("shortcut", new EnumSettingPrimitive<PanelKey>(), PanelKey.F3, SettingConstraints.Choice(Enum.GetNames<PanelKey>()),
            o => o.Shortcut, (o,v) => o.Shortcut = v);
        Add("process", new BoolSettingPrimitive(), true, SettingConstraints.None, o => o.ProcessMetrics, (o,v) => o.ProcessMetrics = v);
        Add("map", new BoolSettingPrimitive(), true, SettingConstraints.None, o => o.Map, (o,v) => o.Map = v);
        Add("features", new BoolSettingPrimitive(), true, SettingConstraints.None, o => o.Features, (o,v) => o.Features = v);
    }
}
