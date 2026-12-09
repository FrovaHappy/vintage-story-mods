namespace SeraphQoL.Client;

public enum ItemActivityActivation
{
    Activate,
    AlreadyActive,
    Deactivate,
    StayInactive
}

/// <summary>
/// Pure activation gate for <see cref="ItemActivityMonitor"/>. Deciding from the configured
/// enabled flag and the current activation state keeps repeated initialization (player spawn,
/// config saves) from re-subscribing handlers or resetting state.
/// </summary>
internal static class ItemActivityActivationGate
{
    public static ItemActivityActivation Decide(bool enabled, bool isActive)
    {
        if (enabled)
        {
            return isActive ? ItemActivityActivation.AlreadyActive : ItemActivityActivation.Activate;
        }

        return isActive ? ItemActivityActivation.Deactivate : ItemActivityActivation.StayInactive;
    }
}
