using System.Globalization;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Strict = System.Text.Json;

namespace Modules.Setting;

public sealed record JsonField(string Kind)
{
    public bool PickCode { get; init; }
    public bool AllowPrefix { get; init; }
    public string? Label { get; init; }
    public string? Help { get; init; }
    public Dictionary<string, JsonField>? Fields { get; init; }
    public JsonField? Item { get; init; }
    public JToken? Template { get; init; }
    public string[]? Choices { get; init; }
    public int? Length { get; init; }
    public bool GroupByIndex { get; init; }
    public bool Optional { get; init; }
    public bool Nullable { get; init; }
    public double? Min { get; init; }
    public double? Max { get; init; }
    public bool ExclusiveMin { get; init; }

    internal static JsonField? Read(JToken? token)
    {
        try
        {
            var field = token?.ToObject<JsonField>();
            return field?.Supported(1) == true ? field : null;
        }
        catch (Exception e) when (e is JsonException or ArgumentException or FormatException or OverflowException)
        {
            return null;
        }
    }

    internal bool Supported(int depth = 1) => depth <= JsonEditSession.MaxDepth
        && (!GroupByIndex || Kind == "list" && Length > 0 && !Optional && !Nullable)
        && Kind switch
    {
        "object" => Fields != null && Fields.Values.All(f => f?.Supported(depth + 1) == true)
            && Fields.Values.Where(f => f.GroupByIndex).Select(f => f.Length).Distinct().Count() <= 1,
        "list" or "map" => Item?.Supported(depth + 1) == true
            && (Kind == "list" && Length >= 0 || Item.Template != null),
        "choice" => Choices is { Length: > 0 },
        "text" or "integer" or "number" or "boolean" => true,
        _ => false
    };
}

// Keep the last valid document separate from the draft while text is being edited.
internal sealed class JsonEditSession(JsonField schema, JToken source)
{
    internal const int MaxChars = 262144, MaxDepth = 10, MaxNodes = 16384;
    internal JToken Root { get; private set; } = source.DeepClone();
    internal string Formatted => JsonSyntax.Format(Root);
    internal string? Error { get; private set; }
    internal JToken? Problem { get; private set; }
    internal bool Dirty => !JToken.DeepEquals(source, Root);

    private bool Fail(JToken node, string message = "json-invalid")
    {
        Problem = node;
        Error = message;
        return false;
    }

    internal bool Load(string text)
    {
        if (text.Length > MaxChars) return Fail(Root, "json-limit");
        try
        {
            // Json.NET alone also accepts single quotes, trailing commas and comments.
            using var doc = Strict.JsonDocument.Parse(text, new() { MaxDepth = MaxDepth });
            using var reader = new JsonTextReader(new StringReader(text)) { DateParseHandling = DateParseHandling.None };
            var parsed = JToken.Load(reader, new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
            if (!Check(parsed)) return false;
            Root = parsed;
            return true;
        }
        catch (Strict.JsonException e) { return Fail(Root, $"{e.LineNumber + 1}:{e.BytePositionInLine + 1}"); }
        catch (JsonReaderException e) { return Fail(Root, $"{e.LineNumber}:{e.LinePosition}"); }
        catch (ArgumentException) { return Fail(Root); }
    }

    internal bool Validate() => Check(Root);

    private bool Check(JToken root)
    {
        Error = null;
        Problem = null;
        int count = 0;
        if (!Visit(root, schema, 1)) return false;
        return root.ToString(Formatting.Indented, []).Length <= MaxChars || Fail(root, "json-limit");

        bool Visit(JToken token, JsonField field, int depth)
        {
            if (++count > MaxNodes || depth > MaxDepth) return Fail(token, "json-limit");
            if (token.Type == JTokenType.Null && field.Nullable) return true;
            if (field.Kind == "list" && token is JArray list)
            {
                if (field.Length is int length && length != list.Count) return Fail(token);
                return list.All(child => Visit(child, field.Item!, depth + 1));
            }
            if (field.Kind is "map" or "object" && token is JObject obj)
            {
                var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var p in obj.Properties())
                {
                    if (string.IsNullOrWhiteSpace(p.Name) || !keys.Add(p.Name.Trim())) return Fail(p.Value, "json-key");
                    var child = field.Kind == "map" ? field.Item : field.Fields!.GetValueOrDefault(p.Name);
                    if (child == null) return Fail(p.Value);
                    if (!Visit(p.Value, child, depth + 1)) return false;
                }
                return field.Kind == "map" || field.Fields!.All(p => p.Value.Optional || obj.ContainsKey(p.Key)) || Fail(obj);
            }
            return Matches(token, field) || Fail(token);
        }
    }

    private static bool Matches(JToken token, JsonField field)
    {
        if (field.Kind == "text") return token.Type == JTokenType.String;
        if (field.Kind == "choice") return token.Type == JTokenType.String && field.Choices!.Contains((string?)token);
        if (field.Kind == "boolean") return token.Type == JTokenType.Boolean;
        if (field.Kind is not ("integer" or "number") || token.Type is not (JTokenType.Integer or JTokenType.Float)
            || field.Kind == "integer" && token.Type != JTokenType.Integer) return false;
        return double.TryParse(token.ToString(Formatting.None, []), NumberStyles.Float, CultureInfo.InvariantCulture, out double n)
            && double.IsFinite(n) && !(n > field.Max || n < field.Min || field.ExclusiveMin && n == field.Min);
    }

}
