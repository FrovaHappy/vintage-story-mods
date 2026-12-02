namespace SeraphQoL.Common;

/// <summary>
/// Small fixed-window throttle for server-side player requests. Pure and clock-injected for testing.
/// </summary>
public sealed class PlayerRequestThrottle
{
    private readonly Dictionary<string, long> _lastAccepted = new(StringComparer.Ordinal);

    public bool TryAcquire(string? playerUid, string? action, long nowMs, int minIntervalMs)
    {
        if (string.IsNullOrWhiteSpace(playerUid) || string.IsNullOrWhiteSpace(action))
        {
            return false;
        }

        if (minIntervalMs <= 0)
        {
            return true;
        }

        string key = playerUid + "\0" + action;
        if (_lastAccepted.TryGetValue(key, out long lastAccepted)
            && nowMs >= lastAccepted
            && nowMs - lastAccepted < minIntervalMs)
        {
            return false;
        }

        _lastAccepted[key] = nowMs;
        return true;
    }

    public void ClearPlayer(string? playerUid)
    {
        if (string.IsNullOrWhiteSpace(playerUid)) return;

        string prefix = playerUid + "\0";
        var keys = new List<string>();
        foreach (string key in _lastAccepted.Keys)
        {
            if (key.StartsWith(prefix, StringComparison.Ordinal))
            {
                keys.Add(key);
            }
        }

        foreach (string key in keys)
        {
            _lastAccepted.Remove(key);
        }
    }
}
