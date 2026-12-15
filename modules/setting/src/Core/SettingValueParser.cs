using System.Globalization;

namespace Modules.Setting;

/// <summary>
/// Parses loosely typed raw setting values into strongly typed primitives.
/// </summary>
public static class SettingValueParser
{
    public static bool TryBool(object? raw, out bool result)
    {
        switch (raw)
        {
            case null:
                result = false;
                return false;
            case bool value:
                result = value;
                return true;
            case int value:
                result = value != 0;
                return true;
            case long value:
                result = value != 0;
                return true;
            case double value:
                result = Math.Abs(value) > 0.001;
                return true;
            case float value:
                result = Math.Abs(value) > 0.001f;
                return true;
            case decimal value:
                result = Math.Abs(value) > 0.001m;
                return true;
        }

        string text = raw.ToString() ?? string.Empty;
        if (bool.TryParse(text, out result)) return true;
        if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double numeric))
        {
            result = Math.Abs(numeric) > 0.001;
            return true;
        }

        return false;
    }

    public static bool TryBool(object? raw, Action<bool> assign)
    {
        if (!TryBool(raw, out bool result)) return false;
        assign(result);
        return true;
    }

    public static bool TryDouble(object? raw, out double result)
    {
        switch (raw)
        {
            case null:
                result = 0;
                return false;
            case double value:
                result = value;
                return true;
            case float value:
                result = value;
                return true;
            case decimal value:
                result = (double)value;
                return true;
            case int value:
                result = value;
                return true;
            case long value:
                result = value;
                return true;
        }

        return double.TryParse(raw.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out result);
    }

    public static bool TryDouble(object? raw, Action<double> assign)
    {
        if (!TryDouble(raw, out double result)) return false;
        assign(result);
        return true;
    }

    public static bool TryInt(object? raw, out int result)
    {
        switch (raw)
        {
            case null:
                result = 0;
                return false;
            case int value:
                result = value;
                return true;
            case long value:
                result = ClampToInt(value);
                return true;
            case double value:
                return TryIntFromDouble(value, out result);
            case float value:
                return TryIntFromDouble(value, out result);
            case decimal value:
                return TryIntFromDouble((double)value, out result);
        }

        string text = raw.ToString() ?? string.Empty;
        if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out result)) return true;
        if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double numeric))
        {
            return TryIntFromDouble(numeric, out result);
        }

        return false;
    }

    private static bool TryIntFromDouble(double value, out int result)
    {
        if (double.IsNaN(value) || double.IsInfinity(value))
        {
            result = 0;
            return false;
        }

        if (value >= int.MaxValue)
        {
            result = int.MaxValue;
            return true;
        }

        if (value <= int.MinValue)
        {
            result = int.MinValue;
            return true;
        }

        result = (int)Math.Round(value);
        return true;
    }

    private static int ClampToInt(long value)
    {
        if (value >= int.MaxValue) return int.MaxValue;
        if (value <= int.MinValue) return int.MinValue;
        return (int)value;
    }

    public static bool TryInt(object? raw, Action<int> assign)
    {
        if (!TryInt(raw, out int result)) return false;
        assign(result);
        return true;
    }

    public static bool TryString(object? raw, out string result)
    {
        if (raw == null)
        {
            result = string.Empty;
            return false;
        }

        result = raw.ToString() ?? string.Empty;
        return result.Length > 0;
    }

    public static bool TryString(object? raw, Action<string> assign)
    {
        if (!TryString(raw, out string result)) return false;
        assign(result);
        return true;
    }

    public static bool TryEnum<TEnum>(object? raw, out TEnum parsed) where TEnum : struct, Enum
    {
        if (raw == null)
        {
            parsed = default;
            return false;
        }

        return Enum.TryParse(raw.ToString(), true, out parsed);
    }

    public static bool TryEnum<TEnum>(object? raw, Action<TEnum> assign) where TEnum : struct, Enum
    {
        if (!TryEnum(raw, out TEnum parsed)) return false;
        assign(parsed);
        return true;
    }
}


