using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Modules.Setting;

internal sealed record ProfileChange(string Id, JToken Before, JToken After);
internal sealed record ProfilePlan(string Document, SettingAuthority Authority, long Revision,
    List<ProfileChange> Changes, string? Error = null);

public sealed partial class SettingsDraft
{
    internal IEnumerable<SettingDescriptor> ProfileFields(SettingAuthority authority) =>
        _workspace.VisibleDescriptors.Where(d => d.Authority == authority && !_workspace.IsSettingReadOnly(d));

    internal string ExportSettings(SettingAuthority authority)
    {
        var values = new JObject();
        foreach (var d in ProfileFields(authority))
            values[d.EffectiveId] = Values[d.EffectiveId];
        return new JObject
        {
            ["format"] = 1, ["mod"] = _workspace.ModId, ["schema"] = _workspace.ProfileSchema,
            ["authority"] = authority.ToString(), ["values"] = values
        }.ToString(Formatting.Indented, []);
    }

    private static bool Compatible(SettingDescriptor field, JToken token) => field.PrimitiveKind switch
    {
        SettingPrimitiveKind.Bool => token.Type == JTokenType.Boolean,
        SettingPrimitiveKind.Int => token.Type == JTokenType.Integer,
        SettingPrimitiveKind.Float => token.Type is JTokenType.Integer or JTokenType.Float && double.IsFinite(token.Value<double>()),
        SettingPrimitiveKind.StringList or SettingPrimitiveKind.StringSet =>
            token is JArray array && array.All(t => t.Type == JTokenType.String),
        SettingPrimitiveKind.Codec => field.Editor is { } editor && new JsonEditSession(editor, token).Validate(),
        _ => token.Type == JTokenType.String
    };

    internal ProfilePlan Profile(string document, SettingAuthority authority)
    {
        long revision = _workspace.ServerVersion;
        ProfilePlan Invalid(string key) => new(document, authority, revision, [], key);
        string key = "JSON";
        try
        {
            if (document.Length > JsonEditSession.MaxChars) return Invalid(key);
            using var strict = System.Text.Json.JsonDocument.Parse(document, new() { MaxDepth = 12 });
            using var reader = new JsonTextReader(new StringReader(document)) { DateParseHandling = DateParseHandling.None };
            var doc = JObject.Load(reader, new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
            if (!JToken.DeepEquals(doc["format"], new JValue(1))) return Invalid("format");
            if (!JToken.DeepEquals(doc["schema"], new JValue(_workspace.ProfileSchema))) return Invalid("schema");
            if (!JToken.DeepEquals(doc["mod"], new JValue(_workspace.ModId))) return Invalid("mod");
            if (!JToken.DeepEquals(doc["authority"], new JValue(authority.ToString()))) return Invalid("authority");
            if (doc.Count != 5 || doc["values"] is not JObject values || values.Count == 0) return Invalid("values");
            var fields = ProfileFields(authority).ToDictionary(d => d.EffectiveId);
            var candidate = new SettingsDraft(_workspace);
            foreach (var pair in Values) candidate.Values[pair.Key] = pair.Value.DeepClone();
            foreach (var p in values.Properties())
            {
                key = p.Name;
                if (!fields.TryGetValue(key, out var field) || !Compatible(field, p.Value)
                    || !field.TryNormalize(new(p.Value), out var normalized) || normalized.Token == null)
                    return Invalid(key);
                candidate.Values[key] = normalized.Token.DeepClone();
            }
            _workspace.NormalizeDraft(candidate, null);
            var changes = new List<ProfileChange>();
            foreach (var (id, value) in candidate.Values)
            {
                if (JToken.DeepEquals(value, Values[id])) continue;
                // A partial profile must never silently reset a related, omitted field.
                if (values[id] == null || !fields.ContainsKey(id)) return Invalid(id);
                changes.Add(new(id, Values[id].DeepClone(), value.DeepClone()));
            }
            return new(document, authority, revision, changes);
        }
        catch (Exception ex) when (ex is JsonException or System.Text.Json.JsonException or FormatException
            or ArgumentException or InvalidOperationException or OverflowException or InvalidCastException)
        {
            return Invalid(key);
        }
    }

    internal bool ApplyProfile(ProfilePlan plan)
    {
        if (plan.Error != null || plan.Revision != _workspace.ServerVersion || _workspace.Blocked) return false;
        var next = Profile(plan.Document, plan.Authority);
        if (next.Error != null || next.Changes.Count != plan.Changes.Count ||
            next.Changes.Zip(plan.Changes).Any(p => p.First.Id != p.Second.Id ||
                !JToken.DeepEquals(p.First.Before, p.Second.Before) || !JToken.DeepEquals(p.First.After, p.Second.After))) return false;
        return Change(() =>
        {
            foreach (var c in next.Changes)
            {
                Values[c.Id] = c.After;
                Inherited.Remove(c.Id);
                Conflicts.Remove(c.Id);
            }
            return true;
        });
    }
}
