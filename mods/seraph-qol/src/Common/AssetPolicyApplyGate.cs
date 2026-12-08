using Vintagestory.API.Client;
using Vintagestory.API.Common;

namespace SeraphQoL.Common;

/// <summary>
/// En single-player el servidor integrado comparte las instancias de CollectibleObject con el cliente.
/// Si ambos lados aplican la politica, el cliente captura valores ya modificados como base y los
/// vuelve a multiplicar. Solo el servidor debe aplicar politicas de assets en ese caso.
/// </summary>
internal static class AssetPolicyApplyGate
{
    public static bool ShouldSkip(bool isClient, bool isSinglePlayer) => isClient && isSinglePlayer;

    public static bool ShouldSkip(ICoreAPI api) => api is ICoreClientAPI { IsSinglePlayer: true };
}
