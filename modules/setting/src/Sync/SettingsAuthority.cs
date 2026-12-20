using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Modules.Setting;

// Owned by the world thread. Replay entries contain outcomes, never a previous player's snapshot.
internal sealed class SettingsAuthority
{
    internal const int Protocol = 2;
    internal string Session { get; } = Guid.NewGuid().ToString("N");
    internal Action<string>? Trace { get; set; }
    internal sealed record Outcome(bool Success, string Error = "");
    private readonly Dictionary<(string Author, string Mod, string Id), (string Body, Outcome Result)> _results = new();
    private readonly Queue<(string Author, string Mod, string Id)> _order = new();
    private readonly Dictionary<string, (long Start, int Count)> _rates = new();

    internal bool Allow(string author)
    {
        long now = System.Environment.TickCount64;
        if (!_rates.TryGetValue(author, out var rate) || now - rate.Start >= 1000) rate = (now, 0);
        if (rate.Count >= 12) return false;
        if (_rates.Count >= 1024) _rates.Remove(_rates.Keys.First());
        _rates[author] = (rate.Start, rate.Count + 1);
        return true;
    }

    internal Outcome Query(string author, string mod, string id) =>
        _results.TryGetValue((author, mod, id), out var entry) ? entry.Result : new(false, "unknown");

    internal Outcome Commit(SettingsWorkspace ws, string author, bool admin, SettingsCommitRequestPacket packet)
    {
        if (!admin) return new(false, "denied");
        if (packet.Protocol != Protocol || packet.Session != Session || packet.Schema != ws.SchemaVersion
            || packet.ModId != ws.ModId || !Guid.TryParseExact(packet.Id, "N", out _)
            || packet.Json is not { Length: > 0 and <= 65536 } || packet.Promote is not { Length: <= 256 }
            || ws.IsMultiplayer && packet.Promote.Length != 0) return new(false, "incompatible");
        var key = (author, packet.ModId, packet.Id);
        string body = JsonConvert.SerializeObject(packet);
        if (_results.TryGetValue(key, out var previous))
            return previous.Body == body ? previous.Result : new(false, "invalid");
        var started = System.Environment.TickCount64;
        Outcome outcome = new(false, "conflict");
        int count = 0;
        string groups = "";
        if (packet.Revision == ws.ServerVersion)
        {
            try
            {
                using var reader = new JsonTextReader(new StringReader(packet.Json)) { MaxDepth = 12 };
                var patch = JObject.Load(reader, new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
                count = patch.Count;
                if (count is < 1 or > 512 || reader.Read()) throw new JsonException();
                groups = string.Join(",", ws.AllDescriptors.Where(d => patch.ContainsKey(d.JsonKey))
                    .Select(d => d.SectionId).Distinct());
                var result = ws.CommitServerSettings(patch, true, packet.Promote);
                outcome = new(result.Success, result.Success ? "" : ws.Blocked ? "blocked"
                    : SettingsApplication.PublicError(result.Error));
            }
            catch (InvalidOperationException ex) { outcome = new(false, ws.Blocked ? "blocked" : SettingsApplication.PublicError(ex.Message)); }
            catch (Exception) { outcome = new(false, ws.Blocked ? "blocked" : "invalid"); }
        }
        if (_order.Count >= 128) _results.Remove(_order.Dequeue());
        _order.Enqueue(key);
        _results[key] = (body, outcome);
        Trace?.Invoke($"server mod={ws.ModId} id={packet.Id} rev={packet.Revision}->{ws.ServerVersion} keys={count} groups={groups} ms={System.Environment.TickCount64-started} result={(outcome.Success ? "ok" : outcome.Error)}");
        return outcome;
    }
}
