using System.Globalization;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Server;

namespace Modules.Utils;

/// <summary>
/// Centralized and reusable debug logging service across client and server.
/// Supports logger output, formatted strings, in-game chat broadcasts, and runtime toggles.
/// </summary>
public static class ModDebug
{
    private static ICoreClientAPI? _capi;
    private static ILogger? _logger;
    private static string _modName = "Mod";
    private static readonly Dictionary<string, long> ThrottleTimestamps = new(StringComparer.Ordinal);
    private static readonly object ThrottleLock = new();

    /// <summary>Global toggle for debug mode across all modules.</summary>
    public static bool Enabled { get; set; } = false;

    /// <summary>Whether debug messages should also be echoed to client chat.</summary>
    public static bool EchoToChat { get; set; } = true;

    /// <summary>Action handler for custom sinks (e.g. unit tests or UI log drawers).</summary>
    public static Action<string, string>? OnLogMessage { get; set; }

    public static void InitializeClient(ICoreClientAPI capi, string modName, bool enabled = false, bool echoToChat = true)
    {
        _capi = capi;
        _logger = capi.Logger;
        _modName = string.IsNullOrWhiteSpace(modName) ? "Mod" : modName;
        Enabled = enabled;
        EchoToChat = echoToChat;
    }

    public static void InitializeServer(ICoreServerAPI sapi, string modName, bool enabled = false)
    {
        _logger = sapi.Logger;
        _modName = string.IsNullOrWhiteSpace(modName) ? "Mod" : modName;
        Enabled = enabled;
    }

    public static void Reset()
    {
        _capi = null;
        _logger = null;
        _modName = "Mod";
        Enabled = false;
        EchoToChat = true;
        OnLogMessage = null;
        lock (ThrottleLock)
        {
            ThrottleTimestamps.Clear();
        }
    }

    /// <summary>
    /// Emits a debug message if debug mode is enabled, optionally echoing it to client chat.
    /// </summary>
    public static void Log(string category, string message, bool echoToChat = true)
    {
        if (!Enabled) return;

        string formatted = $"[{_modName}:{category}] {message}";

        if (_logger != null)
        {
            _logger.Notification(formatted);
        }

        OnLogMessage?.Invoke(category, message);

        if (echoToChat && EchoToChat && _capi?.World?.Player != null)
        {
            _capi.ShowChatMessage($"<font color=\"#ffb050\">[{_modName} Debug]</font> <font color=\"#e0e0e0\">[{category}]</font> {message}");
        }
    }

    /// <summary>
    /// Emits a formatted debug message if debug mode is enabled.
    /// </summary>
    public static void Log(string category, string format, params object[] args)
    {
        if (!Enabled) return;
        string message = string.Format(CultureInfo.InvariantCulture, format, args);
        Log(category, message);
    }

    public static void LogThrottled(string category, string key, long intervalMs, string format, params object[] args)
    {
        LogThrottledAt(category, key, intervalMs, Environment.TickCount64, format, args);
    }

    internal static bool LogThrottledAt(
        string category,
        string key,
        long intervalMs,
        long nowMs,
        string format,
        params object[] args)
    {
        if (!Enabled) return false;

        string throttleKey = string.Concat(category, "\0", key);
        long safeIntervalMs = Math.Max(0, intervalMs);
        lock (ThrottleLock)
        {
            if (ThrottleTimestamps.TryGetValue(throttleKey, out long previousMs)
                && nowMs >= previousMs
                && nowMs - previousMs < safeIntervalMs)
            {
                return false;
            }

            ThrottleTimestamps[throttleKey] = nowMs;
        }

        string message = string.Format(CultureInfo.InvariantCulture, format, args);
        Log(category, message, echoToChat: false);
        return true;
    }

    public static void LogWarning(string category, string format, params object[] args)
    {
        if (!Enabled) return;
        string message = string.Format(CultureInfo.InvariantCulture, format, args);
        Log(category, $"WARN {message}", echoToChat: true);
    }

    public static void LogPerf(string category, string operation, double elapsedMs, string details)
    {
        if (!Enabled) return;
        string message = string.Format(
            CultureInfo.InvariantCulture,
            "PERF {0}={1:0.00}ms {2}",
            operation,
            elapsedMs,
            details);
        Log(category, message, echoToChat: false);
    }

    /// <summary>
    /// Emits a debug message to a specific server player and the logger if debug mode is enabled.
    /// </summary>
    public static void LogToPlayer(IServerPlayer? player, string category, string message)
    {
        if (!Enabled) return;

        string formatted = $"[{_modName}:{category}] {message}";

        if (_logger != null)
        {
            _logger.Notification(formatted);
        }

        OnLogMessage?.Invoke(category, message);

        player?.SendMessage(
            GlobalConstants.GeneralChatGroup,
            $"[{_modName} DEBUG] {message}",
            EnumChatType.Notification);
    }
}
