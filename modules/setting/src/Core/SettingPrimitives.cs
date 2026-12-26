using Newtonsoft.Json.Linq;

namespace Modules.Setting;

public sealed class BoolSettingPrimitive : ISettingPrimitive<bool>
{
    public SettingPrimitiveKind Kind => SettingPrimitiveKind.Bool;

    public bool TryParse(SettingRawValue raw, out bool value)
    {
        value = false;
        return TryRawObject(raw, out object? obj) && SettingValueParser.TryBool(obj, out value);
    }

    public bool Normalize(bool value, SettingConstraints constraints) => value;
    public SettingRawValue Serialize(bool value) => SettingRawValue.From(value);

    internal static bool TryRawObject(SettingRawValue raw, out object? value)
    {
        value = null;
        if (raw.Token == null || raw.Token.Type == JTokenType.Null || raw.Token.Type == JTokenType.Undefined) return false;
        value = (raw.Token as JValue)?.Value;
        return value != null;
    }
}

public sealed class IntSettingPrimitive : ISettingPrimitive<int>
{
    public SettingPrimitiveKind Kind => SettingPrimitiveKind.Int;

    public bool TryParse(SettingRawValue raw, out int value)
    {
        value = 0;
        return BoolSettingPrimitive.TryRawObject(raw, out object? obj) && SettingValueParser.TryInt(obj, out value);
    }

    public int Normalize(int value, SettingConstraints constraints)
    {
        double min = constraints.Min ?? int.MinValue;
        double max = constraints.Max ?? int.MaxValue;
        return (int)Math.Clamp(value, min, max);
    }

    public SettingRawValue Serialize(int value) => SettingRawValue.From(value);
}

public sealed class FloatSettingPrimitive : ISettingPrimitive<double>
{
    public SettingPrimitiveKind Kind => SettingPrimitiveKind.Float;

    public bool TryParse(SettingRawValue raw, out double value)
    {
        value = 0;
        return BoolSettingPrimitive.TryRawObject(raw, out object? obj) && SettingValueParser.TryDouble(obj, out value) && double.IsFinite(value);
    }

    public double Normalize(double value, SettingConstraints constraints)
    {
        if (!double.IsFinite(value)) value = constraints.Min ?? 0;
        if (constraints.Min.HasValue) value = Math.Max(constraints.Min.Value, value);
        if (constraints.Max.HasValue) value = Math.Min(constraints.Max.Value, value);
        return value;
    }

    public SettingRawValue Serialize(double value) => SettingRawValue.From(value);
}

public sealed class StringSettingPrimitive : ISettingPrimitive<string>
{
    public SettingPrimitiveKind Kind => SettingPrimitiveKind.String;

    public bool TryParse(SettingRawValue raw, out string value)
    {
        value = string.Empty;
        if (raw.Token == null || raw.Token.Type is JTokenType.Null or JTokenType.Undefined or JTokenType.Object or JTokenType.Array) return false;
        string? text = raw.Token.ToString();
        if (string.IsNullOrEmpty(text)) return false;
        value = text;
        return true;
    }

    public string Normalize(string value, SettingConstraints constraints)
    {
        string result = value?.Trim() ?? string.Empty;
        if (constraints.Choices is { Count: > 0 })
        {
            string? match = constraints.Choices.FirstOrDefault(c => string.Equals(c, result, StringComparison.OrdinalIgnoreCase));
            if (match == null) return constraints.Choices[0];
            return match;
        }
        return result;
    }

    public SettingRawValue Serialize(string value) => SettingRawValue.From(value);
}

public sealed class EnumSettingPrimitive<TEnum> : ISettingPrimitive<TEnum> where TEnum : struct, Enum
{
    public SettingPrimitiveKind Kind => SettingPrimitiveKind.EnumChoice;

    public bool TryParse(SettingRawValue raw, out TEnum value)
    {
        value = default;
        if (!BoolSettingPrimitive.TryRawObject(raw, out object? obj) || obj == null) return false;
        string? text = obj.ToString();
        if (string.IsNullOrWhiteSpace(text)) return false;
        if (!Enum.TryParse(text, ignoreCase: true, out TEnum parsed)) return false;
        if (!Enum.IsDefined(parsed)) return false;
        value = parsed;
        return true;
    }

    public TEnum Normalize(TEnum value, SettingConstraints constraints) => Enum.IsDefined(value) ? value : default;

    public SettingRawValue Serialize(TEnum value) => SettingRawValue.From(value.ToString());
}

public sealed class StringListSettingPrimitive : ISettingPrimitive<List<string>>
{
    public SettingPrimitiveKind Kind => SettingPrimitiveKind.StringList;

    public bool TryParse(SettingRawValue raw, out List<string> value)
    {
        value = new List<string>();
        if (raw.Token == null) return false;
        if (raw.Token.Type == JTokenType.Array)
        {
            foreach (JToken token in raw.Token)
            {
                if (token.Type is JTokenType.Null or JTokenType.Undefined or JTokenType.Object or JTokenType.Array) return false;
                string? s = token.ToString();
                if (!string.IsNullOrWhiteSpace(s)) value.Add(s.Trim());
            }
            return true;
        }
        if (raw.Token.Type is JTokenType.Null or JTokenType.Undefined or JTokenType.Object) return false;
        string? text = raw.Token.ToString();
        if (text == null) return false;
        value = text.Split([',', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(s => s.Length > 0)
            .ToList();
        return true;
    }

    public List<string> Normalize(List<string> value, SettingConstraints constraints)
    {
        return (value ?? new List<string>())
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Select(s => s.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public SettingRawValue Serialize(List<string> value) =>
        SettingRawValue.From(new JArray((value ?? new List<string>()).Select(v => new JValue(v))));
}

public sealed class StringSetSettingPrimitive : ISettingPrimitive<HashSet<string>>
{
    private static readonly StringListSettingPrimitive ListPrimitive = new();
    public SettingPrimitiveKind Kind => SettingPrimitiveKind.StringSet;

    public bool TryParse(SettingRawValue raw, out HashSet<string> value)
    {
        value = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (!ListPrimitive.TryParse(raw, out List<string> list)) return false;
        foreach (string item in list) value.Add(item);
        return true;
    }

    public HashSet<string> Normalize(HashSet<string> value, SettingConstraints constraints)
    {
        return new HashSet<string>(
            (value ?? new HashSet<string>()).Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s.Trim()),
            StringComparer.OrdinalIgnoreCase);
    }

    public SettingRawValue Serialize(HashSet<string> value) =>
        SettingRawValue.From(new JArray((value ?? new HashSet<string>()).OrderBy(s => s, StringComparer.OrdinalIgnoreCase).Select(v => new JValue(v))));
}

public sealed class CodecSettingPrimitive<T> : ISettingPrimitive<T>
{
    private readonly Func<SettingRawValue, (bool Success, T Value)> _parse;
    private readonly Func<T, SettingRawValue> _serialize;

    public SettingPrimitiveKind Kind => SettingPrimitiveKind.Codec;

    public CodecSettingPrimitive(
        Func<SettingRawValue, (bool Success, T Value)> parse,
        Func<T, SettingRawValue> serialize,
        Func<T, SettingConstraints, T>? normalize = null)
    {
        _parse = parse;
        _serialize = serialize;
        NormalizeOverride = normalize;
    }

    private Func<T, SettingConstraints, T>? NormalizeOverride { get; }

    public bool TryParse(SettingRawValue raw, out T value)
    {
        var result = _parse(raw);
        value = result.Value;
        return result.Success;
    }

    public T Normalize(T value, SettingConstraints constraints)
    {
        return NormalizeOverride != null ? NormalizeOverride(value, constraints) : value;
    }

    public SettingRawValue Serialize(T value) => _serialize(value);

    public static CodecSettingPrimitive<T> FromJson(Func<T, T>? normalize = null)
    {
        return new CodecSettingPrimitive<T>(
            raw =>
            {
                if (raw.Token == null) return (false, default!);
                try
                {
                    T? value = raw.Token.ToObject<T>();
                    return value is null ? (false, default!) : (true, value);
                }
                catch
                {
                    return (false, default!);
                }
            },
            value => value == null ? SettingRawValue.Null : SettingRawValue.From(JToken.FromObject(value)),
            normalize == null ? null : (value, _) => normalize(value));
    }
}

public static class SettingPrimitives
{
    public static ISettingPrimitive<T> Codec<T>(
        Func<SettingRawValue, (bool Success, T Value)> parse,
        Func<T, SettingRawValue> serialize,
        Func<T, T>? normalize = null)
    {
        return new CodecSettingPrimitive<T>(parse, serialize, normalize == null ? null : (v, _) => normalize(v));
    }
}


