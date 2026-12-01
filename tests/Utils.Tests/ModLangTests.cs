using Modules.Utils.Localization;
using Xunit;

namespace Utils.Tests;

public class ModLangTests
{
    private const string Domain = "utils-tests-missing-domain";

    [Fact]
    public void Get_WhenTranslationIsMissing_ReturnsKey()
    {
        string value = ModLang.Get(Domain, "missing-key");

        Assert.Equal("missing-key", value);
    }

    [Fact]
    public void GetOrFallback_WhenTranslationIsMissing_ReturnsFallback()
    {
        string value = ModLang.GetOrFallback(Domain, "missing-key", "Fallback");

        Assert.Equal("Fallback", value);
    }

    [Fact]
    public void HasTranslation_WhenDomainIsMissing_ReturnsFalse()
    {
        Assert.False(ModLang.HasTranslation(Domain, "missing-key"));
    }
}
