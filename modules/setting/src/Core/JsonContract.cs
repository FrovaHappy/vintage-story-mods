using Newtonsoft.Json;

namespace Modules.Setting;

internal sealed class JsonContract
{
    internal sealed class Property(string name, string help)
    {
        internal string Name => name;
        internal string Help => help;
        internal string Type = "";
        internal Dictionary<string, Property> Children { get; } = new();
    }

    internal readonly record struct Row(string Text, Property? Property);
    internal readonly record struct Key(int Start, int End, Property Property);
    internal Row[] Rows { get; }
    private readonly JsonField? schema;

    internal JsonContract(JsonField? schema, Func<string, string> translate, string integer, string unavailable = "")
    {
        this.schema = schema;
        if (schema == null) { Rows = [new("// " + unavailable, null)]; return; }
        var owners = new List<Property?>();
        string Help(JsonField field)
        {
            var parts = new List<string>();
            var value = field;
            while (true)
            {
                if ((value.Help ?? value.Label) is string key) parts.Add(translate(key).ReplaceLineEndings(" "));
                if (value.Item == null) break;
                value = value.Item;
            }
            if (value.Kind == "integer") parts.Add(integer);
            if (value.Min is double min && value.Max is double max)
                parts.Add(FormattableString.Invariant($"{(value.ExclusiveMin ? "(" : "[")}{min}, {max}]"));
            else if (value.Min != null) parts.Add(FormattableString.Invariant($"{(value.ExclusiveMin ? ">" : ">=")} {value.Min}"));
            else if (value.Max != null) parts.Add(FormattableString.Invariant($"<= {value.Max}"));
            return string.Join(" · ", parts);
        }

        string Declaration(string name, JsonField field, string pad, Property? parent)
        {
            var property = new Property(name, Help(field));
            parent?.Children.Add(name, property);
            owners.Add(property);
            string type = Type(field, pad, property);
            int firstBreak = type.IndexOf('\n');
            property.Type = firstBreak < 0 ? type :
                type[..firstBreak] + " … " + type[(type.LastIndexOf('\n') + 1)..].TrimStart();
            return type;
        }

        string Type(JsonField field, string pad, Property owner)
        {
            string inner = pad + "  ";
            string key(string name) => name.Length > 0 && !char.IsAsciiDigit(name[0]) &&
                name.All(c => char.IsAsciiLetterOrDigit(c) || c == '_') ? name : JsonConvert.ToString(name);
            string Object()
            {
                var fields = string.Concat(field.Fields!.Select(p =>
                    inner + key(p.Key) + (p.Value.Optional ? "?" : "") + ": " +
                    Declaration(p.Key, p.Value, inner, owner) + ";\n"));
                owners.Add(null);
                return "{\n" + fields + pad + "}";
            }
            string List()
            {
                var item = Type(field.Item!, inner, owner);
                if (field.Length is not int n) return $"Array<{item}>";
                if (n <= 6 && item.Length <= 16 && !item.Contains('\n')) return "[" + string.Join(", ", Enumerable.Repeat(item, n)) + "]";
                return $"(Array<{item}> & {{ length: {n} }})";
            }
            string type = field.Kind switch
            {
                "text" => "string", "integer" or "number" => "number", "boolean" => "boolean",
                "choice" => string.Join(" | ", field.Choices!.Select(c => JsonConvert.ToString(c))),
                "map" => $"Record<string, {Type(field.Item!, pad, owner)}>",
                "list" => List(), "object" => Object(), _ => "unknown"
            };
            return field.Nullable ? type + " | null" : type;
        }
        string code = "type Config = " + Declaration("Config", schema, "", null) + ";";
        Rows = code.Split('\n').Select((line, i) => new Row(line, owners[i])).ToArray();
    }

    internal IEnumerable<Row> Wrapped(int width) => Rows.SelectMany(row =>
        Wrap([row.Text], width).Select(text => row with { Text = text }));

    // Follow the lexer rather than parsing the document: unfinished values are normal while typing.
    internal IEnumerable<Key> Keys(string text)
    {
        if (schema == null) yield break;
        var stack = new Stack<(JsonField? Field, Property? Owner)>();
        JsonField? next = schema;
        Property? owner = Rows[0].Property;
        foreach (var run in JsonSyntax.Scan(text))
        {
            if (run.Kind == "key" && stack.TryPeek(out var parent))
            {
                if (parent.Field?.Kind == "map")
                    (next, owner) = (parent.Field.Item, parent.Owner);
                else
                {
                    string name = text[(run.Start + 1)..(run.End - 1)];
                    if (name.Contains('\\'))
                    {
                        try { name = (string?)Newtonsoft.Json.Linq.JToken.Parse(text[run.Start..run.End]) ?? ""; }
                        catch (JsonException) { next = null; owner = null; continue; }
                    }
                    next = parent.Field?.Fields?.GetValueOrDefault(name);
                    owner = parent.Owner?.Children.GetValueOrDefault(name);
                }
                if (next != null && owner != null) yield return new(run.Start, run.End, owner);
            }
            else if (run.Kind == "plain")
            {
                switch (text[run.Start])
                {
                    case '{': case '[':
                        if (stack.TryPeek(out var container) && container.Field?.Kind == "list")
                            (next, owner) = (container.Field.Item, container.Owner);
                        stack.Push((next, owner));
                        next = null;
                        owner = null;
                        break;
                    case '}': case ']': stack.TryPop(out _); break;
                }
            }
        }
    }

    internal static IEnumerable<string> Wrap(IEnumerable<string> lines, int width)
    {
        foreach (string line in lines)
        {
            string rest = line;
            string prefix = line.TrimStart().StartsWith("//") ? "  // " : "    ";
            while (rest.Length > width)
            {
                int cut = rest.LastIndexOf(' ', width);
                if (cut <= prefix.Length) cut = char.IsHighSurrogate(rest[width - 1]) ? width - 1 : width;
                yield return rest[..cut];
                rest = prefix + rest[cut..].TrimStart();
            }
            yield return rest;
        }
    }
}
