using System.Text;
using HarmonyLib;
using Modules.Utils;
using Modules.Utils.Compatibility;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Modules.Setting;
using Comerciantes.Config;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Config;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace Comerciantes;

/// <summary>
/// ModSystem principal de Comerciantes. Coordina configuracion, motor economico en servidor,
/// parches Harmony e integracion con System UI en cliente.
/// </summary>
public sealed class ComerciantesModSystem : ModSystem, ITraderClientGateway
{
    public const int SellSlotCount = 5;
    public const string SellInventoryClass = "comerciantessell";

    private const string ChannelName = "tradersoverhaul";
    private const string ModId = "tradersoverhaul";
    private const string LegacyConfigFileName = "tradersoverhaul.json";
    private const string HarmonyId = "seraphmods.tradersoverhaul";

    private Harmony? _harmony;
    private ICoreServerAPI? _sapi;
    private ICoreClientAPI? _capi;
    private ModDebug _diagnostics = null!;
    private IServerNetworkChannel? _serverChannel;
    private IClientNetworkChannel? _clientChannel;

    private readonly Dictionary<string, InventoryGeneric> _serverSellInventories = new();
    private readonly Dictionary<string, long> _activeTraderSessions = new();
    private readonly TradeReviewBook _reviews = new();
    private readonly Dictionary<long, long> _marketRevisions = new();
    private long _settingsRevision;
    private bool _ready;
    private SettingModuleRuntime? _settingsSystem;
    private Action? _onClientLevelFinalize;

    private GuiDialogCustomTrader? _tradeDialog;
    private GuiDialogTraderDirectory? _directoryDialog;

    public ComerciantesConfig Config { get; private set; } = new();
    public ItemValuationRegistry Valuations { get; private set; } = new();
    public TraderAffinityMatrix Affinities { get; private set; } = new();
    public WorldSaturationRegistry Saturation { get; } = new();
    public SaturationGroupRegistry SaturationGroups { get; private set; } = new();
    public SaturationCapRegistry SaturationCaps { get; private set; } = new();
    public SaturationCapLedger CapLedger { get; } = new();
    public KnownTradersRegistry Directory { get; } = new();

    public override void Start(ICoreAPI api)
    {
        _diagnostics = ModDebug.Create(api.Logger, "TradersOverhaul", () => Config.EnableDebugLogging);
        Config = api.LoadModConfig<ComerciantesConfig>(LegacyConfigFileName) ?? new ComerciantesConfig();
        Config.Normalize();
        _settingsSystem = api.ModLoader.GetModSystem<ComerciantesSettingsSystem>()?.Runtime;
        _settingsSystem?.RegisterProvider(new ComerciantesSettingsProvider());
        SettingsEvents.Committed += OnSettingsCommitted;
        LegacyModGuard.WarnIfLegacySeraphUiInstalled(api, "TradersOverhaul");

        if (!Harmony.HasAnyPatches(HarmonyId))
        {
            _harmony = new Harmony(HarmonyId);
            _harmony.PatchAll();
        }
    }

    public override void AssetsFinalize(ICoreAPI api)
    {
        try
        {
            var catalog = api.Assets.TryGet(new AssetLocation(ModId, "config/markets.json"))
                ?.ToObject<MarketCatalog>() ?? new();
            var values = new ItemValuationRegistry();
            var affinities = new TraderAffinityMatrix();
            var groups = new SaturationGroupRegistry();
            var caps = new SaturationCapRegistry();
            var packs = api.Assets.GetMany<EconomyPack>(api.Logger, "config/traderseconomy/")
                .Select(p => KeyValuePair.Create(p.Key.ToString(), p.Value)).ToArray();
            values.LoadFromAssets(api, catalog, packs);
            affinities.LoadFromAssets(api);
            groups.LoadFromAssets(api);
            caps.LoadFromAssets(api);
            EconomyPack.ApplyPolicies(packs, catalog, affinities, groups, caps, (key, args) =>
                api.Logger.Warning("[TradersOverhaul] {0}", ComerciantesLang.Get(key, args)));
            (Valuations, Affinities, SaturationGroups, SaturationCaps, Saturation.Catalog) =
                (values.Configure(Config), affinities, groups.Configure(Config), caps.Configure(Config), catalog);
        }
        catch (Exception error)
        {
            api.Logger.Error("[TradersOverhaul] {0} ({1})", ComerciantesLang.Get("market-previous-settings"),
                error.GetType().Name);
            return;
        }
        if (_ready) PushLiveRefreshAfterConfigChange();
    }

    private void EnsureSettingsSystem()
    {
        if (_settingsSystem != null) return;
        _settingsSystem = _sapi?.ModLoader.GetModSystem<ComerciantesSettingsSystem>()?.Runtime
            ?? _capi?.ModLoader.GetModSystem<ComerciantesSettingsSystem>()?.Runtime;
        _settingsSystem?.RegisterProvider(new ComerciantesSettingsProvider());
    }

    public override void StartServerSide(ICoreServerAPI api)
    {
        _sapi = api;
        EnsureSettingsSystem();
        if (_settingsSystem != null) _settingsSystem.PrepareSettings = PrepareEconomy;

        api.Event.SaveGameLoaded += () =>
        {
            SyncConfigFromWorkspace();
            Valuations = Valuations.Configure(Config, api);
            var missing = Valuations.MissingMaterials(api.World.Collectibles.OfType<Item>()
                .Where(item => item.Code?.Domain == "game").Select(item => item.Code.ToString()));
            foreach (var batch in missing.Chunk(25))
                api.Logger.Warning("[TradersOverhaul] {0}", ComerciantesLang.Get("market-missing-materials", string.Join(", ", batch)));
            var save = api.WorldManager.SaveGame;
            _ready = EconomySave.Open(k => save.GetData(k), (k, data) => save.StoreData(k, data), Config,
                api.World.Calendar.TotalDays, LegacyReference, Saturation, CapLedger, Directory,
                () => _settingsSystem?.SetValuesAndSave(ModId, ("SaturationMaxUnits", SettingRawValue.From(0))).Success == true,
                message => api.Logger.Error(message));
        };
        api.Event.GameWorldSave += () =>
        {
            if (!_ready) return;
            Saturation.Prune(api.World.Calendar.TotalDays, Config);
            CapLedger.PruneAll(api.World.Calendar.TotalDays, Config.SaturationCapWindowDays);
            api.WorldManager.SaveGame.StoreData(EconomySave.Current, EconomySave.Encode(Saturation, CapLedger, Directory));
        };
        api.Event.PlayerDisconnect += player =>
        {
            _reviews.Cancel(player.PlayerUID);
            _activeTraderSessions.Remove(player.PlayerUID);
            ReturnAndCloseSellInventory(player);
            _serverSellInventories.Remove(player.PlayerUID);
        };
        api.Event.OnEntityDespawn += OnTraderDespawn;
        api.Event.OnEntityLoaded += OnTraderLoaded;

        _serverChannel = api.Network.RegisterChannel(ChannelName)
            .RegisterMessageType<OpenTraderRequestPacket>()
            .RegisterMessageType<InspectTraderRequestPacket>()
            .RegisterMessageType<TraderStateSyncPacket>()
            .RegisterMessageType<TradeRequestPacket>()
            .RegisterMessageType<TradeResponsePacket>()
            .RegisterMessageType<SellSlotQuoteRequestPacket>()
            .RegisterMessageType<SellSlotQuoteResponsePacket>()
            .RegisterMessageType<CloseTradeSessionPacket>()
            .RegisterMessageType<DirectoryOpenRequestPacket>()
            .RegisterMessageType<KnownTradersSyncPacket>()
            .RegisterMessageType<ConfigReloadedNotifyPacket>()
            .SetMessageHandler<OpenTraderRequestPacket>(OnServerOpenTraderRequest)
            .SetMessageHandler<InspectTraderRequestPacket>(OnServerInspectTraderRequest)
            .SetMessageHandler<TradeRequestPacket>(OnServerTradeRequest)
            .SetMessageHandler<SellSlotQuoteRequestPacket>(OnServerSellQuoteRequest)
            .SetMessageHandler<CloseTradeSessionPacket>(OnServerCloseTradeSession)
            .SetMessageHandler<DirectoryOpenRequestPacket>(OnServerDirectoryRequest);
    }

    public override void StartClientSide(ICoreClientAPI api)
    {
        _capi = api;
        EnsureSettingsSystem();
        _tradeDialog = new GuiDialogCustomTrader(api, this);
        _directoryDialog = new GuiDialogTraderDirectory(api, this);

        _onClientLevelFinalize = SyncConfigFromWorkspace;
        api.Event.LevelFinalize += _onClientLevelFinalize;
        SyncConfigFromWorkspace();

        _clientChannel = api.Network.RegisterChannel(ChannelName)
            .RegisterMessageType<OpenTraderRequestPacket>()
            .RegisterMessageType<InspectTraderRequestPacket>()
            .RegisterMessageType<TraderStateSyncPacket>()
            .RegisterMessageType<TradeRequestPacket>()
            .RegisterMessageType<TradeResponsePacket>()
            .RegisterMessageType<SellSlotQuoteRequestPacket>()
            .RegisterMessageType<SellSlotQuoteResponsePacket>()
            .RegisterMessageType<CloseTradeSessionPacket>()
            .RegisterMessageType<DirectoryOpenRequestPacket>()
            .RegisterMessageType<KnownTradersSyncPacket>()
            .RegisterMessageType<ConfigReloadedNotifyPacket>()
            .SetMessageHandler<TraderStateSyncPacket>(OnClientTraderState)
            .SetMessageHandler<TradeResponsePacket>(OnClientTradeResponse)
            .SetMessageHandler<SellSlotQuoteResponsePacket>(OnClientSellQuoteResponse)
            .SetMessageHandler<KnownTradersSyncPacket>(OnClientDirectorySync)
            .SetMessageHandler<ConfigReloadedNotifyPacket>(OnClientConfigReloaded);

        api.Input.RegisterHotKey(
            "comerciantes_directory",
            ComerciantesLang.Get("hotkey-directory"),
            GlKeys.K,
            HotkeyType.GUIOrOtherControls);
        api.Input.SetHotKeyHandler("comerciantes_directory", _ =>
        {
            OpenDirectoryFromClient();
            return true;
        });
    }

    public void OpenDirectoryFromClient()
    {
        if (_directoryDialog == null) return;
        if (_directoryDialog.IsOpened())
        {
            _directoryDialog.TryClose();
        }
        else
        {
            _clientChannel?.SendPacket(new DirectoryOpenRequestPacket());
        }
    }

    private void SyncConfigFromWorkspace()
    {
        if (_settingsSystem == null) return;
        JObject? json = _settingsSystem.ExportEffectiveJson(ModId);
        SettingRegistry? schema = _settingsSystem.Manager.GetSchema(ModId);
        if (json == null || schema == null) return;
        var next = new ComerciantesConfig();
        SettingConfigMapper.Apply(json, schema, next);
        ApplyRuntimeConfig(next);
    }

    private void OnSettingsCommitted(SettingCommittedEventArgs args)
    {
        if (!string.Equals(args.ModId, ModId, StringComparison.OrdinalIgnoreCase)) return;
        if (args.Context.IsServer != (_sapi != null)) return;
        if (_sapi != null)
        {
            if (args.Authority == SettingAuthority.Server && _ready) PushLiveRefreshAfterConfigChange();
            return;
        }
        if (_settingsSystem == null) return;
        SettingRegistry? schema = _settingsSystem.Manager.GetSchema(ModId);
        if (schema == null) return;
        JObject json = args.EffectiveJson;
        var next = new ComerciantesConfig();
        SettingConfigMapper.Apply(json, schema, next);
        ApplyRuntimeConfig(next);
    }

    private LegacyProduct LegacyReference(string key)
    {
        var value = Valuations.Resolve(key);
        var product = value.Definition;
        string category = product?.Category ?? TraderAffinityMatrix.ClassifyPath(key.Split(':')[^1]);
        var policy = Saturation.Catalog.Resolve(Affinities, "unknown", category);
        string family = SaturationGroups.Resolve(key);
        if (family == key && key.Contains(':') && value.Value > 0)
            family = product?.PreviousGroup ?? product?.EconomicGroup ?? category;
        double units = product?.EquivalentUnits ?? 1;
        return new(family, units, value.Value > 0 ? value.Value / units : 1,
            product?.DemandCapacity ?? policy.Target, product?.DailyConsumption ?? policy.Rate);
    }

    private SettingsApplication PrepareEconomy(JObject json, long revision)
    {
        var next = new ComerciantesConfig();
        SettingConfigMapper.Apply(json, _settingsSystem!.Manager.GetSchema(ModId)!, next);
        return PrepareRuntimeConfig(next, _ready);
    }

    private SettingsApplication PrepareRuntimeConfig(ComerciantesConfig next, bool settle)
    {
        next.Normalize();
        var values = Valuations.Configure(next);
        var groups = SaturationGroups.Configure(next);
        var caps = SaturationCaps.Configure(next);
        var before = (Config, Valuations, SaturationGroups, SaturationCaps);
        var state = settle ? Saturation.ExportStateJson() : null;
        return new(() =>
        {
            if (settle) Saturation.ChangeRules(_sapi!.World.Calendar.TotalDays, Config, next);
            (Config, Valuations, SaturationGroups, SaturationCaps) = (next, values, groups, caps);
        }, () =>
        {
            (Config, Valuations, SaturationGroups, SaturationCaps) = before;
            if (state != null) Saturation.ImportStateJson(state);
        });
    }

    private void ApplyRuntimeConfig(ComerciantesConfig next)
    {
        try
        {
            PrepareRuntimeConfig(next, false).Apply();
        }
        catch (Exception error)
        {
            (_sapi?.Logger ?? _capi?.Logger)?.Error("[TradersOverhaul] {0} ({1})",
                ComerciantesLang.Get("market-previous-settings"), error.GetType().Name);
            return;
        }
    }

    private void PushLiveRefreshAfterConfigChange()
    {
        if (_sapi == null || _serverChannel == null) return;
        _settingsRevision++;

        foreach ((string playerUid, long entityId) in _activeTraderSessions.ToList())
        {
            if (_sapi.World.PlayerByUid(playerUid) is not IServerPlayer player) continue;
            _reviews.Cancel(playerUid);
            var trader = _sapi.World.GetEntityById(entityId) as EntityTradingHumanoid;
            var known = Directory.MarketFor(playerUid, entityId);
            if (!GetRoute(player, trader, known).Allows(Config)) continue;
            InventoryGeneric sellInv = GetOrOpenServerSellInventory(player);
            var state = MarketSessionFor(trader, known, sellInv, playerUid).Quote([]);
            if (trader != null) Directory.RefreshMarket(ToKnownRecord(trader, state));
            _serverChannel.SendPacket(state, player);
            if (_diagnostics.Enabled) _diagnostics.Log("Settings", "refreshed mode={0} bonus={1:0}-{2:0}%",
                Config.EconomyMode, Config.DailyDemandMinPct, Config.DailyDemandMaxPct);
        }

        _serverChannel.BroadcastPacket(new ConfigReloadedNotifyPacket());
    }

    public void RequestOpenTrader(long entityId) =>
        _clientChannel?.SendPacket(new OpenTraderRequestPacket { EntityId = entityId });

    public void RequestInspectTrader(long entityId) =>
        _clientChannel?.SendPacket(new InspectTraderRequestPacket { EntityId = entityId });

    public void SendTradeRequest(TradeRequestPacket packet) => _clientChannel?.SendPacket(packet);

    public void RequestSellQuotes(long entityId, bool refresh = false) =>
        _clientChannel?.SendPacket(new SellSlotQuoteRequestPacket { EntityId = entityId, Refresh = refresh });

    public void SendCloseTradeSession(long entityId) =>
        _clientChannel?.SendPacket(new CloseTradeSessionPacket { EntityId = entityId });

    private void OnServerCloseTradeSession(IServerPlayer player, CloseTradeSessionPacket packet)
    {
        _reviews.Cancel(player.PlayerUID);
        _activeTraderSessions.Remove(player.PlayerUID);
        ReturnAndCloseSellInventory(player);
        if (_sapi != null && packet.EntityId > 0 && _sapi.World.GetEntityById(packet.EntityId) is EntityTradingHumanoid trader)
        {
            TraderEntityInterop.ClearInteractingPlayer(trader, player.Entity);
        }
    }

    public void AppendInventoryValuationTooltip(ItemSlot? inSlot, StringBuilder dsc, IWorldAccessor world)
    {
        if (world.Side != EnumAppSide.Client || !Config.ShowValuationInInventoryTooltip) return;
        if (inSlot?.Itemstack == null) return;

        InventoryValuationHint hint = Valuations.GetInventoryValuationHint(inSlot.Itemstack);
        if (!hint.IsValuable) return;

        if (hint.BaseValue < 1.0)
        {
            dsc.AppendLine(ComerciantesLang.Get("tooltip-inv-base-lot", hint.LotSize, hint.LotGearPayout));
        }
        else
        {
            dsc.AppendLine(ComerciantesLang.Get("tooltip-inv-base-single", $"{hint.BaseValue:0.#}"));
        }
    }

    private void OnServerOpenTraderRequest(IServerPlayer player, OpenTraderRequestPacket packet)
    {
        if (_sapi == null) return;
        if (_sapi.World.GetEntityById(packet.EntityId) is not EntityTradingHumanoid trader) return;
        if (!IsWithinPhysicalTradeDistance(player, trader)) return;

        HandleServerOpenTrader(trader, player);
    }

    private void OnServerInspectTraderRequest(IServerPlayer player, InspectTraderRequestPacket packet)
    {
        if (!_ready || _sapi == null) return;

        if (!Config.EnableInstantTrade) return;

        KnownTraderRecord? known = Directory.MarketFor(player.PlayerUID, packet.EntityId);
        EntityTradingHumanoid? liveTrader = _sapi.World.GetEntityById(packet.EntityId) as EntityTradingHumanoid;
        if (Directory.GetKnownTrader(player.PlayerUID, packet.EntityId) == null) return;
        if (liveTrader != null && known == null)
        {
            known = ToKnownRecord(liveTrader, MarketSessionFor(liveTrader, null).Quote([]));
            Directory.RefreshMarket(known);
        }
        if (!GetRoute(player, liveTrader, known).Allows(Config)) return;
        InventoryGeneric sellInv = GetOrOpenServerSellInventory(player);
        bool liveState = liveTrader != null;
        var state = MarketSessionFor(liveTrader, known, sellInv, player.PlayerUID).Quote([]);

        _reviews.Cancel(player.PlayerUID);
        _activeTraderSessions[player.PlayerUID] = packet.EntityId;

        _serverChannel?.SendPacket(state, player);
        if (_diagnostics.Enabled) _diagnostics.Log("Trade", "instant trader={0} archetype={1} live={2}",
            state.TraderName, state.Archetype, liveState);
    }

    private bool IsWithinPhysicalTradeDistance(IPlayer player, EntityTradingHumanoid trader) =>
        player.Entity != null && GetRoute(player, trader, null).Allows(Config);

    private TradeRoute GetRoute(IPlayer player, EntityTradingHumanoid? trader, KnownTraderRecord? known)
    {
        var origin = player.Entity.Pos;
        if (trader != null)
            return new(origin.DistanceTo(trader.Pos), origin.AsBlockPos.dimension == trader.Pos.AsBlockPos.dimension,
                known != null, trader.Alive && trader.Inventory != null);
        if (known?.ExactPosition is not [double x, double y, double z]) return default;
        double distance = origin.XYZ.DistanceTo(new Vec3d(x, y, z));
        return new(distance, origin.AsBlockPos.dimension == known.Position.dimension, true,
            Config.EnableInstantTrade && _sapi!.World.Calendar.TotalDays < known.NextRefreshTotalDays);
    }

    private void OnTraderDespawn(Entity entity, EntityDespawnData data)
    {
        if (!_ready || entity is not EntityTradingHumanoid trader) return;
        if (data.Reason is EnumDespawnReason.Unload or EnumDespawnReason.OutOfRange or EnumDespawnReason.Disconnect)
        {
            if (trader.Inventory != null && Directory.HasMarket(trader.EntityId))
                Directory.RefreshMarket(ToKnownRecord(trader, MarketSessionFor(trader, null).Quote([])));
        }
        else Directory.Retire(trader.EntityId);
    }

    private void OnTraderLoaded(Entity entity)
    {
        if (_ready && entity is EntityTradingHumanoid { Inventory: not null } trader && Directory.HasMarket(trader.EntityId))
            Directory.RefreshMarket(ToKnownRecord(trader, MarketSessionFor(trader, null).Quote([])));
    }

    public bool CanUseCustomTraderDialog => _clientChannel?.Connected == true;

    public void HandleServerOpenTrader(EntityTradingHumanoid trader, IServerPlayer player)
    {
        if (!_ready || _sapi == null || !IsWithinPhysicalTradeDistance(player, trader)) return;

        _reviews.Cancel(player.PlayerUID);
        _activeTraderSessions[player.PlayerUID] = trader.EntityId;
        TraderEntityInterop.ClearInteractingPlayer(trader, player.Entity);
        InventoryGeneric sellInv = GetOrOpenServerSellInventory(player);
        var state = MarketSessionFor(trader, null, sellInv, player.PlayerUID).Quote([]);
        Directory.RecordVisit(player.PlayerUID, ToKnownRecord(trader, state));
        _serverChannel?.SendPacket(state, player);

        if (_diagnostics.Enabled)
        {
            double daysLeft = Math.Max(0.0, state.NextRefreshTotalDays - state.CurrentTotalDays);
            _diagnostics.Log("Trade", "opened trader={0} archetype={1} funds={2} refreshDays={3:0.0} offers={4} wanted={5}",
                state.TraderName, state.Archetype, state.TraderMoney, daysLeft, state.SellingOffers.Count, state.WantedItems.Count);
        }
    }

    private InventoryGeneric GetOrOpenServerSellInventory(IServerPlayer player)
    {
        if (!_serverSellInventories.TryGetValue(player.PlayerUID, out InventoryGeneric? inv))
        {
            inv = new InventoryGeneric(SellSlotCount, SellInventoryClass, player.PlayerUID, _sapi!, (id, parent) => new ItemSlotSurvival(parent));
            _serverSellInventories[player.PlayerUID] = inv;
        }
        player.InventoryManager.OpenInventory(inv);
        return inv;
    }

    private void ReturnAndCloseSellInventory(IServerPlayer player)
    {
        if (_sapi == null) return;
        if (!_serverSellInventories.TryGetValue(player.PlayerUID, out InventoryGeneric? inv)) return;

        for (int i = 0; i < inv.Count; i++)
        {
            ItemSlot slot = inv[i];
            if (slot.Empty || slot.Itemstack == null) continue;

            ItemStack stack = slot.TakeOutWhole();
            if (!player.InventoryManager.TryGiveItemstack(stack, true) && stack.StackSize > 0)
            {
                _sapi.World.SpawnItemEntity(stack, player.Entity.Pos.XYZ.Clone().Add(0, 0.5, 0));
            }
            slot.MarkDirty();
        }

        player.InventoryManager.CloseInventory(inv);
    }

    private void OnServerSellQuoteRequest(IServerPlayer player, SellSlotQuoteRequestPacket packet)
    {
        if (!_ready || _sapi == null) return;
        if (!_activeTraderSessions.TryGetValue(player.PlayerUID, out long id) || id != packet.EntityId) return;
        if (!packet.Refresh) _reviews.Cancel(player.PlayerUID);

        InventoryGeneric sellInv = GetOrOpenServerSellInventory(player);
        KnownTraderRecord? known = Directory.MarketFor(player.PlayerUID, packet.EntityId);
        EntityTradingHumanoid? liveTrader = _sapi.World.GetEntityById(packet.EntityId) as EntityTradingHumanoid;

        if (!GetRoute(player, liveTrader, known).Allows(Config)) return;
        var state = MarketSessionFor(liveTrader, known, sellInv, player.PlayerUID).Quote([]);
        var quotes = state.SellSlotQuotes;

        if (_diagnostics.Enabled && quotes.Count > 0)
        {
            foreach (SellSlotValuationEntry q in quotes)
            {
                _diagnostics.Log("Valuation", "slot={0} item={1} quantity={2} base={3:0.###} affinity={4:0.##} demand={5:0.##} saturation={6:0.##} payout={7} consumed={8} family={9} limit={10}",
                    q.SellSlotIndex, q.ItemCode, q.QuantityInSlot, q.BaseValue, q.AffinityMod, q.DemandMod, q.SaturationMod, q.TotalPayoutGears, q.ConsumedUnits,
                    q.SaturationKey, q.Reason);
            }
        }

        _serverChannel?.SendPacket(new SellSlotQuoteResponsePacket
        {
            EntityId = packet.EntityId,
            SellSlotQuotes = packet.Refresh ? [] : quotes,
            State = packet.Refresh ? state : null
        }, player);
    }

    private void OnServerTradeRequest(IServerPlayer player, TradeRequestPacket packet)
    {
        if (!_ready || _sapi == null) return;

        string uid = player.PlayerUID;
        void Reject(string key)
        {
            _reviews.Cancel(uid);
            _serverChannel?.SendPacket(new TradeResponsePacket { MessageKey = key }, player);
        }
        if (packet.Protocol != TradeReview.Protocol)
        {
            Reject("msg-protocol");
            return;
        }
        if (!_activeTraderSessions.TryGetValue(uid, out long active) || active != packet.EntityId ||
            packet.BuyCart == null || packet.BuyCart.Count > TradeCartPlanner.MaxLines || packet.BuyCart.Any(l => l == null))
        {
            Reject("msg-invalid-offer");
            return;
        }
        EntityTradingHumanoid? liveTrader = _sapi.World.GetEntityById(packet.EntityId) as EntityTradingHumanoid;
        KnownTraderRecord? known = Directory.MarketFor(player.PlayerUID, packet.EntityId);
        TradeRoute route = GetRoute(player, liveTrader, known);
        if (!route.Allows(Config))
        {
            Reject(known == null ? "msg-trader-not-found" : "msg-too-far");
            return;
        }

        InventoryGeneric sellInv = GetOrOpenServerSellInventory(player);
        var session = MarketSessionFor(liveTrader, known, sellInv, uid);
        var state = session.Quote(packet.BuyCart);
        List<SellSlotValuationEntry> sellQuotes = state.SellSlotQuotes;
        var sales = sellQuotes.Where(q => q.IsTradeable && q.ConsumedUnits > 0)
            .Select(q => session.Line(q.SellSlotIndex, false, q.ConsumedUnits, q.QuantityInSlot, q.TotalPayoutGears, q.Credit)).ToArray();
        List<TradeProduct> offers = [];
        Dictionary<int, ItemStack> templates = [];
        foreach (StockOfferEntry offer in state.SellingOffers)
        {
            if (!packet.BuyCart.Any(l => l.SellingSlotIndex == offer.SellingSlotIndex)) continue;
            var stack = ResolveServerStack(offer.StackBytes, offer.ItemCode, offer.StackSize);
            if (stack == null) continue;
            templates[offer.SellingSlotIndex] = stack;
            offers.Add(session.Line(offer.SellingSlotIndex, true, offer.StackSize, offer.Stock, offer.PriceGears,
                offer.Credit, offer.Total));
        }
        TradeReview review = TradeReview.Create(active, state.Revision, route, Config, sales, offers.ToArray(),
            packet.BuyCart.Select(l => new TradeCartRequestLine(l.SellingSlotIndex, l.PackCount)).ToArray())
            with { Day = state.CurrentTotalDays };
        if (!review.Success)
        {
            _reviews.Cancel(uid);
            SendTradeFailure(player, liveTrader, known, sellInv, review.Error);
            return;
        }
        TraderCash cash = ResolveCash(liveTrader, known);
        int traderAssets = cash.Balance;
        int totalSellGears = sales.Sum(p => p.Price);
        int totalBuyCost = totalSellGears + review.TraderDelta;
        int netGears = review.PlayerDelta;
        if ((long)traderAssets + review.TraderDelta is < 0 or > int.MaxValue)
        {
            SendTradeFailure(player, liveTrader, known, sellInv, "msg-trader-not-enough-gears", traderAssets);
            return;
        }
        List<ItemSlot> bag = [];
        foreach (var inventory in new[] { player.InventoryManager.GetHotbarInventory(),
                     player.InventoryManager.GetOwnInventory(GlobalConstants.backpackInvClassName) })
            if (inventory != null)
                for (int i = 0; i < inventory.Count; i++)
                    if (inventory[i] is ItemSlot slot) bag.Add(slot);
        var delivery = new TradeDelivery(bag);
        if (netGears < 0 && !delivery.Debit(-netGears))
        {
            SendTradeFailure(player, liveTrader, known, sellInv, "msg-player-not-enough-gears", -netGears);
            return;
        }
        if (sales.Any(s => !delivery.Remove(sellInv[s.Slot], s.Size))
            || review.Purchases.Any(p => !delivery.Put(templates[p.Slot], p.Packs * p.Size))
            || netGears > 0 && (_sapi.World.GetItem(new AssetLocation("game", "gear-rusty")) is not Item gear
                || !delivery.Put(new ItemStack(gear), netGears)))
        {
            SendTradeFailure(player, liveTrader, known, sellInv, "msg-delivery");
            return;
        }

        if (packet.OperationId == 0 || packet.Revision != review.Revision ||
            !_reviews.Confirm(uid, packet.OperationId, review, out var locked) || !session.Fits(locked))
        {
            state.OperationId = _reviews.Issue(uid, review);
            state.TransportFee = review.Fee;
            state.PlayerDelta = review.PlayerDelta;
            _serverChannel?.SendPacket(new TradeResponsePacket
            {
                MessageKey = packet.OperationId == 0 ? "msg-review" : "msg-changed",
                UpdatedState = state
            }, player);
            return;
        }

        var restoreMarket = Saturation.Checkpoint(active);
        var restoreCaps = CapLedger.Checkpoint(active, sellQuotes.Select(q => q.SaturationKey));
        void SetStock(TradeProduct line, int quantity)
        {
            if (line.Slot >= 1000) return;
            if (liveTrader?.Inventory != null)
            {
                ItemSlotTrade liveSlot = liveTrader.Inventory.SellingSlots[line.Slot];
                liveSlot.TradeItem.Stock = quantity;
                liveSlot.MarkDirty();
            }
            else known!.SellingOffers.Single(o => o.SellingSlotIndex == line.Slot).Stock = quantity;
        }

        bool committed = delivery.Commit(() =>
        {
            cash.Transfer(review.TraderDelta);
            if (known != null) known.TraderMoney = cash.Balance;
            SyncCash(liveTrader, cash);
            session.Commit(locked);
            foreach (TradeProduct line in review.Purchases)
                SetStock(line, line.Stock - line.Packs);
        }, () =>
        {
            restoreMarket();
            restoreCaps();
            cash.Balance = traderAssets;
            if (known != null) known.TraderMoney = traderAssets;
            foreach (var line in review.Purchases) SetStock(line, line.Stock);
            SyncCash(liveTrader, cash);
        });
        if (!committed)
        {
            SendTradeFailure(player, liveTrader, known, sellInv, "msg-delivery");
            return;
        }
        _marketRevisions[active] = _marketRevisions.GetValueOrDefault(active) + 1;

        var updated = MarketSessionFor(liveTrader, known, sellInv, uid).Quote([]);
        if (liveTrader != null)
        {
            if (route.Distance <= Config.MaxPhysicalTradeDistance)
                Directory.RecordVisit(uid, ToKnownRecord(liveTrader, updated));
            else Directory.RefreshMarket(ToKnownRecord(liveTrader, updated));
        }

        _serverChannel?.SendPacket(new TradeResponsePacket
        {
            Success = true,
            MessageKey = "msg-trade-success",
            MessageArgs = [totalBuyCost.ToString(), totalSellGears.ToString(), review.Fee.ToString()],
            UpdatedState = updated
        }, player);

        if (_diagnostics.Enabled) _diagnostics.Log("Trade", "completed buy={0} sell={1} net={2} scope={3}",
            totalBuyCost, totalSellGears, netGears, Config.SaturationScope);
    }

    private void SendTradeFailure(IServerPlayer player, EntityTradingHumanoid? liveTrader, KnownTraderRecord? known, InventoryGeneric sellInv, string messageKey, params object[] args)
    {
        var updated = MarketSessionFor(liveTrader, known, sellInv, player.PlayerUID).Quote([]);

        _serverChannel?.SendPacket(new TradeResponsePacket
        {
            Success = false,
            MessageKey = messageKey,
            MessageArgs = args.Select(a => a.ToString() ?? string.Empty).ToList(),
            UpdatedState = updated
        }, player);
    }

    private ItemStack? ResolveServerStack(byte[]? stackBytes, string itemCode, int stackSize)
    {
        if (_sapi == null || stackSize < 0 || stackBytes is not { Length: > 0 and <= 65536 }) return null;
        try
        {
            ItemStack stack = new(stackBytes);
            return stack.ResolveBlockOrItem(_sapi.World) && stack.Collectible.Code.ToString() == itemCode
                && stack.StackSize > 0 && (stackSize == 0 || stack.StackSize == stackSize)
                ? stack : null;
        }
        catch (Exception) { return null; }
    }

    private void OnServerDirectoryRequest(IServerPlayer player, DirectoryOpenRequestPacket _)
    {
        if (!_ready || _sapi == null) return;

        IReadOnlyCollection<KnownTraderRecord> records = Directory.GetKnownTraders(player.PlayerUID);
        var response = new KnownTradersSyncPacket
        {
            IsLiveSyncMode = Config.DirectorySyncMode == DirectorySyncMode.LiveKnownTraders,
            IsInstantTradeEnabled = Config.EnableInstantTrade,
            CurrentTotalDays = _sapi.World.Calendar.TotalDays
        };

        foreach (KnownTraderRecord rec in records)
        {
            var live = _sapi.World.GetEntityById(rec.EntityId) as EntityTradingHumanoid;
            var market = Directory.MarketFor(player.PlayerUID, rec.EntityId);
            if (live?.Inventory != null && (response.IsLiveSyncMode || market == null))
            {
                market = ToKnownRecord(live, MarketSessionFor(live, null, null, player.PlayerUID).Quote([]));
                Directory.RefreshMarket(market);
            }
            TradeRoute route = GetRoute(player, live, market);
            KnownTraderRecord source = response.IsLiveSyncMode
                ? market ?? rec : rec;
            var projected = response.IsLiveSyncMode && live == null && market != null
                ? MarketSessionFor(null, market, null, player.PlayerUID).Quote([]) : null;

            response.Traders.Add(new KnownTraderDto
            {
                EntityId = source.EntityId,
                CanTrade = route.Allows(Config),
                TransportRatePerUnit = route.Allows(Config) && route.Distance > Config.MaxPhysicalTradeDistance
                    ? route.Distance / 1000 * Config.TransportRate : 0,
                TraderName = source.TraderName,
                Archetype = source.Archetype,
                PosX = source.Position.X,
                PosY = source.Position.Y,
                PosZ = source.Position.Z,
                LastSeenTotalDays = rec.LastSeenTotalDays,
                NextRefreshTotalDays = source.NextRefreshTotalDays,
                TraderMoney = response.IsLiveSyncMode && market != null ? ResolveCash(null, source).Balance : source.TraderMoney,
                TraderRewardBonusPct = projected?.TraderRewardBonusPct ?? source.TraderRewardBonusPct,
                Progress = projected?.Progress ?? source.Progress,
                WantedItems = projected?.WantedItems ?? source.WantedItems,
                SellingOffers = projected?.SellingOffers ?? source.SellingOffers
            });
        }

        response.Traders = KnownTradersRegistry.FilterAndSortByLastVisited(response.Traders, null);
        _serverChannel?.SendPacket(response, player);
    }

    private TraderCash ResolveCash(EntityTradingHumanoid? live, KnownTraderRecord? record)
    {
        double day = _sapi!.World.Calendar.TotalDays;
        if (live?.Inventory == null)
            return Saturation.Cash(record!.EntityId, record.Position, day, record.Archetype, record.TraderMoney, Config);
        var cash = Saturation.Cash(live.EntityId, live.Pos.AsBlockPos, day, TraderArchetype(live),
            live.Inventory.GetTraderAssets(), Config);
        SyncCash(live, cash);
        return cash;
    }

    private static void SyncCash(EntityTradingHumanoid? live, TraderCash cash)
    {
        if (live?.Inventory == null) return;
        int delta = cash.Balance - live.Inventory.GetTraderAssets();
        if (delta > 0) live.Inventory.GiveToTrader(delta);
        if (delta < 0) live.Inventory.DeductFromTrader(-delta);
    }

    private void ReconcileSlot(EntityTradingHumanoid trader, ItemSlotTrade slot, int index)
    {
        if (slot.Itemstack?.Collectible?.Code == null || slot.TradeItem == null) return;
        int stock = Directory.ReconcileStock(trader.EntityId, _sapi!.World.Calendar.TotalDays, index,
            slot.Itemstack.Collectible.Code.ToString(), slot.Itemstack.StackSize, slot.TradeItem.Stock);
        if (stock == slot.TradeItem.Stock) return;
        slot.TradeItem.Stock = stock;
        slot.MarkDirty();
    }

    private MarketSession MarketSessionFor(EntityTradingHumanoid? trader, KnownTraderRecord? rec,
        InventoryGeneric? sellInv = null, string uid = "")
    {
        var world = _sapi!.World;
        double day = world.Calendar.TotalDays;
        long id = trader?.EntityId ?? rec!.EntityId;
        BlockPos pos = trader?.Pos.AsBlockPos ?? rec!.Position;
        string season = world.BlockAccessor.GetClimateAt(pos) == null ? "" : world.Calendar.GetSeason(pos).ToString();
        double rotation = trader == null ? rec!.NextRefreshTotalDays : day + Math.Max(0, trader.NextRefreshTotalDays());
        var cash = ResolveCash(trader, rec);
        Saturation.ScheduleRotation(id, rotation);
        var session = new MarketSession(Saturation, Valuations, Affinities, SaturationGroups,
            SaturationCaps, CapLedger, Config, uid, pos, season, new()
            {
                EntityId = id, Protocol = TradeReview.Protocol, Revision = _settingsRevision + _marketRevisions.GetValueOrDefault(id),
                TraderName = trader?.GetName() ?? rec?.TraderName ?? "",
                Archetype = trader == null ? rec!.Archetype : TraderArchetype(trader),
                TraderMoney = cash.Balance, CurrentTotalDays = day,
                NextRefreshTotalDays = rotation,
                EconomyModeCode = Config.EconomyMode.ToString()
            });
        if (trader == null)
        {
            foreach (var wanted in rec!.WantedItems)
                if (ResolveServerStack(wanted.StackBytes, wanted.ItemCode, 0) is { } stack)
                    session.Want(new() { ItemCode = wanted.ItemCode, StackBytes = wanted.StackBytes,
                        DisplayName = wanted.DisplayName }, stack, Condition(stack, out _));
            foreach (var entry in rec.SellingOffers)
                if (entry.SellingSlotIndex < 1000 && day < rec.NextRefreshTotalDays
                    && ResolveServerStack(entry.StackBytes, entry.ItemCode, entry.StackSize) is { } stack)
                    session.Offer(new() { ItemCode = entry.ItemCode, StackBytes = entry.StackBytes,
                        DisplayName = entry.DisplayName, SellingSlotIndex = entry.SellingSlotIndex,
                        StackSize = entry.StackSize, Stock = entry.Stock, RawUnitPrice = entry.RawUnitPrice },
                        stack, Condition(stack, out _));
        }
        else
        {
            foreach (var slot in trader.Inventory.BuyingSlots)
            {
                if (slot?.Itemstack is not { } stack || stack.Collectible?.Code == null) continue;
                session.Want(new() { ItemCode = stack.Collectible.Code.ToString(), DisplayName = stack.GetName(),
                    StackBytes = stack.ToBytes() }, stack, Condition(stack, out _));
            }
            for (int i = 0; i < trader.Inventory.SellingSlots.Length; i++)
            {
                ItemSlotTrade slot = trader.Inventory.SellingSlots[i];
                if (slot?.Itemstack?.Collectible?.Code == null || slot.TradeItem == null) continue;
                ReconcileSlot(trader, slot, i);
                session.Offer(new()
                {
                    SellingSlotIndex = i,
                    ItemCode = slot.Itemstack.Collectible.Code.ToString(),
                    DisplayName = slot.Itemstack.GetName(),
                    StackSize = slot.Itemstack.StackSize,
                    Stock = slot.TradeItem.Stock,
                    RawUnitPrice = (double)slot.TradeItem.Price / Math.Max(1, slot.Itemstack.StackSize),
                    StackBytes = slot.Itemstack.ToBytes()
                }, slot.Itemstack, Condition(slot.Itemstack, out _));
            }
        }
        foreach (var lot in Saturation.Market(id).Shelf)
            if (ResolveServerStack(lot.Bytes, lot.Code, 1) is { } stack)
                session.Offer(new() { ItemCode = lot.Code, DisplayName = stack.GetName(), StackSize = 1,
                    Stock = lot.Stock, StackBytes = lot.Bytes, SellingSlotIndex = lot.Slot, RawUnitPrice = lot.Anchor,
                    Expires = lot.Expires }, stack, Condition(stack, out _));
        if (sellInv != null)
            for (int i = 0; i < sellInv.Count; i++)
                if (sellInv[i].Itemstack is { } stack)
                    session.Sell(i, stack, Condition(stack, out var display), display);
        return session;

        double Condition(ItemStack stack, out bool display)
        {
            display = false;
            try
            {
                var transitions = stack.Collectible.GetTransitionableProperties(world, stack, null);
                if (transitions is not { Length: > 0 })
                {
                    display = true;
                    return 1;
                }
                if (!transitions.Any(t => t.Type == EnumTransitionType.Perish)) return 1;
                var copy = new DummySlot(stack.Clone());
                var state = stack.Collectible.UpdateAndGetTransitionState(world, copy, EnumTransitionType.Perish);
                return state == null || copy.Itemstack?.Collectible != stack.Collectible
                    ? 0 : Math.Clamp(1 - state.TransitionLevel, 0, 1);
            }
            catch (Exception) { return 0; }
        }
    }

    private static string TraderArchetype(EntityTradingHumanoid trader) =>
        trader.Variant?["type"]
            ?? trader.Code?.Path?.Split('-').ElementAtOrDefault(2)
            ?? "unknown";

    private static KnownTraderRecord ToKnownRecord(EntityTradingHumanoid trader, TraderStateSyncPacket state)
    {
        return new KnownTraderRecord
        {
            EntityId = state.EntityId,
            TraderName = state.TraderName,
            Archetype = state.Archetype,
            Position = trader.Pos.AsBlockPos,
            ExactPosition = [trader.Pos.XYZ.X, trader.Pos.XYZ.Y, trader.Pos.XYZ.Z],
            LastSeenTotalDays = state.CurrentTotalDays,
            NextRefreshTotalDays = state.NextRefreshTotalDays,
            TraderMoney = state.TraderMoney,
            Progress = state.Progress,
            TraderRewardBonusPct = state.TraderRewardBonusPct,
            WantedItems = state.WantedItems,
            SellingOffers = state.SellingOffers
        };
    }

    private void OnClientTraderState(TraderStateSyncPacket packet)
    {
        _tradeDialog?.UpdateState(packet);
        if (_tradeDialog != null && !_tradeDialog.IsOpened())
        {
            _tradeDialog.TryOpen();
        }
    }

    private void OnClientConfigReloaded(ConfigReloadedNotifyPacket _)
    {
        if (_directoryDialog != null && _directoryDialog.IsOpened())
        {
            _clientChannel?.SendPacket(new DirectoryOpenRequestPacket());
        }
    }

    private void OnClientTradeResponse(TradeResponsePacket packet)
    {
        string msg = !string.IsNullOrEmpty(packet.MessageKey)
            ? ComerciantesLang.Get(packet.MessageKey, packet.MessageArgs.Cast<object>().ToArray())
            : string.Empty;

        if (packet.UpdatedState != null)
        {
            _tradeDialog?.UpdateState(packet.UpdatedState, msg, !packet.Success && packet.UpdatedState.OperationId == 0, packet.Success);
        }
        else if (!string.IsNullOrEmpty(msg))
        {
            _tradeDialog?.SetStatusMessage(msg, !packet.Success);
        }
    }

    private void OnClientSellQuoteResponse(SellSlotQuoteResponsePacket packet)
    {
        if (packet.State != null) _tradeDialog?.RefreshCalendar(packet.State);
        else _tradeDialog?.UpdateSellQuotes(packet.EntityId, packet.SellSlotQuotes);
    }

    private void OnClientDirectorySync(KnownTradersSyncPacket packet)
    {
#if SERAPH_INSTRUMENTATION
        var probe = Modules.Diagnostics.Probe.For(_capi!, "traders.client");
        probe.Count("known", packet.Traders.Count);
        using var timing = probe.Time("directory.ms");
#endif
        if (_diagnostics.Enabled) _diagnostics.Log("Directory", "received traders={0} live={1}", packet.Traders.Count, packet.IsLiveSyncMode);
        _directoryDialog?.UpdateData(packet);
        if (_directoryDialog != null && !_directoryDialog.IsOpened())
        {
            _directoryDialog.TryOpen();
        }
    }

    public override void Dispose()
    {
        SettingsEvents.Committed -= OnSettingsCommitted;
        if (_sapi != null)
        {
            _sapi.Event.OnEntityDespawn -= OnTraderDespawn;
            _sapi.Event.OnEntityLoaded -= OnTraderLoaded;
        }
        if (_capi != null && _onClientLevelFinalize != null)
        {
            _capi.Event.LevelFinalize -= _onClientLevelFinalize;
        }
        _harmony?.UnpatchAll(HarmonyId);
        base.Dispose();
    }
}
