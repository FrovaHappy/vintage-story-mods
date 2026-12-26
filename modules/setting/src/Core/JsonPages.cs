namespace Modules.Setting;

internal static class JsonPages
{
    // Keep the native multiline control's texture bounded even for minified documents.
    internal static List<string> Split(string text)
    {
        List<string> pages = [];
        int start = 0, lines = 0, column = 0;
        for (int i = 0; i < text.Length; i++)
        {
            if (text[i] != '\n' && (++column < 44 || char.IsHighSurrogate(text[i]))) continue;
            column = 0;
            if (++lines < 16) continue;
            pages.Add(text[start..(i + 1)]);
            start = i + 1;
            lines = 0;
        }
        if (start < text.Length || pages.Count == 0) pages.Add(text[start..]);
        return pages;
    }
}
