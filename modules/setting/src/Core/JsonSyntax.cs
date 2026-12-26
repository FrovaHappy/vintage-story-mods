using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Modules.Setting;

internal static class JsonSyntax
{
    internal readonly record struct Run(int Start, int End, string Kind);

    // Lex the original buffer, including incomplete edits. Markup in a string is always literal.
    internal static IEnumerable<Run> Scan(string text)
    {
        int i = 0;
        while (i < text.Length)
        {
            int start = i;
            char ch = text[i++];
            string kind = "plain";
            if (ch == '"')
            {
                kind = "error";
                while (i < text.Length && text[i] != '\n')
                {
                    char c = text[i++];
                    if (c == '\\' && i < text.Length && text[i] != '\n') { i++; continue; }
                    if (c != '"') continue;
                    int next = i;
                    while (next < text.Length && char.IsWhiteSpace(text[next])) next++;
                    kind = next < text.Length && text[next] == ':' ? "key" : "string";
                    break;
                }
            }
            else if (ch == '-' || char.IsAsciiDigit(ch))
            {
                while (i < text.Length && (char.IsAsciiDigit(text[i]) || text[i] is '.' or 'e' or 'E' or '+' or '-')) i++;
                kind = "number";
            }
            else if (char.IsLetter(ch))
            {
                while (i < text.Length && char.IsLetter(text[i])) i++;
                kind = text[start..i] switch { "true" or "false" => "boolean", "null" => "null", _ => "error" };
            }
            else if (char.IsWhiteSpace(ch))
                while (i < text.Length && char.IsWhiteSpace(text[i])) i++;
            yield return new(start, i, kind);
        }
    }

    internal static string Format(JToken token)
    {
        var lines = token.ToString(Formatting.Indented, []).ReplaceLineEndings("\n").Split('\n');
        var result = new List<string>();
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];
            if (line.EndsWith('['))
            {
                string compact = line;
                for (int j = i + 1; j < lines.Length && compact.Length <= 44; j++)
                {
                    string part = lines[j].TrimStart();
                    if (part.EndsWith('[') || part.EndsWith('{')) break;
                    if (part.StartsWith(']'))
                    {
                        if (compact.Length + part.Length <= 44) { line = compact + part; i = j; }
                        break;
                    }
                    compact += (j == i + 1 ? "" : " ") + part;
                }
            }
            result.Add(line);
        }
        return string.Join('\n', result);
    }
}
