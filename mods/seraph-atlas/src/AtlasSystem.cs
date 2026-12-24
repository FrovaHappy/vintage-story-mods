using Modules.Setting;
using Modules.Utils;
using Modules.Utils.Compatibility;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.Client.NoObf;
using Vintagestory.GameContent;

namespace SeraphAtlas;

public sealed class AtlasSystem : ModSystem
{
    private ICoreClientAPI? client;
    private WorldMapManager? manager;
    private AtlasStore? staged;
    internal string TranslocatorPath { get; private set; } = null!;
    private GuiDialogConfirm? prompt;
    private long? callback;
    private readonly SettingModuleRuntime settings = new();
    private readonly AtlasClientConfig config = new();
    internal AtlasClientConfig Config => config;
    internal ModDebug Diagnostics { get; private set; } = null!;

    public override void Start(ICoreAPI api)
    {
        LegacyModGuard.WarnIfLegacySeraphUiInstalled(api, "SeraphAtlas");
        Diagnostics = ModDebug.Create(api.Logger, "SeraphAtlas", () => config.EnableDebugLogging);
        settings.Start(api, AtlasSettingsProvider.Id, Mod.Info.Version);
        settings.RegisterProvider(new AtlasSettingsProvider(() =>
            client?.ModLoader.GetModSystem<WorldMapManager>()?.MapLayers.OfType<WaypointMapLayer>()
                .FirstOrDefault()?.WaypointIcons.Keys.ToArray() ?? []));
        SettingsEvents.Committed += OnCommitted;
    }

    private void OnCommitted(SettingCommittedEventArgs args)
    {
        if (args.ModId == AtlasSettingsProvider.Id && args.Authority == SettingAuthority.Client)
            ApplyConfig(args.EffectiveJson);
    }

    internal void SaveSurvey(bool chunks, int opacity)
    {
        if (config.ShowSurveyChunks == chunks && config.SurveyChunkOpacity == opacity) return;
        var changes = new List<(string, SettingRawValue)>(2);
        if (config.ShowSurveyChunks != chunks)
            changes.Add((nameof(config.ShowSurveyChunks), SettingRawValue.From(chunks)));
        if (config.SurveyChunkOpacity != opacity)
            changes.Add((nameof(config.SurveyChunkOpacity), SettingRawValue.From(opacity)));
        var result = settings.SetValuesAndSave(AtlasSettingsProvider.Id, changes.ToArray());
        if (!result.Success) client?.Logger.Warning("[SeraphAtlas] Could not save survey preferences: {0}", result.Error);
    }

    private void LoadConfig()
    {
        if (settings.ExportEffectiveJson(AtlasSettingsProvider.Id) is { } json) ApplyConfig(json);
    }

    private void ApplyConfig(Newtonsoft.Json.Linq.JObject json)
    {
        SettingConfigMapper.Apply(json, settings.Manager.GetSchema(AtlasSettingsProvider.Id)!, config, SettingAuthority.Client);
        Diagnostics.Log("Settings", "Client diagnostics configured: {0}.", config.EnableDebugLogging);
    }

    // Subscribe before WorldMapManager; inspect the registry only on LevelFinalize.
    public override double ExecuteOrder() => 0.05;

    public override void StartClientSide(ICoreClientAPI api)
    {
        client = api;
        settings.StartClientSide(api);
        api.Event.LevelFinalize += LoadConfig;
#if DEBUG
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("SERAPH_ATLAS_TEST_KEY")) &&
            string.IsNullOrEmpty(Environment.GetEnvironmentVariable("SERAPH_ATLAS_MP")) &&
            string.IsNullOrEmpty(Environment.GetEnvironmentVariable("SERAPH_ATLAS_SP")))
        {
            api.Logger.Notification("[SeraphAtlas] Loaded without a diagnostic profile; terrain inactive.");
            return;
        }
        api.Logger.Notification("[SeraphAtlas] Diagnostic profile loaded; waiting for LevelFinalize.");
        api.Event.LevelFinalize += Prepare;
#endif
    }

    internal static bool MatchesServer(string? profile, string? host, int port) =>
        profile == "127.0.0.1:42421" && host == "127.0.0.1" && port == 42421;

    internal static bool Allowed(ICoreClientAPI api, WorldMapManager maps) =>
        maps.mapAllowedClient() &&
        (api.World.Config.GetAsBool("colorAccurateWorldmap") ||
         api.World.Player.Privileges.Contains("colorAccurateWorldmap"));

    private static bool MatchesProfile(string data, string? expected) =>
        !string.IsNullOrWhiteSpace(expected) && Path.IsPathFullyQualified(expected) &&
        Path.GetFileName(Path.TrimEndingDirectorySeparator(expected)) is ("vanilla-sp" or "mods-sp") &&
        Path.TrimEndingDirectorySeparator(Path.GetFullPath(data)) ==
            Path.TrimEndingDirectorySeparator(Path.GetFullPath(expected));

    internal static bool IsSandbox(string data, string? expected, string world) =>
        MatchesProfile(data, expected) && !File.Exists(Path.Combine(data, "Maps", world + ".db"));

    private void Prepare()
    {
        var api = client!;
        try
        {
            manager = api.ModLoader.GetModSystem<WorldMapManager>();
            if (manager == null || manager.MapLayers.Count != 0)
            {
                api.Logger.Warning("[SeraphAtlas] Inactive: map manager unavailable or layers already initialized.");
                return;
            }
            if (!Allowed(api, manager))
            {
                api.Logger.Warning("[SeraphAtlas] Inactive: requires allowMap and colorAccurateWorldmap.");
                return;
            }
            bool multiplayer = !api.IsSinglePlayer;
            string? server = Environment.GetEnvironmentVariable("SERAPH_ATLAS_MP");
            if (multiplayer && (api.World is not ClientMain { Connectdata: { } connection } ||
                !MatchesServer(server, connection.Host, connection.Port)))
            {
                api.Logger.Warning("[SeraphAtlas] Inactive: multiplayer connection outside the local test profile.");
                return;
            }
            string world = api.World.SavegameIdentifier;
            if (multiplayer && !Guid.TryParseExact(world, "D", out _))
                throw new InvalidDataException("Missing or invalid multiplayer world identifier.");
            var id = new AtlasIdentity(multiplayer ? server! : "local", world, api.World.Player.PlayerUID);
            string? selection = Environment.GetEnvironmentVariable("SERAPH_ATLAS_TEST_KEY");
            if (!multiplayer && selection == "identify")
            {
                api.Logger.Notification("[SeraphAtlas] Local test identity: {0}", id.Key);
                return;
            }
            var sandbox = multiplayer ? null : Environment.GetEnvironmentVariable("SERAPH_ATLAS_SP");
            bool profileMatches = multiplayer || (sandbox == null ? selection == id.Key : MatchesProfile(GamePaths.DataPath, sandbox));
            var gate = new AtlasStartup(true, profileMatches, false,
                manager.MapLayerRegistry.GetValueOrDefault("chunks") == typeof(ChunkMapLayer), false);
            if (!gate.VanillaOwnsLayer || !gate.Identified)
            {
                api.Logger.Warning("[SeraphAtlas] Inactive: wrong profile, world key or replaced terrain layer.");
                return;
            }
            string root = Path.Combine(GamePaths.DataPath, "ModData", "SeraphAtlas", multiplayer ? "mp-test" : "test");
            if (Path.GetFileName(world) != world) throw new InvalidDataException("Invalid world identifier.");
            var migration = new AtlasMigration(root, id, Path.Combine(GamePaths.DataPath, "Maps", world + ".db"));
            if (migration.HasReturned) return;
            if (multiplayer || (sandbox != null && (migration.HasState || !IsSandbox(GamePaths.DataPath, sandbox, world))))
            {
                if (File.Exists(Path.Combine(root, id.Key + ".db")))
                    throw new InvalidDataException("Independent Atlas map already exists.");
                staged = migration.Open();
                if (migration.HasReturned)
                {
                    callback = api.Event.RegisterCallback(_ => api.ShowChatMessage(Lang.Get("seraphatlas:returned")), 1500);
                    return;
                }
                if (staged == null)
                {
                    api.Logger.Notification("[SeraphAtlas] Existing vanilla terrain; requesting migration consent.");
                    callback = api.Event.RegisterCallback(_ => OfferMigration(api, migration), 1500);
                    return;
                }
                if (migration.ReturnError is { } failure)
                {
                    api.Logger.Warning("[SeraphAtlas] Return deferred: {0}", failure.Message);
                    callback = api.Event.RegisterCallback(_ => api.ShowChatMessage(Lang.Get("seraphatlas:return-deferred")), 1500);
                }
                else api.Logger.Notification("[SeraphAtlas] Verified migration and backup.");
                if (!multiplayer) SelectTrialFormat(root, id);
            }
            else staged = new AtlasStore(root, id);
            Diagnostics.Log("Storage", "Opened {0} terrain.", staged.Format);
            TranslocatorPath = Path.Combine(root, id.Key + ".translocators");
            if ((gate with { Consented = true, StorageVerified = staged != null }).CanReplace)
            {
                if (sandbox != null && migration.HasState)
                    api.ChatCommands.Create("atlasreturn")
                        .WithDescription(Lang.Get("seraphatlas:return-help"))
                        .HandleWith(_ => OfferReturn(api, migration));
                manager.MapLayerRegistry["chunks"] = typeof(AtlasTerrainLayer);
            }
        }
        catch (Exception error)
        {
            api.Logger.Warning("[SeraphAtlas] Keeping default map ({0}): {1}", error.GetType().Name, error.Message);
            callback = api.Event.RegisterCallback(_ => api.ShowChatMessage(Lang.Get("seraphatlas:failed")), 1500);
        }
    }

    private void SelectTrialFormat(string root, AtlasIdentity id)
    {
        foreach (var format in new[] { AtlasFormat.Lz4, AtlasFormat.Png })
        {
            string directory = Path.Combine(root, format.ToString().ToLowerInvariant());
            if (!File.Exists(Path.Combine(directory, id.Key + ".db"))) continue;
            var trial = new AtlasStore(directory, id, format);
            staged!.Dispose();
            staged = trial;
            break;
        }
    }

    private TextCommandResult OfferReturn(ICoreClientAPI api, AtlasMigration migration)
    {
        try
        {
            if (migration.ReturnPending)
                return TextCommandResult.Success(Lang.Get(migration.ReturnError == null
                    ? "seraphatlas:return-pending" : "seraphatlas:return-deferred"));
            if (prompt?.IsOpened() == true) return TextCommandResult.Success();
            prompt?.Dispose();
            string warning = migration.BackupDate is { } date
                ? Lang.Get("seraphatlas:return-confirm", date.ToString("g"))
                : Lang.Get("seraphatlas:return-empty");
            prompt = new GuiDialogConfirm(api, warning, accepted =>
            {
                if (!accepted) return;
                try
                {
                    migration.RequestReturn();
                    api.ShowChatMessage(Lang.Get("seraphatlas:return-pending"));
                }
                catch (Exception error)
                {
                    api.Logger.Warning("[SeraphAtlas] Return request failed: {0}", error.Message);
                    api.ShowChatMessage(Lang.Get("seraphatlas:return-failed"));
                }
            });
            if (prompt.TryOpen()) return TextCommandResult.Success();
        }
        catch (Exception error) { api.Logger.Warning("[SeraphAtlas] Return prompt failed: {0}", error.Message); }
        return TextCommandResult.Error(Lang.Get("seraphatlas:return-failed"));
    }

    private void OfferMigration(ICoreClientAPI api, AtlasMigration migration)
    {
        callback = null;
        try
        {
            prompt = new GuiDialogConfirm(api, Lang.Get("seraphatlas:migrate", migration.EstimateMiB), accepted =>
            {
                if (!accepted) return;
                try
                {
                    migration.Confirm();
                    api.Logger.Notification("[SeraphAtlas] Consent saved for next world entry.");
                    api.ShowChatMessage(Lang.Get("seraphatlas:pending"));
                }
                catch (Exception error) { Report(error); }
            });
            if (!prompt.TryOpen()) api.ShowChatMessage(Lang.Get("seraphatlas:failed"));
        }
        catch (Exception error) { Report(error); }

        void Report(Exception error)
        {
            api.Logger.Warning("[SeraphAtlas] Migration prompt failed: {0}", error.Message);
            api.ShowChatMessage(Lang.Get("seraphatlas:failed"));
        }
    }

    internal AtlasStore Claim() => Interlocked.Exchange(ref staged, null)
        ?? throw new InvalidOperationException("Atlas session unavailable.");

    public override void Dispose()
    {
        SettingsEvents.Committed -= OnCommitted;
        if (client != null) client.Event.LevelFinalize -= LoadConfig;
        settings.Dispose();
        if (client != null) client.Event.LevelFinalize -= Prepare;
        if (callback is long token) client?.Event.UnregisterCallback(token);
        prompt?.TryClose();
        prompt?.Dispose();
        if (manager?.MapLayerRegistry.GetValueOrDefault("chunks") == typeof(AtlasTerrainLayer))
            manager.MapLayerRegistry["chunks"] = typeof(ChunkMapLayer);
        staged?.Dispose();
        base.Dispose();
    }
}
