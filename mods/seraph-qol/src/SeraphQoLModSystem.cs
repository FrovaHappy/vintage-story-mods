using System.Reflection;
using HarmonyLib;
using Modules.Utils;
using Modules.Utils.Compatibility;
using Modules.Utils.Config;
using Newtonsoft.Json.Linq;
using SeraphQoL.Alloy;
using SeraphQoL.Bloomery;
using SeraphQoL.Backpacks;
using SeraphQoL.Client;
using SeraphQoL.Common;
using SeraphQoL.Compass;
using SeraphQoL.Config;
using SeraphQoL.Exploration;
using SeraphQoL.Fauna;
using SeraphQoL.Handbook;
using SeraphQoL.Interaction;
using SeraphQoL.Inventory;
using SeraphQoL.Inventory.ItemEvents;
using SeraphQoL.Loot;
using SeraphQoL.Network;
using SeraphQoL.Patches;
using SeraphQoL.PlayerState;
using SeraphQoL.Policy;
using SeraphQoL.StackSizes;
using SeraphQoL.Visuals;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Config;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.Client.NoObf;
using Vintagestory.GameContent;

namespace SeraphQoL;

/// <summary>
/// ModSystem principal de Seraph QoL. Orquesta ciclo de vida, configuracion dual (.json / ConfigLib),
/// Fauna QoL, red ProtoBuf e interfaz de inventario.
/// </summary>
public sealed class SeraphQoLModSystem : ModSystem
{
    public const string ChannelName = "seraphqol";
    private const string HarmonyId = "seraphmods.seraphqol";
    private const string ClientConfigFile = "seraphqol.json";
    private const string ServerConfigFile = "seraphqol-server.json";

    private Harmony? _harmony;
    private string? _harmonyId;
    private bool _isClient;
    private ICoreServerAPI? _sapi;
    private ICoreClientAPI? _capi;
    private IServerNetworkChannel? _serverChannel;
    private IClientNetworkChannel? _clientChannel;
    private readonly SharedStateRegistry _sharedState = new();
    private readonly NetworkGateway _networkGateway = new();
    private SettingsService? _settingsService;
    private PolicyApplyPipeline? _serverPipeline;
    private PolicyApplyPipeline? _clientPipeline;
    private PolicyStore? _policyStore;

    private readonly FaunaAssetsService _faunaService = new();
    private readonly StackSizeAssetsService _stackSizeService = new();
    private readonly BackpackAssetsService _backpackService = new();
    private readonly PlayerStateRegistry _playerState = new();
    private PlayerStateService? _playerStateService;
    private ServerInventoryExecutor? _inventoryExecutor;
    private ServerAutoLootService? _autoLootService;
    private LootProfileService? _lootProfileService;
    private bool _autoLootBlockedByThirdParty;
    private long _autoLootSuppressedEntityId;
    private bool _beehiveAlertBlockedByThirdParty;
    private BeehiveAlertRenderer? _beehiveAlertRenderer;
    private CompassHudRenderer? _compassRenderer;
    private ProjectileTrackerServer? _projectileTrackerServer;
    private ProjectileTrackerClient? _projectileTrackerClient;
    private HotbarRefillMonitor? _hotbarRefillMonitor;
    private EquipLightClientService? _equipLightService;
    private GroundItemHighlightRenderer? _groundHighlightRenderer;
    private SlotIndicatorRenderer? _slotIndicatorRenderer;
    private AnimalSexIndicatorRenderer? _animalSexRenderer;
    private ResourceParticlesService? _resourceParticlesService;
    private AlloyDepositService? _alloyDepositService;
    private GuiDialogAlloyCalculator? _alloyCalculatorDialog;
    private BloomeryService? _bloomeryService;
    private GuiDialogBloomeryCalculator? _bloomeryDialog;
    private GuiDialogRadialQuickSwap? _radialQuickSwapDialog;
    private InventoryButtonsComposer? _buttonsComposer;
    private GuiDialogRadialToolMode? _radialToolModeDialog;
    private HandbookRecipeService? _handbookRecipeService;
    private ItemEventLedger? _itemEventLedger;
    private PossessionTracker? _possessionTracker;
    private ItemTrackingSystem? _itemTracking;
    private ItemTrackingMonitor? _itemTrackingMonitor;
    private ItemActivityOverlayRenderer? _itemActivityOverlay;
    private GuiDialogItemActivityHistory? _itemActivityHistoryDialog;
    private long _clientTickListenerId;
    private int _clientTickCounter;
    private bool _clientConfigUiDirty;
    private long _lastClientConfigChangeMs;
    private bool _configLibSeeded;
    private bool _seedingConfigLib;
    private bool _applyingConfigLibPreview;
    private long _settingsCommitCallbackId;

    public SeraphQoLClientConfig ClientConfig { get; private set; } = new();
    public SeraphQoLServerConfig ServerConfig { get; private set; } = new();

    public ResourceParticlesOptions BuildResourceParticlesOptions()
    {
        bool enabled = ClientConfig.EnableResourceParticles;
        return new ResourceParticlesOptions(
            Resin: enabled && ClientConfig.HighlightResinParticles,
            TerraPreta: enabled && ClientConfig.HighlightTerraPretaParticles,
            MeteoricIron: enabled && ClientConfig.HighlightMeteoricIronParticles,
            RuinedChest: enabled && ClientConfig.HighlightRuinedChestParticles,
            CrackedVessel: enabled && ClientConfig.HighlightCrackedVesselParticles,
            BonySoil: enabled && ClientConfig.HighlightBonySoilParticles);
    }
    public ISharedStateReader SharedState => _sharedState;
    public PlayerStateRegistry PlayerState => _playerState;

    public FavoritesManager Favorites { get; } = new();
    public LockedSlotsService LockedSlots { get; } = new();
    public HandbookRecipeService? HandbookService => _handbookRecipeService;
    public ItemTrackingSystem? ItemTracking => _itemTracking;
    public bool BeehiveAlertSuppressedByMod => _beehiveAlertBlockedByThirdParty;

    public override void Start(ICoreAPI api)
    {
        _isClient = api.Side == EnumAppSide.Client;
        LegacyModGuard.WarnIfLegacySeraphUiInstalled(api, "SeraphQoL");
        if (_isClient)
        {
            ClientConfig = api.LoadModConfig<SeraphQoLClientConfig>(ClientConfigFile) ?? new SeraphQoLClientConfig();
            ClientConfig.Normalize();
            _clientPipeline = new PolicyApplyPipeline([_stackSizeService, _backpackService]);
            _policyStore = new PolicyStore(_sharedState);
            UpdateCompassLayout();
            SeraphQoLClientPatches.ClientInstance = this;
            SeraphQoLHandbookPatches.ClientInstance = this;
            SeraphQoLCommonPatches.ClientInstance = this;
            SeraphQoLResourceParticlePatches.ClientInstance = this;
        }
        else
        {
            SeraphQoLServerConfig? loadedServerConfig = api.LoadModConfig<SeraphQoLServerConfig>(ServerConfigFile);
            ServerConfig = loadedServerConfig ?? new SeraphQoLServerConfig();
            if (loadedServerConfig == null)
            {
                MigrateLegacyCombinedConfig(api, ServerConfig);
            }
            ServerConfig.Normalize();
            _settingsService = new SettingsService(
                ServerConfig,
                config => api.StoreModConfig(config, ServerConfigFile),
                initialVersion: 1);
            _settingsService.Persist();
            _serverPipeline = new PolicyApplyPipeline([_faunaService, _stackSizeService, _backpackService]);
            _sharedState.Publish(_settingsService.CurrentPolicy);
            _lootProfileService = new LootProfileService();
            SeraphQoLCommonPatches.ServerInstance = this;
        }

        if (_isClient)
        {
            _beehiveAlertBlockedByThirdParty = api.ModLoader.IsModEnabled("buzzwords");
            if (_beehiveAlertBlockedByThirdParty && ClientConfig.EnableBeehiveAlert)
            {
                api.Logger.Warning("[SeraphQoL] Beehive HUD disabled: 'buzzwords' is enabled and already notifies nearby hives.");
            }
        }
        else
        {
            _autoLootBlockedByThirdParty = api.ModLoader.IsModEnabled("autolootreforged");
            _settingsService?.SetAutoLootBlocked(_autoLootBlockedByThirdParty);
            if (_autoLootBlockedByThirdParty && ServerConfig.EnableAutoLoot)
            {
                api.Logger.Warning("[SeraphQoL] AutoLoot disabled: 'autolootreforged' is enabled to avoid double looting.");
            }
            if (_settingsService != null)
            {
                _sharedState.Publish(_settingsService.CurrentPolicy);
            }
        }

        string sideId = _isClient ? $"{HarmonyId}.client" : $"{HarmonyId}.server";
        if (!Harmony.HasAnyPatches(sideId))
        {
            _harmonyId = sideId;
            _harmony = new Harmony(sideId);
            if (!Harmony.HasAnyPatches($"{HarmonyId}.server"))
            {
                _harmony.CreateClassProcessor(typeof(SeraphQoLCommonPatches)).Patch();
                _harmony.CreateClassProcessor(typeof(BloomeryVanillaPatches)).Patch();
            }
            if (_isClient)
            {
                _harmony.CreateClassProcessor(typeof(SeraphQoLClientPatches)).Patch();
                _harmony.CreateClassProcessor(typeof(SeraphQoLHandbookPatches)).Patch();
                _harmony.CreateClassProcessor(typeof(SeraphQoLItemActivityPatches)).Patch();
                _harmony.CreateClassProcessor(typeof(SeraphQoLResourceParticlePatches)).Patch();
                if (ShouldPatchCompassBlockInfoHud(api))
                {
                    _harmony.CreateClassProcessor(typeof(SeraphQoLCompassPatches)).Patch();
                }
            }
        }
    }

    public override void AssetsFinalize(ICoreAPI api)
    {
        if (api is ICoreServerAPI sapi)
        {
            _serverPipeline?.Apply(sapi, _sharedState.Policy, PolicyOwnership.Server);
            _lootProfileService?.ApplyToEntityTypes(sapi, ServerConfig);
        }
        else if (api is ICoreClientAPI capi)
        {
            _resourceParticlesService?.ApplyConfiguredParticles();
            _clientPipeline?.Apply(capi, _sharedState.Policy, PolicyOwnershipResolver.Resolve(capi));
        }
    }

    public override void StartServerSide(ICoreServerAPI api)
    {
        _sapi = api;
        _playerStateService = new PlayerStateService(LockedSlots);
        _inventoryExecutor = new ServerInventoryExecutor(LockedSlots);
        _autoLootService = new ServerAutoLootService(LockedSlots);

        _serverChannel = _networkGateway.RegisterServer(api)
            .SetMessageHandler<SortInventoryPacket>(OnServerSortInventory)
            .SetMessageHandler<QuickStorePacket>(OnServerQuickStore)
            .SetMessageHandler<StoreNearbyPacket>(OnServerStoreNearby)
            .SetMessageHandler<UpdateFavoritePacket>(OnServerUpdateFavorite)
            .SetMessageHandler<UpdateLockedSlotsPacket>(OnServerUpdateLockedSlots)
            .SetMessageHandler<HotbarRefillPacket>(OnServerHotbarRefill)
            .SetMessageHandler<SwapSlotsPacket>(OnServerSwapSlots)
            .SetMessageHandler<RequestAlloyScanPacket>(OnServerRequestAlloyScan)
            .SetMessageHandler<AlloyDepositPacket>(OnServerAlloyDeposit)
            .SetMessageHandler<RequestBloomeryScanPacket>(OnServerRequestBloomeryScan)
            .SetMessageHandler<BloomeryClosePacket>(OnServerBloomeryClose)
            .SetMessageHandler<BloomeryExtinguishPacket>(OnServerBloomeryExtinguish)
            .SetMessageHandler<RequestHandbookScanPacket>(OnServerRequestHandbookScan)
            .SetMessageHandler<HandbookFillGridPacket>(OnServerHandbookFillGrid)
            .SetMessageHandler<SettingsCommitRequest>(OnServerSettingsCommitRequest);

        if (_settingsService != null)
        {
            _settingsService.PolicyChanged += OnServerPolicyChanged;
        }

        _projectileTrackerServer = new ProjectileTrackerServer(api, _serverChannel, () => _sharedState.Policy.Inventory);
        _projectileTrackerServer.Start();

        api.Event.SaveGameLoaded += () =>
        {
            if (_settingsService == null) return;
            _settingsService.ResetDraft();
            _sharedState.Publish(_settingsService.CurrentPolicy);
        };
        api.Event.PlayerJoin += OnServerPlayerJoin;
        api.Event.PlayerNowPlaying += OnServerPlayerNowPlaying;
        api.Event.PlayerDisconnect += player =>
        {
            _inventoryExecutor?.HandleBloomeryDisconnect(player);
            _playerStateService?.ClearPlayer(player.PlayerUID);
            _networkGateway.Throttle.ClearPlayer(player.PlayerUID);
            _backpackService.ClearPendingDrops(player.PlayerUID);
        };
        api.Event.GameWorldSave += () =>
        {
            if (_inventoryExecutor == null) return;
            foreach ((IServerPlayer player, BlockPos pos) in _inventoryExecutor.HandleBloomerySaveAll())
            {
                _serverChannel?.SendPacket(new BloomeryClosePacket { Pos = pos }, player);
            }
        };
        api.Event.OnEntitySpawn += entity => _faunaService.AdjustSpawnedEntity(entity, _sharedState.Policy.Fauna);

        TrySeedConfigLib(api);
        RegisterServerConfigLib(api);
    }

    public override void StartClientSide(ICoreClientAPI api)
    {
        _capi = api;
        _buttonsComposer = new InventoryButtonsComposer(api, this);
        _radialToolModeDialog = new GuiDialogRadialToolMode(api, this);
        _hotbarRefillMonitor = new HotbarRefillMonitor(api, this);
        _equipLightService = new EquipLightClientService(api, this);
        _projectileTrackerClient = new ProjectileTrackerClient(api, this);
        _slotIndicatorRenderer = new SlotIndicatorRenderer(api, this);
        _alloyDepositService = new AlloyDepositService(api, this);
        _alloyCalculatorDialog = new GuiDialogAlloyCalculator(api, this, _alloyDepositService);
        _bloomeryService = new BloomeryService(api, this);
        _bloomeryDialog = new GuiDialogBloomeryCalculator(api, _bloomeryService);
        _radialQuickSwapDialog = new GuiDialogRadialQuickSwap(api, this);
        _resourceParticlesService = new ResourceParticlesService(api, this);
        _handbookRecipeService = new HandbookRecipeService(api, this);

        _groundHighlightRenderer = new GroundItemHighlightRenderer(api, this);
        api.Event.RegisterRenderer(_groundHighlightRenderer, EnumRenderStage.Ortho, "seraphqol-ground-highlight");

        _animalSexRenderer = new AnimalSexIndicatorRenderer(api, this);
        api.Event.RegisterRenderer(_animalSexRenderer, EnumRenderStage.Opaque, "seraphqol-animal-sex");

        _itemEventLedger = new ItemEventLedger(ClientConfig.ItemActivityHistoryCapacity);
        _possessionTracker = new PossessionTracker();
        _itemTracking = new ItemTrackingSystem(_itemEventLedger, _possessionTracker);
        _itemTrackingMonitor = new ItemTrackingMonitor(api, ClientConfig, _itemTracking);
        _itemTracking.NotificationNameResolver = _itemTrackingMonitor.ResolveDisplayName;
        _itemActivityOverlay = new ItemActivityOverlayRenderer(api, ClientConfig, _itemTracking);
        api.Event.RegisterRenderer(_itemActivityOverlay, EnumRenderStage.Ortho, "seraphqol-item-activity-overlay");
        var historyProjection = new ItemHistoryProjection(
            _itemEventLedger, _possessionTracker, _itemTrackingMonitor.ResolveDisplayName);
        _itemActivityHistoryDialog = new GuiDialogItemActivityHistory(
            api, ClientConfig, _itemTracking, historyProjection, () => _itemTrackingMonitor!.CurrentTotals());

        _beehiveAlertRenderer = new BeehiveAlertRenderer(api, this);
        api.Event.RegisterRenderer(_beehiveAlertRenderer, EnumRenderStage.Ortho, "seraphqol-beehive-alert");

        _compassRenderer = new CompassHudRenderer(api, this);
        api.Event.RegisterRenderer(_compassRenderer, EnumRenderStage.Ortho, "seraphqol-compass");

        bool devMode = string.Equals(
            Environment.GetEnvironmentVariable("SERAPHQOL_DEV_MODE"),
            "1",
            StringComparison.Ordinal);
        ModDebug.InitializeClient(
            api,
            "SeraphQoL",
            ClientConfig.EnableDebugLogging || devMode,
            echoToChat: !devMode);
        if (devMode)
        {
            api.Logger.Notification("[SeraphQoL:Dev] Development diagnostics enabled; debug output is written to the client log, not chat.");
        }

        _clientChannel = _networkGateway.RegisterClient(api)
            .SetMessageHandler<ServerPolicySyncPacket>(OnClientServerPolicySync)
            .SetMessageHandler<PlayerStateSyncPacket>(OnClientPlayerStateSync)
            .SetMessageHandler<ServerSettingsPreviewPacket>(OnClientServerSettingsPreview)
            .SetMessageHandler<RemeshContainersPacket>(OnClientRemeshContainers)
            .SetMessageHandler<ProjectileWaypointPacket>(OnClientProjectileWaypoint)
            .SetMessageHandler<AlloyScanResultPacket>(OnClientAlloyScanResult)
            .SetMessageHandler<AlloyDepositResultPacket>(OnClientAlloyDepositResult)
            .SetMessageHandler<BloomeryScanResultPacket>(OnClientBloomeryScanResult)
            .SetMessageHandler<BloomeryClosePacket>(OnClientBloomeryClose)
            .SetMessageHandler<HandbookScanResultPacket>(OnClientHandbookScanResult)
            .SetMessageHandler<HandbookFillResultPacket>(OnClientHandbookFillResult)
            .SetMessageHandler<AutoLootCompletedPacket>(OnClientAutoLootCompleted);
        _sharedState.PolicyChanged += OnClientPolicyChanged;

        api.Event.LevelFinalize += () =>
        {
            _animalSexRenderer?.Initialize();
            _resourceParticlesService?.ApplyConfiguredParticles();
        };
        api.Event.PlayerEntitySpawn += _ =>
        {
            _hotbarRefillMonitor?.Reset();
            if (ClientConfig.ItemActivityNotifierEnabled)
            {
                _itemTrackingMonitor?.Initialize();
            }
        };
        api.Event.LeaveWorld += () =>
        {
            _hotbarRefillMonitor?.Reset();
            _radialToolModeDialog?.TryClose();
            _radialQuickSwapDialog?.TryClose();
            _alloyCalculatorDialog?.TryClose();
            _alloyDepositService?.ClearScanCache();
            _bloomeryDialog?.TryClose();
            _bloomeryService?.Reset();
            _handbookRecipeService?.ClearScanCache();
            _slotIndicatorRenderer?.ClearCache();
            _animalSexRenderer?.Reset();
            _groundHighlightRenderer?.Reset();
            _projectileTrackerClient?.ClearAll();
            _itemTrackingMonitor?.Reset();
            _itemActivityOverlay?.Reset();
            _itemTracking?.ClearHistory();
            _itemActivityHistoryDialog?.Reset();
            _itemActivityHistoryDialog?.TryClose();
            _beehiveAlertRenderer?.Reset();
            _compassRenderer?.Reset();
            _sharedState.Reset();
            _playerState.Reset();
            _autoLootSuppressedEntityId = 0;
        };

        _clientTickListenerId = api.Event.RegisterGameTickListener(_ =>
        {
            _hotbarRefillMonitor?.Tick();
            _itemTrackingMonitor?.Tick();
            OnClientConfigDebounceTick();
            if (++_clientTickCounter >= 20)
            {
                _clientTickCounter = 0;
                _projectileTrackerClient?.TickPruneExpired();
            }
        }, 50);

        RegisterHotkeys(api);
        RegisterConfigLib(api);
    }

    public void SaveClientConfig()
    {
        if (_capi == null) return;
        _capi.StoreModConfig(ClientConfig, ClientConfigFile);
    }

    public void SaveServerConfig()
    {
        _settingsService?.Persist();
    }

    public void CycleSortOrderFromClient(int step)
    {
        ClientConfig.CycleSortOrder(step);
        SaveClientConfig();
        RefreshSortButtonTooltips();
    }

    public void SetStackPerishablesFromClient(bool value)
    {
        ClientConfig.StackPerishables = value;
        SaveClientConfig();
    }

    public void RequestSortFromClient(string inventoryId)
    {
        if (!_sharedState.Policy.Inventory.Enabled || string.IsNullOrWhiteSpace(inventoryId)) return;

        _clientChannel?.SendPacket(new SortInventoryPacket
        {
            InventoryId = inventoryId,
            SortOrder = (int)ClientConfig.SortOrder,
            SortHotbarWithBackpack = ClientConfig.SortHotbarWithBackpack,
            StackPerishables = ClientConfig.StackPerishables,
            SkipFavoritesWhenSorting = ClientConfig.SkipFavoritesWhenSorting
        });
    }

    public void RequestQuickStoreFromClient(string inventoryId)
    {
        if (!_sharedState.Policy.Inventory.Enabled || string.IsNullOrWhiteSpace(inventoryId)) return;

        _clientChannel?.SendPacket(new QuickStorePacket
        {
            InventoryId = inventoryId,
            StackPerishables = ClientConfig.StackPerishables,
            IncludeHotbar = ClientConfig.SortHotbarWithBackpack
        });
    }

    public void RequestStoreNearbyFromClient()
    {
        if (!_sharedState.Policy.Inventory.Enabled || !_sharedState.Policy.Inventory.StoreNearbyEnabled) return;

        _clientChannel?.SendPacket(new StoreNearbyPacket
        {
            StackPerishables = ClientConfig.StackPerishables,
            IncludeHotbar = ClientConfig.SortHotbarWithBackpack
        });
    }

    public void SendHotbarRefillPacket(HotbarRefillPacket packet)
    {
        if (!_sharedState.Policy.Inventory.AllowHotbarRefill) return;
        _clientChannel?.SendPacket(packet);
    }

    public void SendSwapSlotsPacket(SwapSlotsPacket packet)
    {
        _clientChannel?.SendPacket(packet);
    }

    public void RequestAlloyScanFromClient(BlockPos firepitPos, int radius)
    {
        if (firepitPos == null) return;
        _clientChannel?.SendPacket(new RequestAlloyScanPacket
        {
            FirepitPos = firepitPos.Copy(),
            SearchRadius = Math.Clamp(radius, SeraphQoLClientConfig.MinAlloySearchRadius, SeraphQoLClientConfig.MaxAlloySearchRadius)
        });
    }

    public void SendAlloyDepositPacket(AlloyDepositPacket packet)
    {
        _clientChannel?.SendPacket(packet);
    }

    public void RequestBloomeryScanFromClient(BlockPos pos)
    {
        if (pos == null) return;
        _clientChannel?.SendPacket(new RequestBloomeryScanPacket
        {
            Pos = pos.Copy()
        });
    }

    public void SendBloomeryClosePacket(BloomeryClosePacket packet)
    {
        _clientChannel?.SendPacket(packet);
    }

    public void SendBloomeryExtinguishPacket(BloomeryExtinguishPacket packet)
    {
        _clientChannel?.SendPacket(packet);
    }

    public void RequestHandbookScanFromClient(int radius)
    {
        _clientChannel?.SendPacket(new RequestHandbookScanPacket
        {
            SearchRadius = Math.Clamp(radius, SeraphQoLClientConfig.MinHandbookSearchRadius, SeraphQoLClientConfig.MaxHandbookSearchRadius)
        });
    }

    public void SendHandbookFillGridFromClient(HandbookFillGridPacket packet)
    {
        _clientChannel?.SendPacket(packet);
    }

    public bool TryToggleRadialToolModeMenu(out bool handledResult)
    {
        handledResult = false;
        if (!ClientConfig.EnableRadialToolModeMenu || _radialToolModeDialog == null || _capi?.World?.Player == null)
        {
            return false;
        }

        if (_radialToolModeDialog.IsOpened())
        {
            _radialToolModeDialog.TryClose();
            handledResult = true;
            return true;
        }

        ItemSlot? activeSlot = _capi.World.Player.InventoryManager?.ActiveHotbarSlot;
        BlockSelection? blockSel = _capi.World.Player.CurrentBlockSelection;
        SkillItem[]? modes = activeSlot?.Itemstack?.Collectible?.GetToolModes(activeSlot, _capi.World.Player, blockSel);
        if (modes == null || modes.Length == 0 || activeSlot == null)
        {
            handledResult = false;
            return true;
        }

        _radialToolModeDialog.OpenForTool(activeSlot, blockSel, modes);
        handledResult = true;
        return true;
    }

    public void OnSurvivalInventoryComposed(GuiComposer composer)
    {
        IPlayer? player = _capi?.World?.Player;
        IInventory? backpack = player?.InventoryManager.GetOwnInventory(GlobalConstants.backpackInvClassName);
        if (backpack == null) return;

        _buttonsComposer?.ComposePlayerInventoryButtons(composer, backpack);
    }

    public void OnContainerOpened(GuiComposer composer, IInventory? containerInventory)
    {
        if (containerInventory == null) return;
        _buttonsComposer?.ComposeContainerButtons(composer, containerInventory);
    }

    public void OnInventoryDialogClosed()
    {
        Favorites.IsFavoriteModeActive = false;
        LockedSlots.IsLockModeActive = false;
    }

    public void OnRenderSlotItemBefore(IRenderAPI render, ItemSlot slot, double posX, double posY, float size)
    {
        _slotIndicatorRenderer?.RenderBeforeItem(render, slot, posX, posY, size);
    }

    public void OnRenderSlotGrid(GuiElementItemSlotGridBase grid, IInventory inventory)
    {
        if (_buttonsComposer == null || _capi?.World?.Player == null) return;

        IPlayer player = _capi.World.Player;
        ItemStack? hoveredStack = player.InventoryManager.CurrentHoveredSlot?.Itemstack
            ?? player.InventoryManager.MouseItemSlot?.Itemstack;
        string? hoveredCode = hoveredStack == null ? null : FavoritesManager.GetItemKey(hoveredStack);

        bool isPlayerSlots = SlotProtectionPolicy.IsPlayerBackpack(inventory)
            || SlotProtectionPolicy.IsPlayerHotbar(inventory);
        bool favoriteModeActive = Favorites.IsFavoriteModeActive;
        bool lockModeActive = LockedSlots.IsLockModeActive;
        bool showFavorites = isPlayerSlots && (favoriteModeActive || !ClientConfig.HideFavoritesOverlay);
        bool showLocks = isPlayerSlots && (lockModeActive || !ClientConfig.HideLockedSlotOverlay);
        bool showInactiveHatch = isPlayerSlots && (favoriteModeActive || lockModeActive);
        bool showMatching = ClientConfig.EnableMatchingItemHighlight && !string.IsNullOrWhiteSpace(hoveredCode);

        if (!showFavorites && !showLocks && !showMatching && !showInactiveHatch) return;

        string invClass = inventory.ClassName ?? string.Empty;
        int visualIndex = 0;
        foreach (KeyValuePair<int, ItemSlot> entry in grid.renderedSlots)
        {
            if (visualIndex >= grid.SlotBounds.Length) break;
            ElementBounds slotBounds = grid.SlotBounds[visualIndex++];
            int slotId = entry.Key;
            ItemSlot slot = entry.Value;

            bool isFav = showFavorites
                && !slot.Empty
                && FavoritesManager.GetItemKey(slot.Itemstack) is { Length: > 0 } favoriteCode
                && _playerState.IsFavorite(favoriteCode);
            bool isLocked = showLocks && _playerState.IsSlotLocked(invClass, slotId);

            if (SlotSelectorOverlayPolicy.ShouldDrawInactiveHatch(
                    isPlayerSlots,
                    favoriteModeActive,
                    lockModeActive,
                    isFav,
                    isLocked))
            {
                _buttonsComposer.DrawInactiveSlotHatch(slotBounds);
            }

            if (showMatching && !slot.Empty && slot.Itemstack != null)
            {
                string slotCode = FavoritesManager.GetItemKey(slot.Itemstack);
                if (MatchingItemHighlightPolicy.ShouldHighlightSlot(hoveredCode, slotCode, featureEnabled: true))
                {
                    _buttonsComposer.DrawMatchingHighlight(slotBounds);
                }
            }

            if (!isPlayerSlots) continue;

            if (isFav || isLocked)
            {
                _buttonsComposer.DrawSlotBadge(slotBounds, isFav, isLocked);
            }
        }
    }

    public bool TryHandleSpecialSlotClick(ICoreClientAPI capi, IInventory inventory, int slotIndex)
    {
        if (!SlotProtectionPolicy.IsPlayerBackpack(inventory) && !SlotProtectionPolicy.IsPlayerHotbar(inventory))
        {
            return false;
        }

        if (slotIndex < 0 || slotIndex >= inventory.Count) return false;

        if (Favorites.IsFavoriteModeActive)
        {
            ItemSlot? slot = inventory[slotIndex];
            if (slot != null && !slot.Empty && slot.Itemstack != null)
            {
                FavoritesManager.ToggleFavoriteClient(capi, _playerState, slot.Itemstack);
                capi.Gui.PlaySound("tick");
            }
            return true;
        }

        if (LockedSlots.IsLockModeActive)
        {
            string invClass = inventory.ClassName ?? string.Empty;
            var slotIndices = new HashSet<int>(_playerState.GetLockedSlots(invClass));
            if (!slotIndices.Add(slotIndex))
            {
                slotIndices.Remove(slotIndex);
            }

            _clientChannel?.SendPacket(new UpdateLockedSlotsPacket
            {
                InventoryClass = invClass,
                SlotIndices = slotIndices.Order().ToList()
            });
            capi.Gui.PlaySound("tick");
            return true;
        }

        return false;
    }

    private void OnServerPlayerJoin(IServerPlayer player)
    {
        TrySeedConfigLib(_sapi);
        _playerStateService?.EnsurePlayer(player);
    }

    private void TrySeedConfigLib(ICoreAPI? api)
    {
        if (_configLibSeeded || api == null || _settingsService == null) return;

        _seedingConfigLib = true;
        try
        {
            _configLibSeeded = ConfigLibAdapter.SeedServerSettings(api, _settingsService.Config);
        }
        finally
        {
            _seedingConfigLib = false;
        }
    }

    private void OnServerPlayerNowPlaying(IServerPlayer player)
    {
        if (_sapi != null)
        {
            _backpackService.FlushPendingDrops(_sapi, player);
        }
        _serverChannel?.SendPacket(ServerPolicySyncPacket.FromPolicy(_sharedState.Policy), player);
        SendPlayerStateSnapshot(player);
    }

    public void OnHeldBagGetOrCreateSlots(ItemStack bagStack, int targetSlots, InventoryBase parentInv, IWorldAccessor world)
    {
        _backpackService.HandleHeldBagSlotsSync(bagStack, targetSlots, parentInv, world);
    }

    private void OnServerSortInventory(IServerPlayer player, SortInventoryPacket packet)
    {
        _inventoryExecutor?.HandleSortInventory(player, packet, _sharedState.Policy.Inventory);
    }

    private void OnServerQuickStore(IServerPlayer player, QuickStorePacket packet)
    {
        _inventoryExecutor?.HandleQuickStore(player, packet, _sharedState.Policy.Inventory);
    }

    private void OnServerStoreNearby(IServerPlayer player, StoreNearbyPacket packet)
    {
        if (_inventoryExecutor == null) return;
        if (!_networkGateway.Throttle.TryAcquire(
                player.PlayerUID,
                "store-nearby",
                _sapi?.World.ElapsedMilliseconds ?? 0,
                1000))
        {
            return;
        }

        (int movedStacks, int containerCount, List<BlockPos> remeshPositions) =
            _inventoryExecutor.HandleStoreNearby(player, packet, _sharedState.Policy.Inventory);

        if (remeshPositions.Count > 0)
        {
            _serverChannel?.SendPacket(new RemeshContainersPacket { Positions = remeshPositions }, player);
        }

        player.SendMessage(
            GlobalConstants.GeneralChatGroup,
            SeraphQoLLang.Get("info-store-nearby-result", movedStacks, containerCount),
            EnumChatType.Notification);
    }

    private void OnServerUpdateFavorite(IServerPlayer player, UpdateFavoritePacket packet)
    {
        if (!_networkGateway.Throttle.TryAcquire(
                player.PlayerUID,
                "favorite",
                _sapi?.World.ElapsedMilliseconds ?? 0,
                100))
        {
            return;
        }

        if (_playerStateService?.TrySetFavorite(
                player,
                packet.ItemCode,
                packet.IsFavorite,
                out PlayerStateSnapshot snapshot) == true)
        {
            SendPlayerStateSnapshot(player, snapshot);
        }
    }

    private void OnServerUpdateLockedSlots(IServerPlayer player, UpdateLockedSlotsPacket packet)
    {
        if (!_networkGateway.Throttle.TryAcquire(
                player.PlayerUID,
                "locked-slots:" + packet.InventoryClass,
                _sapi?.World.ElapsedMilliseconds ?? 0,
                100))
        {
            return;
        }

        if (_playerStateService?.TrySetLockedSlots(
                player,
                packet.InventoryClass,
                packet.SlotIndices,
                out PlayerStateSnapshot snapshot) == true)
        {
            SendPlayerStateSnapshot(player, snapshot);
        }
    }

    private void SendPlayerStateSnapshot(IServerPlayer player, PlayerStateSnapshot? snapshot = null)
    {
        PlayerStateSnapshot state = snapshot ?? _playerStateService?.BuildSnapshot(player) ?? PlayerStateSnapshot.Empty;
        _serverChannel?.SendPacket(PlayerStateSyncPacket.FromSnapshot(state), player);
    }

    private void OnServerHotbarRefill(IServerPlayer player, HotbarRefillPacket packet)
    {
        _inventoryExecutor?.HandleHotbarRefill(player, packet, _sharedState.Policy.Inventory);
    }

    private void OnServerSwapSlots(IServerPlayer player, SwapSlotsPacket packet)
    {
        _inventoryExecutor?.HandleSwapSlots(player, packet);
    }

    private void OnServerRequestAlloyScan(IServerPlayer player, RequestAlloyScanPacket packet)
    {
        if (_inventoryExecutor == null) return;
        if (!_networkGateway.Throttle.TryAcquire(
                player.PlayerUID,
                "alloy-scan",
                _sapi?.World.ElapsedMilliseconds ?? 0,
                500))
        {
            return;
        }

        AlloyScanResultPacket result = _inventoryExecutor.HandleAlloyScan(player, packet, _sharedState.Policy.Inventory);
        _serverChannel?.SendPacket(result, player);
    }

    private void OnServerAlloyDeposit(IServerPlayer player, AlloyDepositPacket packet)
    {
        if (_inventoryExecutor == null) return;
        if (!_networkGateway.Throttle.TryAcquire(
                player.PlayerUID,
                "alloy-deposit",
                _sapi?.World.ElapsedMilliseconds ?? 0,
                250))
        {
            return;
        }

        (int movedItems, int movedFuel, List<BlockPos> remeshPositions, AlloyScanResultPacket? nearbyScan) =
            _inventoryExecutor.HandleAlloyDeposit(player, packet, _sharedState.Policy.Inventory);

        if (remeshPositions.Count > 0)
        {
            _serverChannel?.SendPacket(new RemeshContainersPacket { Positions = remeshPositions }, player);
        }

        if (nearbyScan != null)
        {
            _serverChannel?.SendPacket(nearbyScan, player);
        }

        _serverChannel?.SendPacket(new AlloyDepositResultPacket
        {
            FirepitPos = packet.FirepitPos?.Copy() ?? new BlockPos(0),
            MovedItems = movedItems,
            MovedFuel = movedFuel
        }, player);
    }

    private void OnServerRequestHandbookScan(IServerPlayer player, RequestHandbookScanPacket packet)
    {
        if (_inventoryExecutor == null) return;
        if (!_networkGateway.Throttle.TryAcquire(
                player.PlayerUID,
                "handbook-scan",
                _sapi?.World.ElapsedMilliseconds ?? 0,
                500))
        {
            return;
        }

        HandbookScanResultPacket result = _inventoryExecutor.HandleHandbookScan(player, packet, _sharedState.Policy.Inventory);
        _serverChannel?.SendPacket(result, player);
    }

    private void OnServerHandbookFillGrid(IServerPlayer player, HandbookFillGridPacket packet)
    {
        if (_inventoryExecutor == null) return;
        if (!_networkGateway.Throttle.TryAcquire(
                player.PlayerUID,
                "handbook-fill",
                _sapi?.World.ElapsedMilliseconds ?? 0,
                250))
        {
            return;
        }

        (bool success, List<BlockPos> remeshPositions) = _inventoryExecutor.HandleHandbookFillGrid(player, packet, _sharedState.Policy.Inventory);

        if (remeshPositions.Count > 0)
        {
            _serverChannel?.SendPacket(new RemeshContainersPacket { Positions = remeshPositions }, player);
        }

        if (packet.IncludeNearby)
        {
            HandbookScanResultPacket scan = _inventoryExecutor.HandleHandbookScan(
                player,
                new RequestHandbookScanPacket { SearchRadius = packet.SearchRadius },
                _sharedState.Policy.Inventory);
            _serverChannel?.SendPacket(scan, player);
        }

        _serverChannel?.SendPacket(new HandbookFillResultPacket { Success = success }, player);
    }

    private void OnClientServerPolicySync(ServerPolicySyncPacket packet)
    {
        _policyStore?.TryApply(packet);
    }

    private void OnClientPlayerStateSync(PlayerStateSyncPacket packet)
    {
        if (!_playerState.TryApply(packet)) return;
        MigrateLocalLockedSlotsOnce();
    }

    private void MigrateLocalLockedSlotsOnce()
    {
        if (ClientConfig.LockedSlotsMigratedToServer) return;

        ClientConfig.LockedSlotsMigratedToServer = true;
        if (_playerState.State.LockedSlots.Count == 0)
        {
            foreach (KeyValuePair<string, HashSet<int>> entry in ClientConfig.LockedSlots)
            {
                if (!ClientInputLimits.IsSupportedLockInventory(entry.Key) || entry.Value.Count == 0)
                {
                    continue;
                }

                _clientChannel?.SendPacket(new UpdateLockedSlotsPacket
                {
                    InventoryClass = entry.Key,
                    SlotIndices = entry.Value.Order().ToList()
                });
            }
        }

        ClientConfig.LockedSlots.Clear();
        SaveClientConfig();
    }

    private void OnClientRemeshContainers(RemeshContainersPacket packet)
    {
        if (_capi?.World == null) return;
        foreach (BlockPos pos in packet.Positions)
        {
            _capi.World.BlockAccessor.MarkBlockDirty(pos);
        }
    }

    private void OnClientProjectileWaypoint(ProjectileWaypointPacket packet)
    {
        _projectileTrackerClient?.HandlePacket(packet);
    }

    private void OnClientAlloyScanResult(AlloyScanResultPacket packet)
    {
        _alloyDepositService?.ApplyServerScanResult(packet);
        _alloyCalculatorDialog?.RefreshForFirepitPos(packet.FirepitPos);
    }

    private void OnClientAlloyDepositResult(AlloyDepositResultPacket packet)
    {
        _alloyCalculatorDialog?.RefreshForFirepitPos(packet.FirepitPos);
    }

    private void OnServerRequestBloomeryScan(IServerPlayer player, RequestBloomeryScanPacket packet)
    {
        if (_inventoryExecutor == null) return;
        if (!_networkGateway.Throttle.TryAcquire(
                player.PlayerUID,
                "bloomery-scan",
                _sapi?.World.ElapsedMilliseconds ?? 0,
                350))
        {
            return;
        }

        BloomeryScanResultPacket result = _inventoryExecutor.HandleBloomeryScan(player, packet, _sharedState.Policy.Inventory);
        _serverChannel?.SendPacket(result, player);
    }

    private void OnServerBloomeryClose(IServerPlayer player, BloomeryClosePacket packet)
    {
        if (_inventoryExecutor == null) return;
        _inventoryExecutor.HandleBloomeryClose(player, packet, _sharedState.Policy.Inventory);
    }

    private void OnServerBloomeryExtinguish(IServerPlayer player, BloomeryExtinguishPacket packet)
    {
        if (_inventoryExecutor == null) return;
        if (!_networkGateway.Throttle.TryAcquire(
                player.PlayerUID,
                "bloomery-extinguish",
                _sapi?.World.ElapsedMilliseconds ?? 0,
                350))
        {
            return;
        }

        BloomeryScanResultPacket? error = _inventoryExecutor.HandleBloomeryExtinguish(
            player,
            packet,
            _sharedState.Policy.Inventory);
        if (error != null)
        {
            _serverChannel?.SendPacket(error, player);
            return;
        }

        _serverChannel?.SendPacket(new BloomeryClosePacket { Pos = packet.Pos?.Copy() ?? new BlockPos(0) }, player);
    }

    private void OnClientBloomeryScanResult(BloomeryScanResultPacket packet)
    {
        _bloomeryDialog?.OnScanResult(packet);
    }

    private void OnClientBloomeryClose(BloomeryClosePacket packet)
    {
        _bloomeryDialog?.OnServerClose(packet);
    }

    private void OnClientHandbookScanResult(HandbookScanResultPacket packet)
    {
        _handbookRecipeService?.ApplyServerScanResult(packet);
    }

    private void OnClientHandbookFillResult(HandbookFillResultPacket packet)
    {
        _handbookRecipeService?.OnServerFillResult(packet);
    }

    private void OnClientAutoLootCompleted(AutoLootCompletedPacket packet)
    {
        if (packet.Items != null)
        {
            foreach (AutoLootedItemPacket item in packet.Items)
            {
                if (item.Quantity <= 0 || item.ItemId <= 0) continue;

                _itemTrackingMonitor?.RecordModPickup(
                    new ItemKey(
                        item.ItemId.ToString(),
                        item.ItemClass ?? string.Empty,
                        item.Code ?? string.Empty,
                        item.AttributesBase64 ?? string.Empty),
                    item.Quantity);
            }
        }

        if (_autoLootSuppressedEntityId != packet.EntityId) return;
        _autoLootSuppressedEntityId = 0;
        if (packet.HasLeftovers) OpenCreatureContents(packet.EntityId);
    }

    private void OpenCreatureContents(long entityId)
    {
        if (_capi?.World?.Player == null) return;

        Entity? entity = _capi.World.GetEntityById(entityId);
        if (entity?.GetBehavior<EntityBehaviorHarvestable>()?.Inventory is not InventoryGeneric inventory) return;

        var dialog = new GuiDialogCreatureContents(inventory, entity, _capi, "carcasscontents");
        if (!dialog.TryOpen()) return;

        _capi.Network.SendPacketClient(inventory.Open(_capi.World.Player));
    }

    public void OnFirepitGuiOpened(GuiDialogBlockEntityFirepit firepitDialog)
    {
        _alloyCalculatorDialog?.AttachToFirepit(firepitDialog);
    }

    public void OnFirepitGuiClosed(GuiDialogBlockEntityFirepit firepitDialog)
    {
        _alloyCalculatorDialog?.DetachFromFirepit(firepitDialog);
    }

    public void OnFirepitSlotModified(GuiDialogBlockEntityFirepit firepitDialog)
    {
        _alloyCalculatorDialog?.RefreshIfOpen(firepitDialog);
    }

    public void OnBloomeryInteract(BlockPos pos)
    {
        if (!_sharedState.Policy.Inventory.BloomeryCalculatorEnabled) return;
        _bloomeryDialog?.RequestOpen(pos);
    }

    public void OnWaypointLayerRebuilt(Vintagestory.GameContent.WaypointMapLayer layer)
    {
        _projectileTrackerClient?.SyncWithLayer(layer);
        _compassRenderer?.InvalidateWaypoints();
    }

    private void OnServerPolicyChanged(SharedPolicy policy)
    {
        _sharedState.Publish(policy);
        if (_sapi == null) return;

        _serverPipeline?.Apply(_sapi, policy, PolicyOwnership.Server);
        _faunaService.AdjustLoadedEntities(_sapi, policy.Fauna);
        _lootProfileService?.ApplyToEntityTypes(_sapi, ServerConfig);
        BackpackAssetsService.ReloadOnlinePlayerBackpacks(_sapi);
        _serverChannel?.BroadcastPacket(ServerPolicySyncPacket.FromPolicy(policy));
    }

    private void OnClientPolicyChanged(SharedPolicy policy)
    {
        if (_capi == null) return;

        _clientPipeline?.Apply(_capi, policy, PolicyOwnershipResolver.Resolve(_capi));
        BackpackAssetsService.ReloadOnlinePlayerBackpacks(_capi);
        ReloadOpenInventoryDialogs();
    }

    public void TryAutoLootHarvestable(EntityBehaviorHarvestable behavior, IServerPlayer player)
    {
        if (_autoLootService == null || player.Entity == null) return;
        if (!_sharedState.Policy.AutoLoot.Enabled) return;
        // Vanilla only opens carcasses after they are harvested (cut). Closing an
        // unharvested corpse would trigger EntityBehaviorDeadDecay and make it vanish.
        if (!behavior.IsHarvested) return;

        try
        {
            AutoLootAttempt attempt = _autoLootService.TryLoot(player, behavior, _sharedState.Policy.AutoLoot);

            IInventory? inventory = behavior.Inventory;
            bool empty = inventory?.Empty ?? true;
            if (empty)
            {
                inventory?.Close(player);
            }

            // Nothing was looted and the corpse still holds items: the vanilla dialog stays as-is.
            if (!attempt.Applied && !empty) return;

            long entityId = behavior.entity?.EntityId ?? 0;
            var packet = new AutoLootCompletedPacket
            {
                EntityId = entityId,
                HasLeftovers = !empty,
                Items = attempt.Looted.Select(stack => new AutoLootedItemPacket
                {
                    ItemId = stack.Item.ItemId,
                    ItemClass = stack.Item.ItemClass,
                    Code = stack.Item.Code,
                    Quantity = stack.Quantity,
                    AttributesBase64 = stack.Item.AttributesBase64
                }).ToList()
            };

            _serverChannel?.SendPacket(packet, player);
            if (attempt.Looted.Count > 0)
            {
                ModDebug.Log("AutoLoot", $"Looted {attempt.Looted.Count} stacks for {player.PlayerName}.", echoToChat: false);
            }
        }
        catch (Exception ex)
        {
            _sapi?.Logger.Warning("[SeraphQoL] AutoLoot failed for {0}: {1}", player.PlayerName, ex.Message);
        }
    }

    /// <summary>
    /// Client-side gate: true when the local player's interaction with this corpse will be
    /// auto-looted (or the corpse is empty), so the vanilla content dialog must not open.
    /// </summary>
    public bool ShouldSuppressCreatureContents(EntityBehaviorHarvestable behavior, EntityAgent byEntity)
    {
        Entity? localEntity = _capi?.World?.Player?.Entity;
        if (localEntity == null || byEntity == null) return false;
        if (byEntity.EntityId != localEntity.EntityId) return false;
        if (!_sharedState.Policy.AutoLoot.Enabled) return false;
        if (!behavior.IsHarvested) return false;

        Entity? entity = behavior.entity;
        if (entity == null) return false;

        IInventory? inventory = behavior.Inventory;
        bool suppress = inventory == null || inventory.Empty;

        if (!suppress)
        {
            var sourceSlots = new List<AutoLootSourceSlot>(inventory!.Count);
            for (int i = 0; i < inventory.Count; i++)
            {
                ItemSlot? slot = inventory[i];
                sourceSlots.Add(new AutoLootSourceSlot(
                    i,
                    slot?.Itemstack?.Collectible?.Code?.ToString(),
                    slot?.StackSize ?? 0));
            }

            AutoLootPlan plan = AutoLootPlanner.BuildPlan(
                sourceSlots,
                AutoLootPlanner.FromPolicy(_sharedState.Policy.AutoLoot),
                byEntity.Controls.Sneak,
                entity.Pos.XYZ.DistanceTo(byEntity.Pos.XYZ),
                entity is EntityPlayer);

            suppress = plan.ShouldLoot;
        }

        if (suppress)
        {
            _autoLootSuppressedEntityId = entity.EntityId;
        }

        return suppress;
    }

    /// <summary>
    /// Called from the client DropItem patch when the local player really drops an item.
    /// </summary>
    public void RecordPlayerDrop(ItemKey item, int quantity, ItemEndpoint source)
    {
        _itemTrackingMonitor?.RecordDirectDrop(item, quantity, source);
    }

    private void RegisterHotkeys(ICoreClientAPI api)
    {
        api.Input.RegisterHotKey("seraphqol.sort", SeraphQoLLang.Get("hotkey-sort-inventory"), GlKeys.Unknown, HotkeyType.GUIOrOtherControls);
        api.Input.SetHotKeyHandler("seraphqol.sort", _ =>
        {
            IInventory? backpack = api.World?.Player?.InventoryManager.GetOwnInventory(GlobalConstants.backpackInvClassName);
            if (backpack == null) return false;
            RequestSortFromClient(backpack.InventoryID);
            return true;
        });

        api.Input.RegisterHotKey("seraphqol.sortcontainer", SeraphQoLLang.Get("hotkey-sort-container"), GlKeys.Unknown, HotkeyType.GUIOrOtherControls);
        api.Input.SetHotKeyHandler("seraphqol.sortcontainer", _ =>
        {
            GuiDialogBlockEntityInventory? openContainer = api.World?.Player != null
                ? api.Gui.OpenedGuis.OfType<GuiDialogBlockEntityInventory>().FirstOrDefault(g => g.IsOpened())
                : null;
            if (openContainer?.Inventory == null) return false;
            RequestSortFromClient(openContainer.Inventory.InventoryID);
            return true;
        });

        api.Input.RegisterHotKey("seraphqol.storenearby", SeraphQoLLang.Get("hotkey-store-nearby"), GlKeys.G, HotkeyType.GUIOrOtherControls, shiftPressed: true);
        api.Input.SetHotKeyHandler("seraphqol.storenearby", _ =>
        {
            RequestStoreNearbyFromClient();
            return true;
        });

        api.Input.RegisterHotKey("seraphqol.equiplightoffhand", SeraphQoLLang.Get("hotkey-equip-light-offhand"), GlKeys.L, HotkeyType.InventoryHotkeys, altPressed: true);
        api.Input.SetHotKeyHandler("seraphqol.equiplightoffhand", _ =>
            _equipLightService?.TryToggleLight(toOffhand: true) ?? false);

        api.Input.RegisterHotKey("seraphqol.equiplighthotbar", SeraphQoLLang.Get("hotkey-equip-light-hotbar"), GlKeys.Unknown, HotkeyType.InventoryHotkeys);
        api.Input.SetHotKeyHandler("seraphqol.equiplighthotbar", _ =>
            _equipLightService?.TryToggleLight(toOffhand: false) ?? false);

        api.Input.RegisterHotKey("seraphqol.equipshieldoffhand", SeraphQoLLang.Get("hotkey-equip-shield-offhand"), GlKeys.B, HotkeyType.InventoryHotkeys, altPressed: true);
        api.Input.SetHotKeyHandler("seraphqol.equipshieldoffhand", _ =>
            _equipLightService?.TryToggleShield(toOffhand: true) ?? false);

        api.Input.RegisterHotKey("seraphqol.equipshieldhotbar", SeraphQoLLang.Get("hotkey-equip-shield-hotbar"), GlKeys.Unknown, HotkeyType.InventoryHotkeys);
        api.Input.SetHotKeyHandler("seraphqol.equipshieldhotbar", _ =>
            _equipLightService?.TryToggleShield(toOffhand: false) ?? false);

        api.Input.RegisterHotKey("seraphqol.quickswap", SeraphQoLLang.Get("hotkey-quick-swap"), GlKeys.F, HotkeyType.InventoryHotkeys, altPressed: true);
        api.Input.SetHotKeyHandler("seraphqol.quickswap", _ => _radialQuickSwapDialog?.ToggleRadial() ?? false);

        api.Input.RegisterHotKey("seraphqol.itemhistory", SeraphQoLLang.Get("hotkey-item-activity-history"), GlKeys.H, HotkeyType.GUIOrOtherControls, ctrlPressed: true);
        api.Input.SetHotKeyHandler("seraphqol.itemhistory", _ =>
        {
            if (ClientConfig.ItemActivityNotifierEnabled)
            {
                _itemActivityHistoryDialog?.Toggle();
            }
            return true;
        });
    }

    private void RegisterConfigLib(ICoreClientAPI api)
    {
        api.Event.RegisterEventBusListener(OnClientConfigLibSettingChanged, 0.5, "configlib:seraphqol:setting-changed");
        api.Event.RegisterEventBusListener(OnClientConfigLibSaved, 0.5, "configlib:seraphqol:config-saved");
    }

    private void ApplyItemActivityMasterSwitch(bool enabled)
    {
        if (enabled)
        {
            _itemTracking?.ClearHistory(_itemTrackingMonitor?.CurrentTotals());
            _itemActivityOverlay?.Reset();
            _itemActivityHistoryDialog?.Reset();
            if (_capi?.World?.Player != null)
            {
                _itemTrackingMonitor?.Initialize();
            }
            ModDebug.Log("ItemActivity", "Master switch enabled: monitoring resumed.", echoToChat: false);
        }
        else
        {
            _itemTrackingMonitor?.Reset();
            _itemTracking?.ClearHistory();
            _itemActivityOverlay?.Reset();
            _itemActivityHistoryDialog?.Reset();
            _itemActivityHistoryDialog?.TryClose();
            ModDebug.Log("ItemActivity", "Master switch disabled: activity monitoring stopped.", echoToChat: false);
        }
    }

    private void RegisterServerConfigLib(ICoreServerAPI api)
    {
        api.Event.RegisterEventBusListener(OnServerConfigLibSettingChanged, 0.5, "configlib:seraphqol:setting-changed");
    }

    private void OnClientConfigLibSettingChanged(string eventName, ref EnumHandling handling, IAttribute data)
    {
        if (_capi == null || _applyingConfigLibPreview
            || !ConfigLibAdapter.TryReadSetting(data, out string? setting, out IAttribute? value)) return;

        if (SettingsService.IsServerSettingKey(setting))
        {
            // Server settings travel through ConfigLib's own controlserver-checked sync.
            return;
        }

        if (!ClientConfig.ApplySetting(setting, value)) return;

        SaveClientConfig();
        if (string.Equals(setting, nameof(SeraphQoLClientConfig.EnableDebugLogging), StringComparison.Ordinal))
        {
            ModDebug.Enabled = ClientConfig.EnableDebugLogging;
        }
        if (string.Equals(setting, nameof(SeraphQoLClientConfig.AlloySearchNearbyContainers), StringComparison.Ordinal)
            || string.Equals(setting, nameof(SeraphQoLClientConfig.AlloySearchRadius), StringComparison.Ordinal))
        {
            _alloyDepositService?.ClearScanCache();
        }
        MarkClientConfigUiDirty();

        if (string.Equals(setting, nameof(SeraphQoLClientConfig.ItemActivityNotifierEnabled), StringComparison.Ordinal))
        {
            ApplyItemActivityMasterSwitch(ClientConfig.ItemActivityNotifierEnabled);
        }

        if (string.Equals(setting, nameof(SeraphQoLClientConfig.EnableCompass), StringComparison.Ordinal)
            || string.Equals(setting, nameof(SeraphQoLClientConfig.CompassVerticalOffset), StringComparison.Ordinal)
            || string.Equals(setting, nameof(SeraphQoLClientConfig.CompassScale), StringComparison.Ordinal))
        {
            UpdateCompassLayout();
        }
    }
    private void OnClientConfigLibSaved(string eventName, ref EnumHandling handling, IAttribute data)
    {
        if (_capi == null) return;

        SeraphQoLClientConfig? loaded = ConfigLibAdapter.LoadClientConfig(_capi, ClientConfigFile);
        if (loaded != null)
        {
            ClientConfig = loaded;
            ApplyItemActivityMasterSwitch(ClientConfig.ItemActivityNotifierEnabled);
            UpdateCompassLayout();
        }
        MarkClientConfigUiDirty();
        _clientChannel?.SendPacket(new SettingsCommitRequest { Reason = "config-saved" });
    }

    private void OnClientServerSettingsPreview(ServerSettingsPreviewPacket packet)
    {
        if (_capi == null) return;

        _applyingConfigLibPreview = true;
        try
        {
            ConfigLibAdapter.ApplyServerPreview(_capi, packet.Json);
        }
        finally
        {
            _applyingConfigLibPreview = false;
        }
    }

    private void UpdateCompassLayout()
    {
        double scale = CompassGeometry.NormalizeScale(ClientConfig.CompassScale);
        SeraphQoLCompassPatches.CompassBlockInfoTopMargin = ClientConfig.EnableCompass
            ? CompassGeometry.ComputeLineY(ClientConfig.CompassVerticalOffset, scale) + (56.0 * scale)
            : 10.0;
    }

    private static bool ShouldPatchCompassBlockInfoHud(ICoreAPI api)
    {
        MethodInfo? target = AccessTools.Method(typeof(HudElementBlockAndEntityInfo), "ComposeBlockInfoHud");
        if (target == null)
        {
            api.Logger.Warning("[SeraphQoL] Compass HUD: ComposeBlockInfoHud not found; the block info HUD will keep its vanilla position.");
            return false;
        }

        HarmonyLib.Patches? patchInfo = Harmony.GetPatchInfo(target);
        if (patchInfo != null && patchInfo.Transpilers.Count > 0)
        {
            api.Logger.Warning("[SeraphQoL] Compass HUD: another mod already transpiles ComposeBlockInfoHud; the block info HUD will not be offset.");
            return false;
        }

        if (api.ModLoader.IsModEnabled("minimalcompass"))
        {
            api.Logger.Warning("[SeraphQoL] Compass HUD: MinimalCompass is loaded; both compass strips may overlap.");
        }

        return true;
    }

    private void RefreshResourceParticles()
    {
        _resourceParticlesService?.ApplyConfiguredParticles();
    }

    private void OnServerConfigLibSettingChanged(string eventName, ref EnumHandling handling, IAttribute data)
    {
        if (_settingsService == null || _seedingConfigLib) return;
        if (data is ITreeAttribute tree && tree.HasAttribute("player")
            && !IsAdminUid(tree.GetString("player")))
        {
            return;
        }
        if (!ConfigLibAdapter.TryReadSetting(data, out string? setting, out IAttribute? value)) return;
        if (!_settingsService.TryPreview(setting, value)) return;

        _sapi?.Logger.Debug("[SeraphQoL] Settings preview applied: {0}.", setting);
        if (ConfigLibAdapter.IsPresetKey(setting))
        {
            SendSettingsPreviewToAdmins(_settingsService.Draft);
        }
    }

    private void OnServerSettingsCommitRequest(IServerPlayer player, SettingsCommitRequest packet)
    {
        if (_settingsService == null || _sapi == null
            || !player.HasPrivilege(Privilege.controlserver))
        {
            return;
        }

        _sapi.Logger.Debug("[SeraphQoL] Settings commit requested by {0}.", player.PlayerName);

        // ConfigLib sends its own save packet on a different channel. A short delay lets
        // pending live drafts arrive first and lets the native packet reach ConfigLib memory
        // before we overwrite it with the clamped canonical values.
        if (_settingsCommitCallbackId != 0)
        {
            _sapi.Event.UnregisterCallback(_settingsCommitCallbackId);
        }

        _settingsCommitCallbackId = _sapi.Event.RegisterCallback(_ =>
        {
            _settingsCommitCallbackId = 0;
            if (_settingsService == null) return;
            if (!_settingsService.CommitDraft())
            {
                _sapi?.Logger.Debug("[SeraphQoL] Settings commit had no draft changes.");
                return;
            }

            _sapi?.Logger.Notification(
                "[SeraphQoL] Server settings committed; policy version {0}.",
                _settingsService.CurrentPolicy.Version);
            SyncConfigLibFromSettings();
            SendSettingsPreviewToAdmins(_settingsService.Config);
        }, 250);
    }

    private void SendSettingsPreviewToAdmins(SeraphQoLServerConfig config)
    {
        if (_sapi?.World?.AllPlayers == null || _serverChannel == null) return;

        var packet = new ServerSettingsPreviewPacket
        {
            Json = ConfigLibAdapter.SerializeServerConfig(config)
        };
        foreach (IServerPlayer player in _sapi.World.AllPlayers.OfType<IServerPlayer>())
        {
            if (player.HasPrivilege(Privilege.controlserver))
            {
                _serverChannel.SendPacket(packet, player);
            }
        }
    }

    private bool IsAdminUid(string? playerUid)
    {
        if (string.IsNullOrWhiteSpace(playerUid) || _sapi?.World?.AllPlayers == null)
        {
            return false;
        }

        IPlayer? player = _sapi.World.AllPlayers
            .FirstOrDefault(candidate => string.Equals(candidate.PlayerUID, playerUid, StringComparison.Ordinal));
        return player?.HasPrivilege(Privilege.controlserver) == true;
    }

    private void SyncConfigLibFromSettings()
    {
        if (_sapi == null || _settingsService == null || !_configLibSeeded) return;

        _seedingConfigLib = true;
        try
        {
            ConfigLibAdapter.SeedServerSettings(_sapi, _settingsService.Config, writeToFile: false);
        }
        finally
        {
            _seedingConfigLib = false;
        }
    }

    private void MarkClientConfigUiDirty()
    {
        if (_capi == null) return;
        _clientConfigUiDirty = true;
        _lastClientConfigChangeMs = _capi.World?.ElapsedMilliseconds ?? 0;
    }

    private void OnClientConfigDebounceTick()
    {
        if (_capi == null || !_clientConfigUiDirty) return;

        long nowMs = _capi.World?.ElapsedMilliseconds ?? 0;
        if (nowMs >= _lastClientConfigChangeMs && nowMs - _lastClientConfigChangeMs < 300) return;

        _clientConfigUiDirty = false;
        RefreshResourceParticles();
        ReloadOpenInventoryDialogs();
    }

    private static void MigrateLegacyCombinedConfig(ICoreAPI api, SeraphQoLServerConfig target)
    {
        string configDir = api.GetOrCreateDataPath("ModConfig");
        string combinedPath = Path.Combine(configDir, ClientConfigFile);
        if (!File.Exists(combinedPath)) return;

        JObject? combined = api.LoadModConfig<JObject>(ClientConfigFile);
        if (combined == null) return;
        if (!combined.Properties().Any(property => SettingsService.IsServerSettingKey(property.Name)))
        {
            return;
        }

        SeraphQoLServerConfig? legacy = combined.ToObject<SeraphQoLServerConfig>();
        if (legacy != null)
        {
            target.SyncConfigSettingsFrom(legacy);
        }
    }
    private void RefreshSortButtonTooltips()
    {
        if (_capi == null) return;
        string sortTip = SeraphQoLLang.Get("tooltip-sort", SeraphQoLLang.GetSortOrderName(ClientConfig.SortOrder));
        foreach (GuiDialog dialog in _capi.Gui.OpenedGuis)
        {
            if (!dialog.IsOpened()) continue;
            foreach (GuiComposer composer in dialog.Composers.Values)
            {
                (composer.GetElement("seraphqol-inv-sort") as SvgToolbarButton)?.UpdateTooltip(sortTip);
                (composer.GetElement("seraphqol-cont-sort") as SvgToolbarButton)?.UpdateTooltip(sortTip);
            }
        }
    }

    private void ReloadOpenInventoryDialogs()
    {
        if (_capi == null) return;
        foreach (GuiDialog dialog in _capi.Gui.OpenedGuis.ToArray())
        {
            if (dialog is GuiDialogInventory invDialog && invDialog.IsOpened())
            {
                invDialog.ComposeGui(true);
            }
        }
        RefreshSortButtonTooltips();
    }

    public override void Dispose()
    {
        if (_sapi != null)
        {
            _sapi.Event.UnregisterEventBusListener(OnServerConfigLibSettingChanged);
        }
        if (_capi != null)
        {
            _capi.Event.UnregisterEventBusListener(OnClientConfigLibSettingChanged);
            _capi.Event.UnregisterEventBusListener(OnClientConfigLibSaved);
        }
        if (_capi != null && _clientTickListenerId != 0)
        {
            _capi.Event.UnregisterGameTickListener(_clientTickListenerId);
            _clientTickListenerId = 0;
        }
        _projectileTrackerServer?.Dispose();
        _projectileTrackerClient?.ClearAll();
        _radialToolModeDialog?.Dispose();
        _radialQuickSwapDialog?.Dispose();
        _alloyCalculatorDialog?.Dispose();
        _bloomeryDialog?.Dispose();
        _groundHighlightRenderer?.Dispose();
        _slotIndicatorRenderer?.Dispose();
        _animalSexRenderer?.Dispose();
        if (_beehiveAlertRenderer != null)
        {
            _capi?.Event?.UnregisterRenderer(_beehiveAlertRenderer, EnumRenderStage.Ortho);
            _beehiveAlertRenderer.Dispose();
        }
        if (_compassRenderer != null)
        {
            _capi?.Event?.UnregisterRenderer(_compassRenderer, EnumRenderStage.Ortho);
            _compassRenderer.Dispose();
        }
        SeraphQoLCompassPatches.CompassBlockInfoTopMargin = 10.0;
        _lootProfileService?.Revert();
        _buttonsComposer?.Dispose();
        _handbookRecipeService?.Dispose();
        _itemTrackingMonitor?.Dispose();
        if (_itemActivityOverlay != null)
        {
            _capi?.Event?.UnregisterRenderer(_itemActivityOverlay, EnumRenderStage.Ortho);
            _itemActivityOverlay.Dispose();
        }
        _itemActivityHistoryDialog?.Dispose();
        ModDebug.Reset();
        _harmony?.UnpatchAll(_harmonyId);
        if (_isClient)
        {
            SeraphQoLClientPatches.ClientInstance = null;
            SeraphQoLHandbookPatches.ClientInstance = null;
            SeraphQoLResourceParticlePatches.ClientInstance = null;
            if (ReferenceEquals(SeraphQoLCommonPatches.ClientInstance, this))
            {
                SeraphQoLCommonPatches.ClientInstance = null;
            }
        }
        else if (ReferenceEquals(SeraphQoLCommonPatches.ServerInstance, this))
        {
            SeraphQoLCommonPatches.ServerInstance = null;
        }
        base.Dispose();
    }
}
