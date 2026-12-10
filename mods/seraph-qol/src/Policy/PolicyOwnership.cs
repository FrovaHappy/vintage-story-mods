using Vintagestory.API.Client;
using Vintagestory.API.Common;

namespace SeraphQoL.Policy;

/// <summary>
/// Identifies which process instance owns shared asset policy application.
/// </summary>
public enum PolicyOwnership
{
    Server,
    DedicatedClient,
    SinglePlayerClient
}

/// <summary>
/// Single source of truth for deciding who may apply asset policies.
/// </summary>
public static class PolicyOwnershipResolver
{
    public static PolicyOwnership Resolve(bool isClient, bool isSinglePlayer)
    {
        if (!isClient) return PolicyOwnership.Server;
        return isSinglePlayer
            ? PolicyOwnership.SinglePlayerClient
            : PolicyOwnership.DedicatedClient;
    }

    public static PolicyOwnership Resolve(ICoreAPI api) =>
        Resolve(api is ICoreClientAPI, api is ICoreClientAPI { IsSinglePlayer: true });

    public static bool ShouldApplyAssetPolicy(PolicyOwnership ownership) =>
        ownership is PolicyOwnership.Server or PolicyOwnership.DedicatedClient;
}
