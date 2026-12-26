using Modules.Setting;
using Modules.Utils;
using Newtonsoft.Json.Linq;
using Xunit;

namespace SeraphAtlas.Tests;

public sealed class SettingsTests
{
    [Fact]
    public void PlayerStyleSurvivesReopeningWithoutChangingWaypoints()
    {
        var manager = new SettingManager(new InMemorySettingsStorage());
        var provider = new AtlasSettingsProvider();
        Assert.True(manager.RegisterProvider(provider, out _));
        var draft = manager.OpenClient(provider.ModId, "world", true).CreateDraft();
        string profile = draft.ExportSettings(SettingAuthority.Client);
        Assert.Null(draft.Profile(profile, SettingAuthority.Client).Error);
        Assert.Empty(draft.Profile(profile, SettingAuthority.Client).Changes);
        Assert.True(draft.SetValue("PlayerArrow", SettingRawValue.From(true)));
        Assert.True(draft.SetValue("PlayerSize", SettingRawValue.From(175)));
        Assert.True(draft.SetValue("PlayerColor", SettingRawValue.From("#12Ab34")));
        Assert.True(draft.SetValue("PlayerBorderWidth", SettingRawValue.From(4)));
        Assert.True(draft.SetValue("PinPlayer", SettingRawValue.From(true)));
        Assert.True(draft.Save().Success);
        var config = new AtlasClientConfig();
        var reopened = manager.OpenClient(provider.ModId, "world", true);
        SettingConfigMapper.Apply(reopened.ExportEffectiveJson(), manager.GetSchema(provider.ModId)!, config,
            SettingAuthority.Client);
        Assert.Equal(new PlayerStyle(true, 175, 0x12ab34, 4, true), PlayerStyle.From(config));
        Assert.Equal(100, config.WaypointSize);
        Assert.Equal(2, config.MarkerBorderWidth);
        config.PlayerColor = "bad";
        Assert.Equal(0xffffff, PlayerStyle.From(config).Color);
    }

    [Theory]
    [InlineData(0, 0, 1)]
    [InlineData(90, 1, 0)]
    [InlineData(180, 0, -1)]
    [InlineData(270, -1, 0)]
    public void ArrowTipTracksCardinalTurnsWithoutReversingClassicIcon(int degrees, int x, int y)
    {
        var classic = PlayerStyle.From(new());
        var arrow = classic with { Arrow = true };
        float yaw = degrees * MathF.PI / 180;
        float rotation = arrow.Rotation(yaw);
        // The arrow tip starts below the center at (52, 84) in the 104 px texture.
        Assert.Equal((float)x, -MathF.Sin(rotation), 5);
        Assert.Equal((float)y, MathF.Cos(rotation), 5);
        Assert.Equal(MathF.PI - yaw, classic.Rotation(yaw));
    }

    [Fact]
    public void PlayerPinPreservesBearingAndLeavesVisiblePositionsAlone()
    {
        Assert.Equal((70f, 35f), PlayerStyle.PinToEdge(70, 35, 200, 100, 10));
        Assert.Equal((190f, 68f), PlayerStyle.PinToEdge(300, 90, 200, 100, 10));
        Assert.Equal((80f, 10f), PlayerStyle.PinToEdge(50, -50, 200, 100, 10));
        Assert.Equal((5f, 5f), PlayerStyle.PinToEdge(80, 90, 10, 10, 10));
    }

    [Fact]
    public void PlayerLayerPatchCanBeReinstalled()
    {
        for (int i = 0; i < 2; i++)
        {
            using var patch = PlayerIndicator.Install(null!, null!, new(), Assert.Fail);
            Assert.NotNull(patch);
        }
    }

    [Fact]
    public void TravelSettingsOnlyOfferBoatProfiles()
    {
        Assert.Equal(new[] { "Raft", "Sailboat" }, MarkerProfile.Groups["travel"]);
        var registry = new SettingRegistry();
        new AtlasSettingsProvider().Register(registry);
        Assert.DoesNotContain(registry.Descriptors, field => field.Id.StartsWith("Custom"));
    }

    [Fact]
    public void EveryMarkerHasAnIconAndLocalizedHelp()
    {
        var root = Path.Combine(AppContext.BaseDirectory, "assets", "seraphatlas");
        var icons = Directory.GetFiles(Path.Combine(root, "textures", "icons", "worldmap"), "*.svg",
            SearchOption.AllDirectories).Select(Path.GetFileNameWithoutExtension).ToHashSet();
        icons.UnionWith(["berries", "grain", "bee", "apple", "trader", "star1", "star2", "home"]);
        Assert.All(MarkerProfile.GroupOf.Keys, key => Assert.Contains(MarkerProfile.DefaultIcon(key), icons));
        var registry = new SettingRegistry();
        new AtlasSettingsProvider().Register(registry);
        foreach (string language in new[] { "en", "es-419", "es-es", "ru" })
        {
            var lang = JObject.Parse(File.ReadAllText(Path.Combine(root, "lang", language + ".json")));
            foreach (string key in registry.Descriptors.SelectMany(d => new[] { d.LabelKey, d.HelpKey })
                .Concat(registry.Sections.Select(s => s.LabelKey)).Concat(registry.SubTabs.Select(s => s.LabelKey))
                .Concat(registry.Descriptors.Select(d => d.AutomaticText).Where(t => t.StartsWith("config-")))
                .Append("fire-clay").Distinct())
                Assert.True(!string.IsNullOrWhiteSpace(lang[key]?.ToString()), $"{language}: {key}");
        }
    }

    private sealed class Host(SettingProviderBridge bridge)
    {
        public string GetProviderSchemaJson() => bridge.GetSchemaJson();
        public string GetSettingGridJson(string id) => bridge.GetSettingGridJson(id);
        public string TryNormalizeDescriptorJson(string id, string? raw, bool hasToken) =>
            bridge.TryNormalizeDescriptorJson(id, raw, hasToken);
    }

    [Fact]
    public void ProfileCardsShareLazyGridAcrossAssemblyBridge()
    {
        int reads = 0;
        var provider = new AtlasSettingsProvider(() => { reads++; return ["circle", "wng_circle", "home", "atlaspeat", "external"]; });
        var bridge = new SettingProviderBridge(provider);
        var schema = new SettingRegistry();
        new RemoteProviderAdapter(new Host(bridge), bridge.GetMetadataJson()).Register(schema);
        Assert.Equal(0, reads);
        var peat = schema.Descriptors.Where(d => d.SectionId == "Peat").ToList();
        Assert.Equal("config-Peat", peat.Single(d => d.Id == "PeatName").AutomaticText);
        Assert.Equal("#BF9C86", peat.Single(d => d.Id == "PeatColor").AutomaticText);
        Assert.Equal("depositsStyleColor", peat.Single(d => d.Id == "PeatColor").OverrideId);
        Assert.Equal("config-variant", schema.Descriptors.Single(d => d.Id == "ClayName").AutomaticText);
        var rows = SettingCard.Rows(peat, 650);
        Assert.Equal(new[] { "PeatEnabled PeatPin", "PeatName PeatIcon", "PeatColor PeatRadius" },
            rows.Select(r => string.Join(" ", r.Select(d => d.Id))));
        Assert.Equal(6, SettingCard.Rows(peat, 320).Count);
        Assert.Equal(MarkerProfile.GroupOf.Count + MarkerProfile.Groups.Count,
            schema.Descriptors.Count(d => d.Grid != null));
        Assert.All(schema.Descriptors, d => Assert.False(string.IsNullOrWhiteSpace(d.HelpKey)));
        var choices = peat.Single(d => d.Id == "PeatIcon").Grid!();
        Assert.Equal(1, reads);
        Assert.Equal(4, choices.Length);
        Assert.Contains(choices, c => c.Value == "atlaspeat" && c.Icon == "wpAtlaspeat");
        Assert.Contains(choices, c => c.Value == "external");
        Assert.DoesNotContain(choices, c => c.Value == "wng_circle");
    }

    [Fact]
    public void CardCanMixFullWidthAndSharedRowsWithoutMergingOtherSections()
    {
        var schema = new SettingRegistry();
        new AtlasSettingsProvider().Register(schema);
        var plain = schema.Descriptors.Where(d => d.SectionId == "style").ToList();
        var profile = schema.Descriptors.Where(d => d.SectionId == "Peat").ToList();
        var rows = SettingCard.Rows([plain[0], plain[1], .. profile, plain[2]], 650);
        Assert.Equal(new[] { 1, 1, 2, 2, 2, 1 }, rows.Select(r => r.Count));
        Assert.Empty(profile.Single(d => d.Grid != null).Grid!());
    }

    [Fact]
    public void GridDialogReservesOnlyVisibleRowsAndIgnoresEmptyCells()
    {
        var full = new GridLayout(24);
        var last = new GridLayout(3);
        Assert.Equal(2 * GridLayout.Stride, full.Height - last.Height);
        Assert.Equal(last.Height, new GridLayout(0).Height);
        Assert.Equal(2, last.CellAt(112, 72));
        Assert.Equal(-1, last.CellAt(170, 72));
        Assert.Equal(-1, last.CellAt(0, 30));
        Assert.Equal(23, full.CellAt(359, full.Height - 5));
        Assert.Equal(-1, full.CellAt(360, full.Height - 5));
    }

    [Fact]
    public void GridKeepsManualValueAndSearchesAcrossGroups()
    {
        var entries = Enumerable.Range(0, 50).Select(i => new SettingGridChoice($"code{i}", $"icon{i}", "tools"))
            .Append(new("mod:unknown", "gem", "items", "Ruby")).ToArray();
        var grid = new SettingGrid([.. entries, entries[0]], "code49");
        Assert.Equal(2, grid.Page);
        Assert.Equal(2, grid.Visible.Length);
        grid.Move(1);
        Assert.Equal(0, grid.Page);
        grid.Search(" RUBY ");
        Assert.Equal("mod:unknown", Assert.Single(grid.Visible).Value);
        grid.Selected = "missing:original";
        grid.Search("absent");
        Assert.Empty(grid.Visible);
        grid.Show("tools");
        Assert.Equal(24, grid.Visible.Length);
        Assert.Equal("missing:original", grid.Selected);
        Assert.Empty(new SettingGrid([], "*").Visible);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SurveyPreferencesSurviveClientRestart(bool singlePlayer)
    {
        var storage = new InMemorySettingsStorage();
        SettingsWorkspace Reopen()
        {
            var manager = new SettingManager(storage);
            Assert.True(manager.RegisterProvider(new AtlasSettingsProvider(), out _));
            return manager.OpenClient(AtlasSettingsProvider.Id, "world", singlePlayer);
        }
        var schema = new SettingRegistry();
        new AtlasSettingsProvider().Register(schema);
        AtlasClientConfig Read()
        {
            var config = new AtlasClientConfig();
            SettingConfigMapper.Apply(Reopen().ExportEffectiveJson(), schema, config, SettingAuthority.Client);
            return config;
        }
        Assert.False(Read().ShowSurveyChunks);
        Assert.Equal(30, Read().SurveyChunkOpacity);
        var draft = Reopen().CreateDraft();
        Assert.True(draft.SetValue("ShowSurveyChunks", SettingRawValue.From(true)));
        Assert.True(draft.SetValue("SurveyChunkOpacity", SettingRawValue.From(65)));
        Assert.True(draft.Save().Success);
        Assert.True(Read().ShowSurveyChunks);
        Assert.Equal(65, Read().SurveyChunkOpacity);
        draft = Reopen().CreateDraft();
        Assert.True(draft.SetValue("ShowSurveyChunks", SettingRawValue.From(false)));
        Assert.True(draft.Save().Success);
        Assert.False(Read().ShowSurveyChunks);
        Assert.Equal(65, Read().SurveyChunkOpacity);
    }

    [Fact]
    public void RemoteAtlasCanSaveWithoutServerOrWorldWrites()
    {
        var bridge = new SettingProviderBridge(new AtlasSettingsProvider());
        var remote = new RemoteProviderAdapter(new Host(bridge), bridge.GetMetadataJson());
        var storage = new InMemorySettingsStorage();
        var manager = new SettingManager(storage);
        Assert.True(manager.RegisterProvider(remote, out _));
        var workspace = manager.OpenClient(remote.ModId, "world", true);
        Assert.True(workspace.Ready);
        Assert.False(workspace.IsMultiplayer);
        Assert.True(workspace.HasWorldOverrides);
        var draft = workspace.CreateDraft();
        Assert.True(draft.SetValue("EnableDebugLogging", SettingRawValue.From(true)));
        Assert.True(draft.SetValue("AutoMarkers", SettingRawValue.From(true)));
        Assert.True(draft.SetValue("WaypointSize", SettingRawValue.From(125)));
        Assert.True(draft.SetValue("MarkerBorderWidth", SettingRawValue.From(4)));
        Assert.True(draft.SetValue("SurfaceCopperIcon", SettingRawValue.From("atlasvein")));
        Assert.True(draft.SetValue("mineralsStyleColor", SettingRawValue.From("#118833")));
        Assert.True(draft.SetValue("BerriesRadius", SettingRawValue.From(48)));
        var result = draft.Save();
        Assert.True(result.Success);
        Assert.False(result.ServerNeedsCommit);
        Assert.False(workspace.ApplyServerSnapshot(new JObject { ["EnableDebugLogging"] = false }, 1));
        Assert.Null(manager.OpenMultiplayerServer(remote.ModId, "world", true));
        Assert.Null(storage.LoadWorldOverride("world", remote.ModId));
        var saved = manager.OpenSingleplayer(remote.ModId, "world")!;
        Assert.True(saved.GetValue("AutoMarkers").Token!.Value<bool>());
        Assert.Equal(125, saved.GetValue("WaypointSize").Token!.Value<int>());
        Assert.Equal(4, saved.GetValue("MarkerBorderWidth").Token!.Value<int>());
        var schema = new SettingRegistry();
        new AtlasSettingsProvider().Register(schema);
        var config = new AtlasClientConfig();
        SettingConfigMapper.Apply(saved.ExportEffectiveJson(), schema, config, SettingAuthority.Client);
        Assert.Equal("atlasvein", config.Profiles["SurfaceCopper"].Icon);
        Assert.Equal("#118833", config.Profiles["minerals"].Color);
        Assert.Equal(48, config.Profiles["Berries"].Radius);
        Assert.Equal("copper", config.Profiles["DeepCopper"].Icon);
        Assert.False(manager.OpenSingleplayer(remote.ModId, "other")!.GetValue("EnableDebugLogging").Token!.Value<bool>());
        Assert.True(saved.CreateDraft().PromoteToGlobal("EnableDebugLogging"));
        Assert.True(manager.OpenSingleplayer(remote.ModId, "other")!.GetValue("EnableDebugLogging").Token!.Value<bool>());
        var mp = manager.OpenClient(remote.ModId, "world", false);
        Assert.False(mp.HasWorldOverrides);
        Assert.False(mp.GetValue("EnableDebugLogging").Token!.Value<bool>());
        Assert.False(mp.GetValue("AutoMarkers").Token!.Value<bool>());
        Assert.True(saved.ResetWorldOverridesForMod());
        Assert.False(manager.OpenSingleplayer(remote.ModId, "world")!.GetValue("AutoMarkers").Token!.Value<bool>());
    }

    [Fact]
    public void DebugIsClientOnlyAndTracksSettingsUnlessDevelopmentIsForced()
    {
        var schema = new SettingRegistry();
        new AtlasSettingsProvider().Register(schema);
        Assert.All(schema.Descriptors, descriptor => Assert.Equal(SettingAuthority.Client, descriptor.Authority));
        var config = new AtlasClientConfig();
        var debug = new ModDebug("Atlas", () => config.EnableDebugLogging, _ => { }, _ => { });
        Assert.False(debug.Enabled);
        SettingConfigMapper.Apply(new JObject { ["EnableDebugLogging"] = true }, schema, config, SettingAuthority.Client);
        Assert.True(debug.Enabled);
        SettingConfigMapper.Apply(new JObject { ["EnableDebugLogging"] = false }, schema, config, SettingAuthority.Client);
        Assert.False(debug.Enabled);
        Assert.True(new ModDebug("Atlas", () => config.EnableDebugLogging, _ => { }, _ => { }, "1").Enabled);
    }
}
