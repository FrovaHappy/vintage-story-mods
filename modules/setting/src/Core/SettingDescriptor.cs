using Newtonsoft.Json.Linq;

namespace Modules.Setting;

public enum SettingApplication { Save, World, Restart, Server }

public abstract class SettingDescriptor
{
    public string Id { get; init; } = string.Empty;
    public string JsonKey { get; init; } = string.Empty;
    public string TabId { get; init; } = string.Empty;
    public string SubTabId { get; init; } = string.Empty;
    public string SectionId { get; init; } = string.Empty;
    public SettingAuthority Authority { get; init; } = SettingAuthority.Server;
    public bool SupportsWorldOverride { get; init; } = true;
    public int Order { get; init; }
    public string LabelKey { get; init; } = string.Empty;
    public string HelpKey { get; init; } = string.Empty;
    public bool SectionActivator { get; init; }
    public bool Advanced { get; init; }
    public string? Requires { get; init; }
    public SettingApplication? Applies { get; init; }
    public string? Unit { get; init; }
    public Func<double, string>? Example { get; init; }
    // Adjacent fields with the same positive row share a card line. Zero keeps the standard layout.
    public int CardRow { get; init; }
    public Func<SettingGridChoice[]>? Grid { get; init; }
    public string GridKey { get; init; } = string.Empty;
    public JsonField? Editor { get; init; }
    // Opt-in preview for automatic ("*") text: a localization key or a hex color.
    public string AutomaticText { get; init; } = string.Empty;
    public string OverrideId { get; init; } = string.Empty;
    public bool IsVisible { get; init; } = true;
    public string EffectiveId => string.IsNullOrWhiteSpace(Id) ? JsonKey : Id;

    public abstract Type ConfigType { get; }
    public abstract SettingPrimitiveKind PrimitiveKind { get; }
    public bool IsCodecOnly => PrimitiveKind == SettingPrimitiveKind.Codec;
    public abstract SettingConstraints PrimitiveConstraints { get; }
    public abstract SettingRawValue DefaultRaw { get; }
    public abstract bool TryNormalize(SettingRawValue raw, out SettingRawValue normalized);
    public abstract void ApplyToConfig(object config, SettingRawValue raw);
    public abstract SettingRawValue ExtractFromConfig(object config);
    public abstract JToken SerializeDefaultToken();
}

public sealed class SettingDescriptor<TConfig, T> : SettingDescriptor
{
    public required ISettingPrimitive<T> Primitive { get; init; }
    public required T Default { get; init; }
    public SettingConstraints Constraints { get; init; } = SettingConstraints.None;
    public required Func<TConfig, T> Get { get; init; }
    public required Action<TConfig, T> Set { get; init; }

    public override Type ConfigType => typeof(TConfig);
    public override SettingPrimitiveKind PrimitiveKind => Primitive.Kind;
    public override SettingConstraints PrimitiveConstraints => Constraints;
    public override SettingRawValue DefaultRaw => Primitive.Serialize(Default);

    public override bool TryNormalize(SettingRawValue raw, out SettingRawValue normalized)
    {
        if (!Primitive.TryParse(raw, out T? parsed))
        {
            normalized = default;
            return false;
        }

        T value = Primitive.Normalize(parsed, Constraints);
        normalized = Primitive.Serialize(value);
        return true;
    }

    public override void ApplyToConfig(object config, SettingRawValue raw)
    {
        if (config is not TConfig typed) return;
        if (Primitive.TryParse(raw, out T? parsed))
        {
            Set(typed, Primitive.Normalize(parsed, Constraints));
        }
    }

    public override SettingRawValue ExtractFromConfig(object config)
    {
        if (config is not TConfig typed) return DefaultRaw;
        return Primitive.Serialize(Get(typed));
    }

    public override JToken SerializeDefaultToken() => DefaultRaw.Token ?? JValue.CreateNull();
}

