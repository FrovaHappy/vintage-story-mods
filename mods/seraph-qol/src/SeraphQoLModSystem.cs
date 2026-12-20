using Modules.Utils;
using Modules.Utils.Compatibility;
using Modules.Setting;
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
/// ModSystem principal de Seraph QoL. Orquesta ciclo de vida, configuracion dual (.json / modulo compartido de settings),
/// Fauna QoL, red ProtoBuf e interfaz de inventario.
/// </summary>
public sealed class SeraphQoLModSystem : ModSystem, IClientPatchHooks, IServerPatchHooks
{
    public const string ChannelName = "seraphqol";
    private const string ClientConfigFile = "seraphqol.json";
    private const string ServerConfigFile = "seraphqol-server.json";

    private bool _isClient;
    internal ModDebug Diagnostics { get; private set; } = null!;
    internal SystemUI.SystemUITheme ClientTheme { get; private set; } = null!;
    private ICoreServerAPI? _sapi;
    private ICoreClientAPI? _capi;
    private IServerNetworkChannel? _serverChannel;
    private IClientNetworkChannel? _clientChannel;
    private readonly SharedStateRegistry _sharedState = new();
    private readonly NetworkGateway _networkGateway = new();
    private SettingModuleRuntime? _settingsSystem;
    private Action? _onClientLevelFinalize;
    private Action<SettingCommittedEventArgs>? _onSettingsCommitted;
    private PolicyApplyPipeline? _serverPipeline;
    private PolicyApplyPipeline? _clientPipeline;
    private PolicyStore? _policyStore;
    private uint? _mirroredCapacityVersion;

    private readonly FaunaAssetsService _faunaService = new();
    private readonly StackSizeAssetsService _stackSizeService = new();
    private readonly BackpackAssetsService _backpackService = new();
    private readonly PlayerStateRegistry _playerState = new();
    private readonly LockedSlotsMigration _lockedSlotsMigration = new();
    private PlayerStateService? _playerStateService;
    private ServerInventoryExecutor? _inventoryExecutor;
    private ServerAutoLootService? _autoLootService;
    private LootProfileService? _lootProfileService;
    private bool _autoLootBlockedByThirdParty;
    private readonly AutoLootDialog _autoLootDialog = new();
    private bool _openingManualLoot;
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
    private ActivityResolver? _itemTracking;
    private readonly NotificationService _activityNotifications = new();
    private ItemTrackingMonitor? _itemTrackingMonitor;
    ItemTrackingMonitor? IClientPatchHooks.ActivityMonitor => _itemTrackingMonitor;
    private ItemActivityOverlayRenderer? _itemActivityOverlay;
    private GuiDialogItemActivityHistory? _itemActivityHistoryDialog;
    private long _clientTickListenerId;
    private int _clientTickCounter;
    private bool _clientConfigUiDirty;
    private long _lastClientConfigChangeMs;
    private const string ModId = "seraphqol";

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
    public ActivityResolver? ItemTracking => _itemTracking;
    public bool BeehiveAlertSuppressedByMod => _beehiveAlertBlockedByThirdParty;

    public override void Start(ICoreAPI api)
    {
        _isClient = api.Side == EnumAppSide.Client;
        Diagnostics = ModDebug.Create(api.Logger, "SeraphQoL",
            () => _isClient ? ClientConfig.EnableDebugLogging : ServerConfig.EnableServerDebugLogging,
            "SERAPHQOL_DEV_MODE");
        LegacyModGuard.WarnIfLegacySeraphUiInstalled(api, "SeraphQoL");
        _settingsSystem = api.ModLoader.GetModSystem<SeraphQoLSettingsSystem>()?.Runtime;
        _settingsSystem?.RegisterProvider(new SeraphQoLSettingsProvider());
        _onSettingsCommitted = OnSettingsCommitted;
        SettingsEvents.Committed += _onSettingsCommitted;

        if (_isClient)
        {
            ClientConfig = api.LoadModConfig<SeraphQoLClientConfig>(ClientConfigFile) ?? new SeraphQoLClientConfig();
            ClientConfig.Normalize();
            _clientPipeline = new PolicyApplyPipeline([_stackSizeService, _backpackService]);
            _policyStore = new PolicyStore(_sharedState);
        }
        else
        {
            SeraphQoLServerConfig? loadedServerConfig = api.LoadModConfig<SeraphQoLServerConfig>(ServerConfigFile);
            ServerConfig = loadedServerConfig ?? new SeraphQoLServerConfig();
            ServerConfig.Normalize();
            _serverPipeline = new PolicyApplyPipeline([_faunaService, _stackSizeService, _backpackService]);
            _lootProfileService = new LootProfileService();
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
            if (_autoLootBlockedByThirdParty && ServerConfig.EnableAutoLoot)
            {
                api.Logger.Warning("[SeraphQoL] AutoLoot disabled: 'autolootreforged' is enabled to avoid double looting.");
            }
            _sharedState.Publish(BuildServerPolicy(ServerConfig, 0));
        }

        PatchBindings.Bind(api, this);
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
            if (_clientPipeline?.Apply(capi, _sharedState.Policy, PolicyOwnershipResolver.Resolve(capi)) == false)
            {
                Diagnostics.Log("Policy", "shared assets managed by the integrated server");
            }
        }
    }

    private void EnsureSettingsSystem()
    {
        if (_settingsSystem != null) return;
        _settingsSystem = _sapi?.ModLoader.GetModSystem<SeraphQoLSettingsSystem>()?.Runtime
            ?? _capi?.ModLoader.GetModSystem<SeraphQoLSettingsSystem>()?.Runtime;
        _settingsSystem?.RegisterProvider(new SeraphQoLSettingsProvider());
    }

    public override void StartServerSide(ICoreServerAPI api)
    {
        _sapi = api;
        EnsureSettingsSystem();
        if (_settingsSystem != null)
        {
            _settingsSystem.PrepareSettings = PreparePolicy;
            _settingsSystem.DerivedState = revision =>
            {
                var state = JObject.FromObject(ServerPolicySyncPacket.FromPolicy(BuildServerPolicy(ServerConfig, revision)));
                if (!api.Server.IsDedicated) state["bagSlots"] = JObject.FromObject(_backpackService.Capacities);
                return state;
            };
        }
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
            .SetMessageHandler<HandbookFillGridPacket>(OnServerHandbookFillGrid);

        _projectileTrackerServer = new ProjectileTrackerServer(api, _serverChannel, () => _sharedState.Policy.Inventory);
        _projectileTrackerServer.Start();

        api.Event.SaveGameLoaded += SyncConfigFromWorkspace;
        api.Event.PlayerJoin += OnServerPlayerJoin;
        api.Event.PlayerNowPlaying += OnServerPlayerNowPlaying;
        api.Event.PlayerDisconnect += player =>
        {
            _inventoryExecutor?.HandleBloomeryDisconnect(player);
            _playerStateService?.ClearPlayer(player.PlayerUID);
            _networkGateway.Throttle.ClearPlayer(player.PlayerUID);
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

    }

    public override void StartClientSide(ICoreClientAPI api)
    {
        _capi = api;
        ClientTheme = new();
        EnsureSettingsSystem();
        _buttonsComposer = new InventoryButtonsComposer(api, this);
        _radialToolModeDialog = new GuiDialogRadialToolMode(api, this);
        _hotbarRefillMonitor = new HotbarRefillMonitor(api, this);
        _equipLightService = new EquipLightClientService(api, this);
        _projectileTrackerClient = new ProjectileTrackerClient(api, this);
        _slotIndicatorRenderer = new SlotIndicatorRenderer(api, this);
        _alloyDepositService = new AlloyDepositService(api, this);
        _alloyCalculatorDialog = new GuiDialogAlloyCalculator(api, this, _alloyDepositService);
        _bloomeryService = new BloomeryService(api, this);
        _bloomeryDialog = new GuiDialogBloomeryCalculator(api, _bloomeryService, ClientTheme);
        _radialQuickSwapDialog = new GuiDialogRadialQuickSwap(api, this);
        _resourceParticlesService = new ResourceParticlesService(api, this);
        _handbookRecipeService = new HandbookRecipeService(api, this);

        _groundHighlightRenderer = new GroundItemHighlightRenderer(api, this);
        api.Event.RegisterRenderer(_groundHighlightRenderer, EnumRenderStage.Ortho, "seraphqol-ground-highlight");

        _animalSexRenderer = new AnimalSexIndicatorRenderer(api, this);
        api.Event.RegisterRenderer(_animalSexRenderer, EnumRenderStage.Opaque, "seraphqol-animal-sex");

        var journal = new ItemActivityJournal(ClientConfig.ItemActivityHistoryCapacity);
        _itemTracking = new ActivityResolver(journal);
        _itemTrackingMonitor = new ItemTrackingMonitor(api, ClientConfig, _itemTracking, Diagnostics);
        journal.ActivityCommitted += OnActivityCommitted;
        journal.Cleared += _activityNotifications.Clear;
        _itemActivityOverlay = new ItemActivityOverlayRenderer(api, ClientConfig, _activityNotifications, ClientTheme);
        api.Event.RegisterRenderer(_itemActivityOverlay, EnumRenderStage.Ortho, "seraphqol-item-activity-overlay");
        var historyProjection = new HistoryService(journal, _itemTrackingMonitor.ResolveDisplayName);
        _itemActivityHistoryDialog = new GuiDialogItemActivityHistory(
            api, ClientConfig, _itemTracking, historyProjection, Diagnostics, ClientTheme);

        _beehiveAlertRenderer = new BeehiveAlertRenderer(api, this);
        api.Event.RegisterRenderer(_beehiveAlertRenderer, EnumRenderStage.Ortho, "seraphqol-beehive-alert");

        _compassRenderer = new CompassHudRenderer(api, this);
        api.Event.RegisterRenderer(_compassRenderer, EnumRenderStage.Ortho, "seraphqol-compass");

        _clientChannel = _networkGateway.RegisterClient(api)
            .SetMessageHandler<ServerPolicySyncPacket>(OnClientServerPolicySync)
            .SetMessageHandler<PlayerStateSyncPacket>(OnClientPlayerStateSync)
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

        _onClientLevelFinalize = () =>
        {
            SyncConfigFromWorkspace();
            _animalSexRenderer?.Initialize();
            _resourceParticlesService?.ApplyConfiguredParticles();
        };
        api.Event.LevelFinalize += _onClientLevelFinalize;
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
            _itemActivityHistoryDialog?.Reset();
            _itemActivityHistoryDialog?.TryClose();
            _beehiveAlertRenderer?.Reset();
            _compassRenderer?.Reset();
            _sharedState.Reset();
            _mirroredCapacityVersion = null;
            _playerState.Reset();
            _lockedSlotsMigration.Reset();
            _autoLootDialog.Reset();
        };

        _clientTickListenerId = api.Event.RegisterGameTickListener(_ =>
        {
            _autoLootDialog.Tick(api.World.ElapsedMilliseconds);
            _hotbarRefillMonitor?.Tick();
            _itemTrackingMonitor?.Tick();
            _itemActivityHistoryDialog?.RefreshPending();
            OnClientConfigDebounceTick();
            if (++_clientTickCounter >= 20)
            {
                _clientTickCounter = 0;
                _projectileTrackerClient?.TickPruneExpired();
            }
        }, 50);

        RegisterHotkeys(api);
        SyncConfigFromWorkspace();
    }

    private bool SetSettingsValues(params (string Key, SettingRawValue Value)[] values)
    {
        if (_settingsSystem == null) return false;
        return _settingsSystem.SetValuesAndSave(ModId, values).Success;
    }

    public void CycleSortOrderFromClient(int step)
    {
        ClientConfig.CycleSortOrder(step);
        SetSettingsValues((nameof(SeraphQoLClientConfig.SortOrder), SettingRawValue.From(ClientConfig.SortOrder.ToString())));
        RefreshSortButtonTooltips();
    }

    public void SetStackPerishablesFromClient(bool value)
    {
        SetSettingsValues((nameof(SeraphQoLClientConfig.StackPerishables), SettingRawValue.From(value)));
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
        _playerStateService?.EnsurePlayer(player);
    }

    private void OnServerPlayerNowPlaying(IServerPlayer player)
    {
        if (_sapi != null)
        {
            BackpackAssetsService.ReloadPlayerBackpackInventory(_sapi.World, player, markBagSlotsDirty: true);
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
        if (state.Version == 0) return;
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

        (AlloyDepositResultPacket result, List<BlockPos> remeshPositions, AlloyScanResultPacket? nearbyScan) =
            _inventoryExecutor.HandleAlloyDeposit(player, packet, _sharedState.Policy.Inventory);

        if (remeshPositions.Count > 0)
        {
            _serverChannel?.SendPacket(new RemeshContainersPacket { Positions = remeshPositions }, player);
        }

        if (nearbyScan != null)
        {
            _serverChannel?.SendPacket(nearbyScan, player);
        }

        _serverChannel?.SendPacket(result, player);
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
        if (ClientConfig.LockedSlotsMigratedToServer || _clientChannel == null
            || _settingsSystem?.ReplicaReady(ModId) != true) return;
        if (!_lockedSlotsMigration.TryComplete(_playerState.State, ClientConfig.LockedSlots,
                packet => _clientChannel.SendPacket(packet))) return;

        SetSettingsValues(
            (nameof(SeraphQoLClientConfig.LockedSlots), SettingRawValue.From(new JObject())),
            (nameof(SeraphQoLClientConfig.LockedSlotsMigratedToServer), SettingRawValue.From(true)));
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
        if (packet.InsufficientSpace)
        {
            const string key = "alloy-status-no-space";
            _capi?.TriggerIngameError(this, key, SeraphQoLLang.Get(key));
        }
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
        _inventoryExecutor.HandleBloomeryClose(player, packet);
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
        _autoLootDialog.Complete(packet.EntityId, packet.HasLeftovers);
        if (packet.Items != null)
        {
            for (int i = 0; i < packet.Items.Count; i++)
            {
                var item = packet.Items[i];
                if (item.Quantity <= 0 || item.ItemId <= 0) continue;

                _itemTrackingMonitor?.RecordModPickup(
                    new ItemKey(
                        item.ItemId.ToString(),
                        item.ItemClass ?? string.Empty,
                        item.Code ?? string.Empty,
                        item.AttributesBase64 ?? string.Empty),
                    item.Quantity, string.IsNullOrEmpty(packet.OperationId) ? null : $"loot:{packet.OperationId}:{i}");
            }
        }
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

    private SettingsApplication PreparePolicy(JObject json, long revision)
    {
        var api = _sapi ?? throw new InvalidOperationException();
        var before = ServerConfig;
        var after = new SeraphQoLServerConfig();
        SettingConfigMapper.Apply(json, _settingsSystem!.Manager.GetSchema(ModId)!, after, SettingAuthority.Server);
        after.Normalize();
        var previous = _sharedState.Policy;
        var next = BuildServerPolicy(after, revision);
        bool stacks = !JToken.DeepEquals(JObject.FromObject(previous.Stacks), JObject.FromObject(next.Stacks));
        bool bags = !JToken.DeepEquals(JObject.FromObject(previous.Backpacks), JObject.FromObject(next.Backpacks));
        bool fauna = !JToken.DeepEquals(JObject.FromObject(previous.Fauna), JObject.FromObject(next.Fauna));
        bool lootChanged = after.EnableLootProfile != before.EnableLootProfile || after.LootProfileId != before.LootProfileId;
        List<SettingsApplication> steps = [new(() => ServerConfig = after, () => ServerConfig = before)];
        if (stacks) steps.Add(_stackSizeService.PrepareChange(api, previous, next));
        if (fauna) steps.Add(_faunaService.PrepareChange(api, previous, next));
        if (fauna || lootChanged)
            steps.Add((_lootProfileService ?? throw new InvalidOperationException("settings-error-loot-profile"))
                .PrepareChange(api, before, after));
        if (bags) steps.Add(_backpackService.PrepareChange(api, previous, next));
        return SettingsApplication.Combine(steps.ToArray());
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
        if (_autoLootService == null || player.Entity == null || _serverChannel == null) return;
        // Vanilla only opens carcasses after they are harvested (cut). Closing an
        // unharvested corpse would trigger EntityBehaviorDeadDecay and make it vanish.
        if (!behavior.IsHarvested || behavior.Inventory is not { } inventory) return;
        long entityId = behavior.entity.EntityId;
        if (Diagnostics.Enabled) Diagnostics.Log("AutoLoot", "server entity={0} player={1}", entityId, player.PlayerName);
        if (!inventory.HasOpened(player))
        {
            if (Diagnostics.Enabled) Diagnostics.Log("AutoLoot", "entity={0} reason=not-open", entityId);
            return;
        }

        AutoLootAttempt attempt = new(AutoLootReason.Failed, []);
        try
        {
            attempt = _autoLootService.TryLoot(player, behavior, _sharedState.Policy.AutoLoot);
            if (inventory.Empty && _sharedState.Policy.AutoLoot.Enabled)
            {
                player.InventoryManager.CloseInventory(inventory);
            }
        }
        catch (Exception ex)
        {
            _sapi?.Logger.Warning("[SeraphQoL] AutoLoot failed for {0} entity={1}: {2}", player.PlayerName, entityId, ex.Message);
        }

        // A filtered or rejected attempt can still have a waiting client.
        bool leftovers = !inventory.Empty;
        if (Diagnostics.Enabled) Diagnostics.Log("AutoLoot", "entity={0} reason={1} moved={2} leftovers={3}",
            entityId, attempt.Reason, attempt.Looted.Sum(s => s.Quantity), leftovers);
        var packet = new AutoLootCompletedPacket
        {
            OperationId = Guid.NewGuid().ToString("N"),
            EntityId = entityId,
            HasLeftovers = leftovers,
            Items = attempt.Looted.Select(stack => new AutoLootedItemPacket
            {
                ItemId = stack.Item.ItemId,
                ItemClass = stack.Item.ItemClass,
                Code = stack.Item.Code,
                Quantity = stack.Quantity,
                AttributesBase64 = stack.Item.AttributesBase64
            }).ToList()
        };
        try { _serverChannel.SendPacket(packet, player); }
        catch (Exception ex)
        {
            _sapi?.Logger.Warning("[SeraphQoL] AutoLoot reply failed entity={0}: {1}", entityId, ex.Message);
        }
    }

    /// <summary>
    /// Client-side gate: true when the local player's interaction with this corpse will be
    /// auto-looted (or the corpse is empty), so the vanilla content dialog must not open.
    /// </summary>
    public bool ShouldSuppressCreatureContents(EntityBehaviorHarvestable behavior, EntityAgent byEntity, ItemSlot itemslot, Vec3d hitPosition)
    {
        if (_openingManualLoot) return false;
        Entity? localEntity = _capi?.World?.Player?.Entity;
        if (localEntity == null || byEntity == null) return false;
        if (byEntity.EntityId != localEntity.EntityId) return false;
        if (!_sharedState.Policy.AutoLoot.Enabled || !behavior.IsHarvested || behavior.Inventory == null)
        {
            _autoLootDialog.Reset();
            return false;
        }

        Entity? entity = behavior.entity;
        if (entity == null) return false;

        AutoLootPlan plan = ServerAutoLootService.Plan(byEntity, behavior, _sharedState.Policy.AutoLoot);
        if (Diagnostics.Enabled) Diagnostics.Log("AutoLoot", "client entity={0} reason={1}", entity.EntityId, plan.Reason);
        if (!plan.ShouldLoot && plan.Reason != AutoLootReason.Empty)
        {
            _autoLootDialog.Reset();
            return false;
        }

        // Resume only the client behavior: vanilla registers the inventory, checks
        // reach, owns the dialog and disposes it. No second interaction is sent.
        Vec3d hit = hitPosition.Clone();
        return _autoLootDialog.Defer(entity.EntityId, _capi!.World.ElapsedMilliseconds, () =>
        {
            if (_capi?.World.Player?.Entity != byEntity || _capi.World.GetEntityById(entity.EntityId) != entity ||
                !behavior.IsHarvested || behavior.Inventory == null) return;
            if (Diagnostics.Enabled) Diagnostics.Log("AutoLoot", "manual entity={0}", entity.EntityId);
            _openingManualLoot = true;
            try
            {
                EnumHandling handling = EnumHandling.PassThrough;
                behavior.OnInteract(byEntity, itemslot, hit, EnumInteractMode.Interact, ref handling);
            }
            finally { _openingManualLoot = false; }
        });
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

    private void OnActivityCommitted(Inventory.ItemEvents.JournalEntry entry)
    {
        if (Diagnostics.Enabled)
        {
            var activity = entry.Activity;
            Diagnostics.Log("ItemActivity", $"commit seq={entry.Sequence} kind={activity.Kind} item={activity.Item.Code} qty={activity.Quantity} total={entry.PossessionAfter} source={activity.CorrelationId}");
        }
        if (_capi?.World == null || _itemTrackingMonitor == null || !ClientConfig.ItemActivityOverlayEnabled
            || (!ClientConfig.ItemActivityTrackDrops && entry.Activity.Kind == ItemEventKind.Drop)) return;
        _activityNotifications.Accept(entry, _capi.World.ElapsedMilliseconds,
            ClientConfig.ItemActivityMaxVisibleEntries, ClientConfig.ItemActivityDisplayDurationMs,
            _itemTrackingMonitor.ResolveDisplayName, SeraphQoLLang.Get("itemactivity-summary"));
    }

    private void ApplyItemActivityMasterSwitch(bool enabled)
    {
        if (enabled)
        {
            _itemTracking?.ClearHistory();
            _itemActivityOverlay?.Reset();
            _itemActivityHistoryDialog?.Reset();
            if (_capi?.World?.Player != null)
            {
                _itemTrackingMonitor?.Initialize();
            }
            Diagnostics.Log("ItemActivity", "Master switch enabled: monitoring resumed.");
        }
        else
        {
            _itemTrackingMonitor?.Reset();
            _itemActivityOverlay?.Reset();
            _itemActivityHistoryDialog?.Reset();
            _itemActivityHistoryDialog?.TryClose();
            Diagnostics.Log("ItemActivity", "Master switch disabled: activity monitoring stopped.");
        }
    }

    private void RefreshResourceParticles()
    {
        _resourceParticlesService?.ApplyConfiguredParticles();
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

    private SharedPolicy BuildServerPolicy(SeraphQoLServerConfig config, long revision)
    {
        SharedPolicy policy = PolicyBuilder.Build(config, checked((uint)(revision + 1)));
        if (_autoLootBlockedByThirdParty)
        {
            policy = policy with { AutoLoot = policy.AutoLoot with { Enabled = false } };
        }
        return policy;
    }

    private void SyncConfigFromWorkspace()
    {
        if (_settingsSystem == null) return;
        SettingRegistry? schema = _settingsSystem.Manager.GetSchema(ModId);
        JObject? json = _settingsSystem.ExportEffectiveJson(ModId);
        if (schema == null || json == null) return;

        var client = new SeraphQoLClientConfig();
        SettingConfigMapper.Apply(json, schema, client, SettingAuthority.Client);
        client.Normalize();
        var server = new SeraphQoLServerConfig();
        SettingConfigMapper.Apply(json, schema, server, SettingAuthority.Server);
        server.Normalize();

        bool serverChanged = !JToken.DeepEquals(
            SettingConfigMapper.Write(new JObject(), schema, ServerConfig, SettingAuthority.Server),
            SettingConfigMapper.Write(new JObject(), schema, server, SettingAuthority.Server));

        var previous = ClientConfig;
        ClientConfig = client;
        ApplyActivitySettings(previous, client);
        ServerConfig = server;

        if (_capi != null) MarkClientConfigUiDirty();
        if (_sapi != null)
        {
            var policy = BuildServerPolicy(ServerConfig, _settingsSystem.Revision(ModId));
            _sharedState.Publish(policy);
            if (serverChanged)
            {
                _serverPipeline?.Apply(_sapi, policy, PolicyOwnership.Server);
                _faunaService.AdjustLoadedEntities(_sapi, policy.Fauna);
                _lootProfileService?.ApplyToEntityTypes(_sapi, ServerConfig);
            }
        }
    }

    private void ApplyActivitySettings(SeraphQoLClientConfig previous, SeraphQoLClientConfig next)
    {
        if (_itemTrackingMonitor == null) return;
        _itemTrackingMonitor.ApplySettings(next);
        _itemActivityOverlay?.ApplySettings(next);
        _itemActivityHistoryDialog?.ApplySettings(next);
        if (previous.ItemActivityOverlayEnabled != next.ItemActivityOverlayEnabled)
            _activityNotifications.Clear();
        if (previous.ItemActivityHistoryCapacity != next.ItemActivityHistoryCapacity)
            _itemTracking?.Journal.Resize(next.ItemActivityHistoryCapacity);
        if (previous.ItemActivityNotifierEnabled != next.ItemActivityNotifierEnabled)
            ApplyItemActivityMasterSwitch(next.ItemActivityNotifierEnabled);
    }

    private void OnSettingsCommitted(SettingCommittedEventArgs args)
    {
        if (!string.Equals(args.ModId, ModId, StringComparison.OrdinalIgnoreCase) || _settingsSystem == null) return;
        if (args.Context.IsServer != (_sapi != null)) return;
        if (_sapi != null)
        {
            if (args.Authority == SettingAuthority.Server)
            {
                var committed = BuildServerPolicy(ServerConfig, _settingsSystem.Revision(ModId));
                try { _sharedState.Publish(committed); }
                finally { _backpackService.FinishChange(); }
            }
            return;
        }
        SettingRegistry? schema = _settingsSystem.Manager.GetSchema(ModId);
        if (schema == null) return;
        JObject json = args.EffectiveJson;

        SeraphQoLClientConfig oldClient = ClientConfig;
        var nextClient = new SeraphQoLClientConfig();
        SettingConfigMapper.Apply(json, schema, nextClient, SettingAuthority.Client);
        nextClient.Normalize();
        var nextServer = new SeraphQoLServerConfig();
        SettingConfigMapper.Apply(json, schema, nextServer, SettingAuthority.Server);
        nextServer.Normalize();

        bool clientChanged = !JToken.DeepEquals(
            SettingConfigMapper.Write(new JObject(), schema, oldClient, SettingAuthority.Client),
            SettingConfigMapper.Write(new JObject(), schema, nextClient, SettingAuthority.Client));

        ClientConfig = nextClient;
        ServerConfig = nextServer;

        if (_capi != null && _isClient)
        {
            if (oldClient.AlloySearchNearbyContainers != nextClient.AlloySearchNearbyContainers
                || oldClient.AlloySearchRadius != nextClient.AlloySearchRadius)
            {
                _alloyDepositService?.ClearScanCache();
            }
            ApplyActivitySettings(oldClient, nextClient);
            if (clientChanged) MarkClientConfigUiDirty();
        }

        if (json["__derived"] is JObject derived && derived.ToObject<ServerPolicySyncPacket>() is { } policy
            && policy.Version == _settingsSystem.Revision(ModId) + 1 && policy.Version >= _sharedState.Policy.Version)
        {
            bool mirror = _capi?.IsSinglePlayer == true && _mirroredCapacityVersion != policy.Version;
            int updated = 0;
            if (mirror && derived["bagSlots"]?.ToObject<Dictionary<string, int>>() is { } slots)
            {
                foreach (var item in _capi!.World.Collectibles)
                    if (BackpackAssetsService.MirrorCapacity(item, slots)) updated++;
            }
            // A join packet can deliver the same policy before the settings snapshot.
            bool applied = _policyStore?.TryApply(policy) == true;
            if (mirror)
            {
                if (!applied) OnClientPolicyChanged(_sharedState.Policy);
                _mirroredCapacityVersion = policy.Version;
            }
            _capi?.Logger.Debug("[SeraphQoL:Settings] client version={0} applied={1} mirroredBags={2} fastIgnition={3}",
                policy.Version, applied, updated, ServerConfig.BloomeryFastIgnition);
        }
        if (args.Authority == SettingAuthority.Server && !ClientConfig.LockedSlotsMigratedToServer)
            _capi?.Event.EnqueueMainThreadTask(MigrateLocalLockedSlotsOnce, "seraphqol-lock-migration");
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
        PatchBindings.Unbind(this);
        if (_onSettingsCommitted != null)
        {
            SettingsEvents.Committed -= _onSettingsCommitted;
        }
        if (_capi != null && _onClientLevelFinalize != null)
        {
            _capi.Event.LevelFinalize -= _onClientLevelFinalize;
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
        _lootProfileService?.Revert();
        _buttonsComposer?.Dispose();
        _handbookRecipeService?.Dispose();
        if (_itemTracking != null)
        {
            _itemTracking.Journal.ActivityCommitted -= OnActivityCommitted;
            _itemTracking.Journal.Cleared -= _activityNotifications.Clear;
        }
        if (_itemActivityOverlay != null)
        {
            _capi?.Event?.UnregisterRenderer(_itemActivityOverlay, EnumRenderStage.Ortho);
            _itemActivityOverlay.Dispose();
        }
        _itemActivityHistoryDialog?.Dispose();
        _itemTrackingMonitor?.Dispose();
        base.Dispose();
    }
}
