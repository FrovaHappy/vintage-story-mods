using Modules.Setting;
using Vintagestory.API.Util;

namespace SeraphAtlas;

internal sealed class AtlasClientConfig
{
    public bool EnableDebugLogging { get; set; }
    public bool MoveMarkerDialog { get; set; } = true;
    public int WaypointSize { get; set; } = 100;
    public int MarkerShadeOpacity { get; set; } = 65;
    public bool MarkBoats { get; set; } = true;
    public bool MarkOnDismount { get; set; }
    public Dictionary<string, MarkerProfile> Profiles { get; } =
        MarkerProfile.GroupOf.Keys.Concat(MarkerProfile.Groups.Keys).ToDictionary(key => key,
            key => new MarkerProfile { Icon = MarkerProfile.Groups.ContainsKey(key) ? "*" : MarkerProfile.DefaultIcon(key) });
    public bool AutoMarkers { get; set; }
    public bool ExtraMarkers { get; set; } = true;
    public bool MarkOnSneak { get; set; } = true;
    public bool MarkOnInteract { get; set; }
    public bool MarkPlants { get; set; } = true;
    public bool IgnoreFarmland { get; set; } = true;
    public bool MarkOres { get; set; } = true;
    public bool MarkDeposits { get; set; } = true;
    public bool MarkTraders { get; set; } = true;
    public bool PinMarkers { get; set; }
    public bool LabelCoordinates { get; set; }
    public int MarkerRadius { get; set; } = 16;
}

internal sealed class AtlasSettingsProvider(Func<string[]>? icons = null) : ISettingsProvider
{
    private SettingGridChoice[] IconChoices()
    {
        string[] ids = icons?.Invoke() ?? [];
        string Symbol(string id) => "wp" + id.UcFirst();
        return IconPage.Build(ids).SelectMany(page =>
        {
            string group = Symbol(ids.Contains(page.Symbol) ? page.Symbol : ids[page.Sheets[0][0]]);
            return page.Sheets.SelectMany(s => s).Select(i => new SettingGridChoice(ids[i], Symbol(ids[i]), group));
        }).ToArray();
    }

    public const string Id = "seraphatlas";
    public string ModId => Id;
    public string DisplayName => "Seraph Atlas";
    public string LogoAsset => string.Empty;
    public string RequiredApiRange => "[1.0,2.0)";
    public bool ClientOnly => true;
    public bool LocalWorldOverrides => true;

    public void Register(ISettingRegistry registry)
    {
        registry.AddTab("client", "config-tab-client", 0);
        registry.AddSubTab("client", "markers", "config-markers", 0);
        registry.AddSection("client", "markers", "style", "config-style", 0);
        registry.AddSection("client", "markers", "auto", "config-automatic", 1);
        var defaults = new AtlasClientConfig();
        int order = 0;
        string tab = "markers";
        void Add<T>(string id, string label, ISettingPrimitive<T> primitive, Func<AtlasClientConfig, T> get,
            Action<AtlasClientConfig, T> set, SettingConstraints constraints, string section = "auto",
            int row = 0, Func<SettingGridChoice[]>? grid = null)
        {
            registry.AddDescriptor(new SettingDescriptor<AtlasClientConfig, T>
            {
                Id = id, JsonKey = id, TabId = "client", SubTabId = tab, SectionId = section,
                Authority = SettingAuthority.Client, Order = order++,
                CardRow = row, Grid = grid, GridKey = grid == null ? "" : "waypoints",
                AutomaticText = label switch
                {
                    "name" => MarkerProfile.NameHint(section),
                    "color" => MarkerProfile.DefaultColor(section),
                    "group-color" => "config-individual",
                    _ => ""
                },
                OverrideId = label == "color" ? tab + "StyleColor" : "",
                LabelKey = "config-" + label, HelpKey = "help-" + label,
                Primitive = primitive, Default = get(defaults),
                Constraints = constraints, Get = get, Set = set
            });
        }
        void Toggle(string id, string label, Func<AtlasClientConfig, bool> get, Action<AtlasClientConfig, bool> set,
            string section = "auto", int row = 0) => Add(id, label, new BoolSettingPrimitive(), get, set, SettingConstraints.None, section, row);
        Toggle(nameof(defaults.MoveMarkerDialog), "move", c => c.MoveMarkerDialog, (c,v) => c.MoveMarkerDialog = v, "style");
        Add(nameof(defaults.WaypointSize), "size", new IntSettingPrimitive(), c => c.WaypointSize,
            (c,v) => c.WaypointSize = v, SettingConstraints.Range(50, 200, 5), "style");
        Add(nameof(defaults.MarkerShadeOpacity), "shade", new IntSettingPrimitive(), c => c.MarkerShadeOpacity,
            (c,v) => c.MarkerShadeOpacity = v, SettingConstraints.Range(0, 100, 5), "style");
        Toggle(nameof(defaults.AutoMarkers), "auto", c => c.AutoMarkers, (c,v) => c.AutoMarkers = v);
        Toggle(nameof(defaults.ExtraMarkers), "extra", c => c.ExtraMarkers, (c,v) => c.ExtraMarkers = v);
        Toggle(nameof(defaults.MarkOnSneak), "sneak", c => c.MarkOnSneak, (c,v) => c.MarkOnSneak = v);
        Toggle(nameof(defaults.MarkOnInteract), "interact", c => c.MarkOnInteract, (c,v) => c.MarkOnInteract = v);
        Toggle(nameof(defaults.MarkPlants), "plants", c => c.MarkPlants, (c,v) => c.MarkPlants = v);
        Toggle(nameof(defaults.IgnoreFarmland), "farmland", c => c.IgnoreFarmland, (c,v) => c.IgnoreFarmland = v);
        Toggle(nameof(defaults.MarkOres), "ores", c => c.MarkOres, (c,v) => c.MarkOres = v);
        Toggle(nameof(defaults.MarkDeposits), "deposits", c => c.MarkDeposits, (c,v) => c.MarkDeposits = v);
        Toggle(nameof(defaults.MarkTraders), "traders", c => c.MarkTraders, (c,v) => c.MarkTraders = v);
        Toggle(nameof(defaults.MarkBoats), "boats", c => c.MarkBoats, (c,v) => c.MarkBoats = v);
        Toggle(nameof(defaults.MarkOnDismount), "dismount", c => c.MarkOnDismount, (c,v) => c.MarkOnDismount = v);
        Toggle(nameof(defaults.PinMarkers), "pin", c => c.PinMarkers, (c,v) => c.PinMarkers = v);
        Toggle(nameof(defaults.LabelCoordinates), "coords", c => c.LabelCoordinates, (c,v) => c.LabelCoordinates = v);
        Add(nameof(defaults.MarkerRadius), "radius", new IntSettingPrimitive(), c => c.MarkerRadius,
            (c,v) => c.MarkerRadius = v, SettingConstraints.Range(1, 128, 1));
        int index = 1;
        foreach (var (group, keys) in MarkerProfile.Groups)
        {
            tab = group;
            registry.AddSubTab("client", group, "config-" + group, index++);
            string shared = group + "Style";
            registry.AddSection("client", group, shared, "config-group", order);
            Add(shared + "Icon", "group-icon", new StringSettingPrimitive(), c => c.Profiles[group].Icon,
                (c,v) => c.Profiles[group].Icon = v, SettingConstraints.None, shared, 1, IconChoices);
            Add(shared + "Color", "group-color", new StringSettingPrimitive(), c => c.Profiles[group].Color,
                (c,v) => c.Profiles[group].Color = v, SettingConstraints.None, shared, 1);
            foreach (string key in keys)
            {
                registry.AddSection("client", group, key, "config-" + key, order);
                Toggle(key + "Enabled", "enabled", c => c.Profiles[key].Enabled, (c,v) => c.Profiles[key].Enabled = v, key, 1);
                Toggle(key + "Pin", "profile-pin", c => c.Profiles[key].Pin, (c,v) => c.Profiles[key].Pin = v, key, 1);
                Add(key + "Name", "name", new StringSettingPrimitive(), c => c.Profiles[key].Name,
                    (c,v) => c.Profiles[key].Name = v, SettingConstraints.None, key, 2);
                Add(key + "Icon", "icon", new StringSettingPrimitive(), c => c.Profiles[key].Icon,
                    (c,v) => c.Profiles[key].Icon = v, SettingConstraints.None, key, 2, IconChoices);
                Add(key + "Color", "color", new StringSettingPrimitive(), c => c.Profiles[key].Color,
                    (c,v) => c.Profiles[key].Color = v, SettingConstraints.None, key, 3);
                Add(key + "Radius", "profile-radius", new IntSettingPrimitive(), c => c.Profiles[key].Radius,
                    (c,v) => c.Profiles[key].Radius = v, SettingConstraints.Range(0, 128, 1), key, 3);
            }
        }
        registry.AddSubTab("client", "debug", "config-section-debug", index);
        registry.AddSection("client", "debug", "debug", "config-section-debug", 0);
        registry.AddDescriptor(new SettingDescriptor<AtlasClientConfig, bool>
        {
            Id = nameof(AtlasClientConfig.EnableDebugLogging), JsonKey = nameof(AtlasClientConfig.EnableDebugLogging),
            TabId = "client", SubTabId = "debug", SectionId = "debug", Authority = SettingAuthority.Client,
            LabelKey = "config-debug", HelpKey = "config-debug-comment",
            Primitive = new BoolSettingPrimitive(), Default = false, Constraints = SettingConstraints.None,
            Get = config => config.EnableDebugLogging, Set = (config, value) => config.EnableDebugLogging = value
        });
    }
}
