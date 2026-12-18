using System.Globalization;
using Vintagestory.API.Common;

namespace Modules.Utils;

/// <summary>One diagnostic stream per mod and side. Only the startup overrides are latched.</summary>
public sealed class ModDebug
{
    private readonly string _name;
    private readonly Func<bool> _configured;
    private readonly Action<string> _debug;
    private readonly Action<string> _warning;
    private readonly bool _development;
    private readonly Dictionary<(string Category, string Key), long> _lastLog = new();

    public static ModDebug Create(ILogger logger, string name, Func<bool> configured, string? legacyVariable = null) =>
        new(name, configured, message => logger.Debug("{0}", message), message => logger.Warning("{0}", message),
            Environment.GetEnvironmentVariable("VSMODS_DEV_MODE"),
            legacyVariable == null ? null : Environment.GetEnvironmentVariable(legacyVariable));

    internal ModDebug(string name, Func<bool> configured, Action<string> debug, Action<string> warning,
        string? development = null, string? legacy = null)
    {
        _name = name;
        _configured = configured;
        _debug = debug;
        _warning = warning;
        _development = development == "1" || legacy == "1";
    }

    public bool Enabled => _development || _configured();

    public void Log(string category, string format, params object[] args)
    {
        if (Enabled) _debug(Format(category, format, args));
    }

    public void LogWarning(string category, string format, params object[] args)
    {
        if (Enabled) _warning(Format(category, format, args));
    }

    public void LogThrottled(string category, string key, long intervalMs, string message) =>
        LogThrottledAt(category, key, intervalMs, Environment.TickCount64, message);

    internal bool LogThrottledAt(string category, string key, long intervalMs, long nowMs, string message)
    {
        if (!Enabled) return false;
        var id = (category, key);
        if (_lastLog.TryGetValue(id, out long last) && nowMs - last < intervalMs) return false;
        _lastLog[id] = nowMs;
        _debug($"[{_name}:{category}] {message}");
        return true;
    }

    private string Format(string category, string format, object[] args)
    {
        string message = args.Length == 0 ? format : string.Format(CultureInfo.InvariantCulture, format, args);
        return $"[{_name}:{category}] {message}";
    }
}
