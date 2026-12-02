using Modules.Utils.Config;
using Xunit;

namespace Utils.Tests;

public class ConfigValueParserTests
{
    private enum SampleMode
    {
        First,
        Second
    }

    [Fact]
    public void TryBool_FromBoolean_AssignsValue()
    {
        bool assigned = false;

        bool parsed = ConfigValueParser.TryBool(true, value => assigned = value);

        Assert.True(parsed);
        Assert.True(assigned);
    }

    [Fact]
    public void TryBool_FromNumeric_AssignsNonZeroAsTrue()
    {
        bool assigned = false;

        bool parsed = ConfigValueParser.TryBool(1.0, value => assigned = value);

        Assert.True(parsed);
        Assert.True(assigned);
    }

    [Fact]
    public void TryBool_FromString_AssignsParsedValue()
    {
        bool assigned = true;

        bool parsed = ConfigValueParser.TryBool("false", value => assigned = value);

        Assert.True(parsed);
        Assert.False(assigned);
    }

    [Fact]
    public void TryBool_WhenInvalid_ReturnsFalseWithoutAssigning()
    {
        bool assigned = true;

        bool parsed = ConfigValueParser.TryBool("not-a-bool", value => assigned = value);

        Assert.False(parsed);
        Assert.True(assigned);
    }

    [Fact]
    public void TryDouble_FromInvariantString_AssignsValue()
    {
        double assigned = 0;

        bool parsed = ConfigValueParser.TryDouble("1.75", value => assigned = value);

        Assert.True(parsed);
        Assert.Equal(1.75, assigned);
    }

    [Fact]
    public void TryInt_FromDouble_RoundsToNearestInteger()
    {
        int assigned = 0;

        bool parsed = ConfigValueParser.TryInt(2.6, value => assigned = value);

        Assert.True(parsed);
        Assert.Equal(3, assigned);
    }

    [Fact]
    public void TryEnum_IsCaseInsensitive()
    {
        bool parsed = ConfigValueParser.TryEnum<SampleMode>("second", out SampleMode mode);

        Assert.True(parsed);
        Assert.Equal(SampleMode.Second, mode);
    }

    [Fact]
    public void TryEnum_WithAction_AssignsParsedValue()
    {
        SampleMode assigned = SampleMode.First;

        bool parsed = ConfigValueParser.TryEnum<SampleMode>("SECOND", value => assigned = value);

        Assert.True(parsed);
        Assert.Equal(SampleMode.Second, assigned);
    }

    [Fact]
    public void TryBool_OutOverload_AssignsValue()
    {
        bool parsed = ConfigValueParser.TryBool("true", out bool value);

        Assert.True(parsed);
        Assert.True(value);
    }

    [Fact]
    public void TryDouble_OutOverload_AssignsValue()
    {
        bool parsed = ConfigValueParser.TryDouble(3, out double value);

        Assert.True(parsed);
        Assert.Equal(3.0, value);
    }

    [Fact]
    public void TryInt_OutOverload_AssignsValue()
    {
        bool parsed = ConfigValueParser.TryInt("42", out int value);

        Assert.True(parsed);
        Assert.Equal(42, value);
    }

    [Fact]
    public void TryInt_ClampsNumericOverflowInsteadOfWrapping()
    {
        Assert.True(ConfigValueParser.TryInt(long.MaxValue, out int max));
        Assert.Equal(int.MaxValue, max);

        Assert.True(ConfigValueParser.TryInt(long.MinValue, out int min));
        Assert.Equal(int.MinValue, min);

        Assert.True(ConfigValueParser.TryInt(1e20, out int huge));
        Assert.Equal(int.MaxValue, huge);
    }

    [Fact]
    public void TryInt_RejectsNaNAndInfinity()
    {
        Assert.False(ConfigValueParser.TryInt(double.NaN, out _));
        Assert.False(ConfigValueParser.TryInt(double.PositiveInfinity, out _));
    }
}
