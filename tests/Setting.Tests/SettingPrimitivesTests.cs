using Modules.Setting;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Setting.Tests;

public sealed class SettingPrimitivesTests
{
    private enum SampleMode { First, Second }

    [Fact]
    public void Bool_ParsesLooseValues()
    {
        var primitive = new BoolSettingPrimitive();
        Assert.True(primitive.TryParse(SettingRawValue.From("true"), out bool a) && a);
        Assert.True(primitive.TryParse(SettingRawValue.From(1), out bool b) && b);
        Assert.True(primitive.TryParse(SettingRawValue.From(0), out bool c) && !c);
        Assert.False(primitive.TryParse(SettingRawValue.From("maybe"), out _));
    }

    [Fact]
    public void Int_ClampsAndRejectsInvalid()
    {
        var primitive = new IntSettingPrimitive();
        var constraints = SettingConstraints.Range(1, 10);
        Assert.True(primitive.TryParse(SettingRawValue.From(99), out int parsed));
        Assert.Equal(10, primitive.Normalize(parsed, constraints));
        Assert.True(primitive.TryParse(SettingRawValue.From("not-int"), out _ ) == false);
        Assert.Equal(1, primitive.Normalize(-5, constraints));
    }

    [Fact]
    public void Float_RejectsNonFiniteAndClamps()
    {
        var primitive = new FloatSettingPrimitive();
        var constraints = SettingConstraints.Range(0.5, 2.0);
        Assert.False(primitive.TryParse(SettingRawValue.From(double.NaN), out _));
        Assert.False(primitive.TryParse(SettingRawValue.From("Infinity"), out _));
        Assert.True(primitive.TryParse(SettingRawValue.From(3.5), out double parsed));
        Assert.Equal(2.0, primitive.Normalize(parsed, constraints));
    }

    [Fact]
    public void String_UsesChoicesIgnoreCaseWithFallbackToFirstChoice()
    {
        var primitive = new StringSettingPrimitive();
        var constraints = SettingConstraints.Choice("Alpha", "Beta");
        Assert.True(primitive.TryParse(SettingRawValue.From(" beta "), out string? parsed));
        Assert.Equal("Beta", primitive.Normalize(parsed!, constraints));
        Assert.Equal("Alpha", primitive.Normalize("Unknown", constraints));
    }

    [Fact]
    public void Enum_ParsesCaseInsensitiveAndSerializesName()
    {
        var primitive = new EnumSettingPrimitive<SampleMode>();
        Assert.True(primitive.TryParse(SettingRawValue.From("second"), out SampleMode value));
        Assert.Equal(SampleMode.Second, value);
        Assert.Equal("Second", primitive.Serialize(value).Token?.Value<string>());
        Assert.False(primitive.TryParse(SettingRawValue.From("Third"), out _));
    }

    [Fact]
    public void StringListAndSet_ParseArrayOrDelimitedAndDeduplicate()
    {
        var list = new StringListSettingPrimitive();
        Assert.True(list.TryParse(SettingRawValue.From(new JArray("a", " b ", "A", "")), out List<string> parsed));
        Assert.Equal(["a", "b"], list.Normalize(parsed, SettingConstraints.None));

        var set = new StringSetSettingPrimitive();
        Assert.True(set.TryParse(SettingRawValue.From("x, y, x"), out HashSet<string> parsedSet));
        HashSet<string> normalized = set.Normalize(parsedSet, SettingConstraints.None);
        Assert.Equal(2, normalized.Count);
        Assert.Contains("Y", normalized);
    }

    [Fact]
    public void Codec_RoundTripsComplexValue()
    {
        var primitive = SettingPrimitives.Codec<Dictionary<string, int>>(
            raw =>
            {
                try
                {
                    Dictionary<string, int>? value = raw.Token?.ToObject<Dictionary<string, int>>();
                    return value == null ? (false, new Dictionary<string, int>()) : (true, value);
                }
                catch
                {
                    return (false, new Dictionary<string, int>());
                }
            },
            value => SettingRawValue.From(JToken.FromObject(value)),
            value => new Dictionary<string, int>(value, StringComparer.OrdinalIgnoreCase));

        var input = new Dictionary<string, int> { ["Game:Pickaxe"] = 2 };
        Assert.True(primitive.TryParse(primitive.Serialize(input), out Dictionary<string, int>? parsed));
        Dictionary<string, int> normalized = primitive.Normalize(parsed!, SettingConstraints.None);
        Assert.Equal(2, normalized["Game:Pickaxe"]);
    }
}
