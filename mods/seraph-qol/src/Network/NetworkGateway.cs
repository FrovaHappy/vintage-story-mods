using SeraphQoL.Common;
using Vintagestory.API.Client;
using Vintagestory.API.Server;

namespace SeraphQoL.Network;

/// <summary>
/// Centralizes channel registration, packet types and request throttling.
/// </summary>
public sealed class NetworkGateway
{
    public const string ChannelName = "seraphqol";

    public PlayerRequestThrottle Throttle { get; } = new();

    public IServerNetworkChannel RegisterServer(ICoreServerAPI api)
    {
        return api.Network.RegisterChannel(ChannelName)
            .RegisterMessageType<ServerPolicySyncPacket>()
            .RegisterMessageType<SortInventoryPacket>()
            .RegisterMessageType<QuickStorePacket>()
            .RegisterMessageType<StoreNearbyPacket>()
            .RegisterMessageType<UpdateFavoritePacket>()
            .RegisterMessageType<UpdateLockedSlotsPacket>()
            .RegisterMessageType<PlayerStateSyncPacket>()
            .RegisterMessageType<RemeshContainersPacket>()
            .RegisterMessageType<HotbarRefillPacket>()
            .RegisterMessageType<SwapSlotsPacket>()
            .RegisterMessageType<ProjectileWaypointPacket>()
            .RegisterMessageType<RequestAlloyScanPacket>()
            .RegisterMessageType<AlloyScanResultPacket>()
            .RegisterMessageType<AlloyDepositPacket>()
            .RegisterMessageType<AlloyDepositResultPacket>()
            .RegisterMessageType<RequestBloomeryScanPacket>()
            .RegisterMessageType<BloomeryScanResultPacket>()
            .RegisterMessageType<BloomeryClosePacket>()
            .RegisterMessageType<BloomeryExtinguishPacket>()
            .RegisterMessageType<RequestHandbookScanPacket>()
            .RegisterMessageType<HandbookScanResultPacket>()
            .RegisterMessageType<HandbookFillGridPacket>()
            .RegisterMessageType<HandbookFillResultPacket>()
            .RegisterMessageType<AutoLootCompletedPacket>()
            .RegisterMessageType<SettingsCommitRequest>()
            .RegisterMessageType<ServerSettingsPreviewPacket>();
    }

    public IClientNetworkChannel RegisterClient(ICoreClientAPI api)
    {
        return api.Network.RegisterChannel(ChannelName)
            .RegisterMessageType<ServerPolicySyncPacket>()
            .RegisterMessageType<SortInventoryPacket>()
            .RegisterMessageType<QuickStorePacket>()
            .RegisterMessageType<StoreNearbyPacket>()
            .RegisterMessageType<UpdateFavoritePacket>()
            .RegisterMessageType<UpdateLockedSlotsPacket>()
            .RegisterMessageType<PlayerStateSyncPacket>()
            .RegisterMessageType<RemeshContainersPacket>()
            .RegisterMessageType<HotbarRefillPacket>()
            .RegisterMessageType<SwapSlotsPacket>()
            .RegisterMessageType<ProjectileWaypointPacket>()
            .RegisterMessageType<RequestAlloyScanPacket>()
            .RegisterMessageType<AlloyScanResultPacket>()
            .RegisterMessageType<AlloyDepositPacket>()
            .RegisterMessageType<AlloyDepositResultPacket>()
            .RegisterMessageType<RequestBloomeryScanPacket>()
            .RegisterMessageType<BloomeryScanResultPacket>()
            .RegisterMessageType<BloomeryClosePacket>()
            .RegisterMessageType<BloomeryExtinguishPacket>()
            .RegisterMessageType<RequestHandbookScanPacket>()
            .RegisterMessageType<HandbookScanResultPacket>()
            .RegisterMessageType<HandbookFillGridPacket>()
            .RegisterMessageType<HandbookFillResultPacket>()
            .RegisterMessageType<AutoLootCompletedPacket>()
            .RegisterMessageType<SettingsCommitRequest>()
            .RegisterMessageType<ServerSettingsPreviewPacket>();
    }
}
