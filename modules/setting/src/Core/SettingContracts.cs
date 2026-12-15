using Newtonsoft.Json.Linq;

namespace Modules.Setting;

public enum SettingAuthority
{
    Client,
    Server
}

public enum SettingPrimitiveKind
{
    Bool,
    Int,
    Float,
    String,
    EnumChoice,
    StringList,
    StringSet,
    Codec
}

public readonly struct SettingRawValue
{
    public JToken? Token { get; }

    public SettingRawValue(JToken? token)
    {
        Token = token;
    }

    public static SettingRawValue Null => new(null);

    public static SettingRawValue From(bool value) => new(new JValue(value));
    public static SettingRawValue From(int value) => new(new JValue(value));
    public static SettingRawValue From(long value) => new(new JValue(value));
    public static SettingRawValue From(double value) => new(new JValue(value));
    public static SettingRawValue From(string? value) => new(value == null ? null : new JValue(value));
    public static SettingRawValue From(JToken? token) => new(token?.DeepClone());

    public override string ToString() => Token?.ToString() ?? "null";
}

public sealed class SettingConstraints
{
    public double? Min { get; init; }
    public double? Max { get; init; }
    public double? Step { get; init; }
    public IReadOnlyList<string>? Choices { get; init; }

    public static SettingConstraints None { get; } = new();

    public static SettingConstraints Range(double min, double max, double? step = null) =>
        new() { Min = min, Max = max, Step = step };

    public static SettingConstraints Choice(params string[] choices) =>
        new() { Choices = choices };
}

public interface ISettingPrimitive<T>
{
    SettingPrimitiveKind Kind { get; }
    bool TryParse(SettingRawValue raw, out T value);
    T Normalize(T value, SettingConstraints constraints);
    SettingRawValue Serialize(T value);
}

public interface ISettingPrimitiveAdapter
{
    SettingPrimitiveKind Kind { get; }
    bool IsCodecOnly { get; }
    bool TryParseRaw(SettingRawValue raw, SettingConstraints constraints, out SettingRawValue normalized);
    JToken DefaultToken(object defaultValue);
}

public sealed class SettingPrimitiveAdapter<T> : ISettingPrimitiveAdapter
{
    private readonly ISettingPrimitive<T> _primitive;

    public SettingPrimitiveAdapter(ISettingPrimitive<T> primitive)
    {
        _primitive = primitive;
    }

    public SettingPrimitiveKind Kind => _primitive.Kind;
    public bool IsCodecOnly => _primitive.Kind == SettingPrimitiveKind.Codec;

    public bool TryParseRaw(SettingRawValue raw, SettingConstraints constraints, out SettingRawValue normalized)
    {
        if (!_primitive.TryParse(raw, out T? parsed))
        {
            normalized = default;
            return false;
        }

        T value = _primitive.Normalize(parsed, constraints);
        normalized = _primitive.Serialize(value);
        return true;
    }

    public JToken DefaultToken(object defaultValue)
    {
        return _primitive.Serialize((T)defaultValue).Token ?? JValue.CreateNull();
    }
}

