namespace SystemUI;

internal static class InlineMarkup
{
    internal readonly record struct Style(bool Bold = false, string? Color = null, int Size = 0);
    internal readonly record struct Run(string Kind, string Value, Style Style = default);

    internal static IEnumerable<Run> Format(string template, object[] arguments)
    {
        foreach (var run in Parse(template))
        {
            if (run.Kind != "") { yield return run; continue; }
            string value;
            try { value = string.Format(run.Value, arguments); }
            catch (FormatException) { value = run.Value; }
            yield return run with { Value = value };
        }
    }

    internal static IEnumerable<Run> Parse(string text)
    {
        // Pair before emitting so malformed tags never change subsequent text.
        var tags = new List<(int Start, int End, string Kind, string Value)>();
        var open = new Stack<int>();
        var paired = new HashSet<int>();
        for (int i = 0; i < text.Length - 1; i++)
        {
            if (text[i] != '<' || text[i + 1] != '<') continue;
            int end = text.IndexOfAny(['<', '>'], i + 2);
            if (end < 0) break;
            if (text[end] != '>' || end + 1 >= text.Length || text[end + 1] != '>') continue;
            string tag = text[(i + 2)..end];
            int separator = tag.IndexOf(':');
            string kind = separator < 0 ? tag : tag[..separator];
            string code = separator < 0 ? "" : tag[(separator + 1)..];
            if (kind is "icon" or "svg" or "item" or "block")
            {
                if (!ValidCode(code)) continue;
                paired.Add(tags.Count);
            }
            else if (tag.StartsWith('/') && IsStyle(tag[1..]))
            {
                if (!open.TryPeek(out int index) || tags[index].Kind != tag[1..])
                {
                    open.Clear();
                    continue;
                }
                paired.Add(open.Pop());
                paired.Add(tags.Count);
            }
            else if (separator < 0 && IsStyle(kind) && kind is not ("color" or "size")
                || kind == "color" && code.Length == 7 && code[0] == '#' && code.Skip(1).All(char.IsAsciiHexDigit)
                || kind == "size" && code.All(char.IsAsciiDigit) && int.TryParse(code, out int size) && size is >= 1 and <= 96)
                open.Push(tags.Count);
            else continue;
            tags.Add((i, end + 2, kind, code));
            i = end + 1;
        }

        var stack = new Stack<Style>();
        Style style = default;
        int start = 0;
        for (int n = 0; n < tags.Count; n++)
        {
            if (!paired.Contains(n)) continue;
            var (offset, end, kind, code) = tags[n];
            if (offset > start) yield return new("", text[start..offset], style);
            if (kind.StartsWith('/')) style = stack.Pop();
            else if (IsStyle(kind))
            {
                stack.Push(style);
                style = kind switch
                {
                    "bold" => style with { Bold = true },
                    "size" => style with { Size = int.Parse(code) },
                    "color" => style with { Color = code },
                    _ => style with { Color = kind }
                };
            }
            else yield return new(kind, code, style);
            start = end;
        }
        if (start < text.Length) yield return new("", text[start..]);
    }

    private static bool IsStyle(string kind) => kind is "bold" or "positive" or "negative"
        or "warning" or "gold" or "muted" or "color" or "size";

    private static bool ValidCode(string code)
    {
        int colon = code.IndexOf(':');
        if (colon == 0 || colon != code.LastIndexOf(':') || code.Contains("..")) return false;
        if (colon > 0 && code[..colon].Contains('/')) return false;
        string path = code[(colon + 1)..];
        return path.Length > 0 && !path.StartsWith('/') && !path.EndsWith('/') &&
            code.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.' or '/' or ':');
    }

    internal static bool IsArrow(string code) => code is "up" or "down" or "return";

    internal static (double Size, double Width) TradeIcon(string name, double em)
    {
        double size = em * (name == "gear" ? .90 : .82);
        return (size, size + .32 * em);
    }

    internal static string SvgPath(string code)
    {
        int colon = code.IndexOf(':');
        string domain = colon < 0 ? "game" : code[..colon];
        string path = code switch
        {
            "gear" => "icons/worldmap/gear",
            "check" => "checkmark",
            _ => code[(colon + 1)..]
        };
        if (!path.Contains('/')) path = "icons/" + path;
        if (!path.StartsWith("textures/", StringComparison.Ordinal)) path = "textures/" + path;
        if (!path.EndsWith(".svg", StringComparison.OrdinalIgnoreCase)) path += ".svg";
        return $"{domain}:{path}";
    }
}
