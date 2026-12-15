using System.Reflection;

namespace Modules.Setting;

/// <summary>
/// Process-wide coordinator for copies of the shared settings module compiled into multiple mods.
/// All state stored in AppDomain data uses only BCL types so distinct mod assemblies can coordinate.
/// The candidate with the highest module implementation version (then mod version) becomes host
/// per API side; the host owns UI/network while other copies expose providers via a JSON bridge.
/// </summary>
public static class SettingModuleHub
{
    private const string HubKey = "SeraphSettingLib.Hub.v1";

    public sealed class Candidate
    {
        public required object Host { get; init; }
        public required string ModId { get; init; }
        public required string ModuleVersion { get; init; }
        public required string ModVersion { get; init; }
        public string Side { get; init; } = "Unknown";
    }

    private static Dictionary<string, object> GetHub()
    {
        lock (AppDomain.CurrentDomain)
        {
            if (AppDomain.CurrentDomain.GetData(HubKey) is Dictionary<string, object> existing) return existing;
            var created = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
            AppDomain.CurrentDomain.SetData(HubKey, created);
            return created;
        }
    }

    public static void RegisterCandidate(object host, string modId, string moduleVersion, string modVersion, string side = "Unknown")
    {
        lock (AppDomain.CurrentDomain)
        {
            Dictionary<string, object> hub = GetHub();
            List<Dictionary<string, object>> list = GetEntries(hub);
            Dictionary<string, object>? entry = list.FirstOrDefault(e => ReferenceEquals(e["Host"], host));
            if (entry == null)
            {
                entry = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase)
                {
                    ["Host"] = host,
                    ["ModId"] = modId,
                    ["ModuleVersion"] = moduleVersion,
                    ["ModVersion"] = modVersion,
                    ["Side"] = side
                };
                list.Add(entry);
            }
            else
            {
                if (!string.IsNullOrWhiteSpace(modId)) entry["ModId"] = modId;
                if (!string.IsNullOrWhiteSpace(moduleVersion)) entry["ModuleVersion"] = moduleVersion;
                if (!string.IsNullOrWhiteSpace(modVersion)) entry["ModVersion"] = modVersion;
                if (!string.IsNullOrWhiteSpace(side) && !string.Equals(side, "Unknown", StringComparison.OrdinalIgnoreCase))
                {
                    entry["Side"] = side;
                }
            }
        }
    }

    public static void UnregisterCandidate(object host)
    {
        lock (AppDomain.CurrentDomain)
        {
            Dictionary<string, object> hub = GetHub();
            List<Dictionary<string, object>> list = GetEntries(hub);
            list.RemoveAll(e => ReferenceEquals(e["Host"], host));
        }
    }

    internal static void ResetForTests()
    {
        lock (AppDomain.CurrentDomain)
        {
            Dictionary<string, object> hub = GetHub();
            GetEntries(hub).Clear();
        }
    }

    public static IReadOnlyList<Candidate> GetCandidates()
    {
        lock (AppDomain.CurrentDomain)
        {
            List<Dictionary<string, object>> list = GetEntries(GetHub());
            return list.Select(e => new Candidate
            {
                Host = (object)e["Host"],
                ModId = (string)e["ModId"],
                ModuleVersion = (string)e["ModuleVersion"],
                ModVersion = (string)e["ModVersion"],
                Side = e.TryGetValue("Side", out object? side) ? (string)side : "Unknown"
            }).ToList();
        }
    }

    public static Candidate? SelectActiveCandidate(string? side = null)
    {
        List<Candidate> candidates = GetCandidates()
            .Where(c => side == null || string.Equals(c.Side, side, StringComparison.OrdinalIgnoreCase))
            .ToList();
        Candidate? best = null;
        foreach (Candidate candidate in candidates)
        {
            if (best == null || CompareCandidates(candidate, best) > 0) best = candidate;
        }
        return best;
    }

    public static bool IsActiveHost(object host)
    {
        Candidate? self = GetCandidates().FirstOrDefault(c => ReferenceEquals(c.Host, host));
        if (self == null) return false;
        return ReferenceEquals(SelectActiveCandidate(self.Side)?.Host, host);
    }

    public static object? GetActiveHost(object host)
    {
        Candidate? self = GetCandidates().FirstOrDefault(c => ReferenceEquals(c.Host, host));
        return self == null ? null : SelectActiveCandidate(self.Side)?.Host;
    }

    public static object? GetActiveHost() => SelectActiveCandidate()?.Host;

    public static IReadOnlyList<object> GetOtherHosts(object host)
    {
        Candidate? self = GetCandidates().FirstOrDefault(c => ReferenceEquals(c.Host, host));
        if (self == null) return Array.Empty<object>();
        return GetCandidates()
            .Where(c => !ReferenceEquals(c.Host, host) && string.Equals(c.Side, self.Side, StringComparison.OrdinalIgnoreCase))
            .Select(c => c.Host)
            .ToList();
    }

    private static int CompareCandidates(Candidate left, Candidate right)
    {
        int module = CompareVersionStrings(left.ModuleVersion, right.ModuleVersion);
        if (module != 0) return module;
        int mod = CompareVersionStrings(left.ModVersion, right.ModVersion);
        if (mod != 0) return mod;
        return string.Compare(left.ModId, right.ModId, StringComparison.OrdinalIgnoreCase);
    }

    private static int CompareVersionStrings(string left, string right)
    {
        Version? l = ParseVersion(left);
        Version? r = ParseVersion(right);
        if (l != null && r != null) return l.CompareTo(r);
        if (l != null) return 1;
        if (r != null) return -1;
        return string.Compare(left, right, StringComparison.OrdinalIgnoreCase);
    }

    private static Version? ParseVersion(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        string cleaned = value.Trim();
        int suffix = cleaned.IndexOfAny(['-', '+']);
        if (suffix >= 0) cleaned = cleaned[..suffix];
        return Version.TryParse(cleaned, out Version? parsed) ? parsed : null;
    }

    private static List<Dictionary<string, object>> GetEntries(Dictionary<string, object> hub)
    {
        if (hub.TryGetValue("Entries", out object? existing) && existing is List<Dictionary<string, object>> list) return list;
        var entries = new List<Dictionary<string, object>>();
        hub["Entries"] = entries;
        return entries;
    }

    /// <summary>Invokes a public instance bridge method on another module copy. Only BCL/JSON-string signatures are used.</summary>
    public static object? Invoke(object? target, string methodName, params object?[] args)
    {
        if (target == null) return null;
        try
        {
            MethodInfo? method = target.GetType()
                .GetMethods(BindingFlags.Public | BindingFlags.Instance)
                .FirstOrDefault(m => m.Name == methodName && m.GetParameters().Length == args.Length);
            if (method == null)
            {
                SettingLog.Write("Settings", $"Missing settings bridge method '{methodName}'.");
                return null;
            }
            return method.Invoke(target, args);
        }
        catch (TargetInvocationException ex)
        {
            SettingLog.Write("Settings", $"Settings bridge '{methodName}' failed: {ex.InnerException?.Message ?? ex.Message}");
            return null;
        }
        catch (Exception ex)
        {
            SettingLog.Write("Settings", $"Settings bridge '{methodName}' failed: {ex.Message}");
            return null;
        }
    }

    public static T? Invoke<T>(object? target, string methodName, params object?[] args)
    {
        object? value = Invoke(target, methodName, args);
        return value is T typed ? typed : default;
    }
}
