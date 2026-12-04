using System.Collections.Concurrent;

namespace SeraphQoL.Common;

/// <summary>
/// Evaluador reutilizable de patrones de codigo con soporte para comodines '*'.
/// Los patrones se compilan una vez para evitar splits y trim en cada bloque/entidad.
/// </summary>
public static class CodePatternMatcher
{
    private static readonly ConcurrentDictionary<string, CompiledPattern> PatternCache =
        new(StringComparer.Ordinal);

    public static bool MatchesAny(string? code, IEnumerable<string> patterns)
    {
        if (string.IsNullOrWhiteSpace(code)) return false;

        foreach (string pattern in patterns)
        {
            if (Matches(code, pattern)) return true;
        }

        return false;
    }

    public static bool TryResolveOverride(
        string code,
        IReadOnlyDictionary<string, int> overrides,
        out int value)
    {
        if (overrides.Count == 0 || string.IsNullOrWhiteSpace(code))
        {
            value = 0;
            return false;
        }

        if (overrides.TryGetValue(code, out value))
        {
            return true;
        }

        foreach ((string pattern, int overrideVal) in overrides)
        {
            if (Matches(code, pattern))
            {
                value = overrideVal;
                return true;
            }
        }

        value = 0;
        return false;
    }

    public static bool Matches(string code, string pattern)
    {
        if (string.IsNullOrWhiteSpace(pattern)) return false;

        CompiledPattern compiled = PatternCache.GetOrAdd(pattern, static raw => Compile(raw));
        if (compiled.MatchAll) return true;
        if (!compiled.HasWildcard)
        {
            return string.Equals(code, compiled.Trimmed, StringComparison.OrdinalIgnoreCase);
        }

        string[] parts = compiled.Parts;
        int pos = 0;

        for (int i = 0; i < parts.Length; i++)
        {
            string part = parts[i];
            if (part.Length == 0) continue;

            if (i == 0 && !compiled.StartsWithWildcard)
            {
                if (!code.StartsWith(part, StringComparison.OrdinalIgnoreCase)) return false;
                pos = part.Length;
                continue;
            }

            if (i == parts.Length - 1 && !compiled.EndsWithWildcard)
            {
                return pos <= code.Length - part.Length
                    && code.EndsWith(part, StringComparison.OrdinalIgnoreCase);
            }

            int found = code.IndexOf(part, pos, StringComparison.OrdinalIgnoreCase);
            if (found < 0) return false;
            pos = found + part.Length;
        }

        return true;
    }

    private static CompiledPattern Compile(string pattern)
    {
        string trimmed = pattern.Trim();
        if (trimmed == "*") return new CompiledPattern(true, true, trimmed, [], false, false);

        bool hasWildcard = trimmed.Contains('*');
        return new CompiledPattern(
            MatchAll: false,
            HasWildcard: hasWildcard,
            Trimmed: trimmed,
            Parts: hasWildcard ? trimmed.Split('*') : [],
            StartsWithWildcard: trimmed.StartsWith('*'),
            EndsWithWildcard: trimmed.EndsWith('*'));
    }

    private sealed record CompiledPattern(
        bool MatchAll,
        bool HasWildcard,
        string Trimmed,
        string[] Parts,
        bool StartsWithWildcard,
        bool EndsWithWildcard);
}
