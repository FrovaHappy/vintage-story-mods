namespace SeraphQoL.Inventory;

/// <summary>
/// Hard limits applied to server-side inventory requests before any world access or mutation.
/// </summary>
public static class ServerRequestLimits
{
    public const double MaxContainerInteractionDistance = 6.5;
    public const int MaxInventoryIdLength = 256;
    public const int MaxHandbookCandidates = 32;
    public const int MaxHandbookIngredientHints = 9;
    public const int MaxCodeLength = 128;
}
