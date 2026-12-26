namespace SystemUI;

internal static class InlineMarkup
{
    internal readonly record struct Run(string Kind, string Value);

    internal static IEnumerable<Run> Parse(string text)
    {
        int start = 0;
        for (int i = 0; i < text.Length - 1; i++)
        {
            if (text[i] != '<' || text[i + 1] != '<') continue;
            int end = text.IndexOfAny(['<', '>'], i + 2);
            if (end < 0) break;
            if (text[end] != '>' || end + 1 >= text.Length || text[end + 1] != '>') continue;
            string tag = text[(i + 2)..end];
            int separator = tag.IndexOf(':');
            if (separator < 1) continue;
            string kind = tag[..separator];
            if (kind is not ("icon" or "svg" or "item" or "block")) continue;
            string code = tag[(separator + 1)..];
            if (!ValidCode(code)) continue;
            if (i > start) yield return new("", text[start..i]);
            yield return new(kind, code);
            start = end + 2;
            i = start - 1;
        }
        if (start < text.Length) yield return new("", text[start..]);
    }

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
