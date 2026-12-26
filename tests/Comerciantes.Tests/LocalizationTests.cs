using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Modules.Setting;
using Xunit;

namespace Comerciantes.Tests;

public sealed class LocalizationTests
{
    [Fact]
    public void RichTradeMessagesOwnTheirValuesAndIcons()
    {
        foreach (var lang in LoadAllLangFiles().Values)
        {
            Assert.DoesNotContain("gui-trade-section-wanted-prefix", lang.Keys);
            Assert.DoesNotContain("gui-trade-section-wanted-bonus", lang.Keys);
            Assert.Contains("<<positive>>", lang["gui-trade-wanted-bonus"]);
            Assert.Contains("{0}", lang["gui-trade-wanted-bonus"]);
            Assert.Contains("<<icon:gear>>", lang["gui-trade-header"]);
            Assert.Contains("<<icon:gear>>", lang["gui-dir-meta"]);
            Assert.Contains("<<icon:right>>", lang["gui-trade-incomplete"]);
        }
    }

    private static readonly string[] SupportedLocales = ["en", "es-es", "es-419", "ru"];

    [Fact]
    public void CartLimitIsTranslated()
    {
        foreach (var lang in LoadAllLangFiles().Values) Assert.Contains("market-cart", lang.Keys);
    }

    private static Dictionary<string, Dictionary<string, string>> LoadAllLangFiles()
    {
        var result = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        string langDir = Path.Combine(TestRepoPaths.ComerciantesAssetsDir, "lang");

        foreach (string locale in SupportedLocales)
        {
            string filePath = Path.Combine(langDir, $"{locale}.json");
            Assert.True(File.Exists(filePath), $"Missing language file: {filePath}");
            Dictionary<string, string>? parsed = JsonConvert.DeserializeObject<Dictionary<string, string>>(File.ReadAllText(filePath));
            Assert.NotNull(parsed);
            result[locale] = parsed!;
        }

        return result;
    }

    [Fact]
    public void AllLanguageFiles_HaveMatchingKeysNonEmptyValuesAndSamePlaceholders()
    {
        Dictionary<string, Dictionary<string, string>> langs = LoadAllLangFiles();
        Dictionary<string, string> baseline = langs["en"];
        var placeholderRegex = new Regex(@"\{\d+\}", RegexOptions.Compiled);

        foreach ((string locale, Dictionary<string, string> dict) in langs)
        {
            Assert.Equal(baseline.Keys.OrderBy(k => k), dict.Keys.OrderBy(k => k));

            foreach ((string key, string baseVal) in baseline)
            {
                string localizedVal = dict[key];
                Assert.False(string.IsNullOrWhiteSpace(localizedVal), $"Empty value for '{key}' in {locale}.json");

                string[] expectedPlaceholders = placeholderRegex.Matches(baseVal).Select(m => m.Value).Distinct().OrderBy(x => x).ToArray();
                string[] actualPlaceholders = placeholderRegex.Matches(localizedVal).Select(m => m.Value).Distinct().OrderBy(x => x).ToArray();
                Assert.Equal(expectedPlaceholders, actualPlaceholders);
            }
        }
    }

    [Fact]
    public void MarketBreakdown_HasReasonsAndProvenanceInEveryLocale()
    {
        foreach (var lang in LoadAllLangFiles().Values)
            foreach (string suffix in new[] { "interest", "cash", "order", "condition", "budget", "next",
                "equilibrium", "external", "event", "progress", "credit", "request", "resale", "base",
                "admin", "integration", "table", "list", "recipe", "excluded", "unknown", "none", "verified", "derived" })
                Assert.Contains("market-" + suffix, lang.Keys);
    }

    [Fact]
    public void ReviewUsesIntegratedSubtotalUntilCancelled()
    {
        var offer = new StockOfferEntry { PriceGears = 2, Total = 9 };
        Assert.Equal(9, offer.Subtotal(4, true));
        Assert.Equal(8, offer.Subtotal(4, false));
    }

    [Fact]
    public void SettingsSchema_AllTranslationKeysExistInAllLanguages()
    {
        Dictionary<string, Dictionary<string, string>> langs = LoadAllLangFiles();
        var provider = new ComerciantesSettingsProvider();
        var registry = new SettingRegistry();
        provider.Register(registry);

        var referencedKeys = new List<string>();
        void Collect(JsonField? field)
        {
            if (field == null) return;
            if (field.Label != null) referencedKeys.Add(field.Label);
            if (field.Help != null) referencedKeys.Add(field.Help);
            Collect(field.Item);
            if (field.Fields != null) foreach (var child in field.Fields.Values) Collect(child);
        }
        foreach (SettingDescriptor descriptor in registry.Descriptors.Where(d => d.IsVisible))
        {
            Collect(descriptor.Editor);
            referencedKeys.Add(descriptor.LabelKey);
            referencedKeys.Add(descriptor.HelpKey);
        }
        referencedKeys.AddRange(registry.Tabs.Select(t => t.LabelKey));
        referencedKeys.AddRange(registry.SubTabs.Select(st => st.LabelKey));
        referencedKeys.AddRange(registry.Sections.Select(s => s.LabelKey));

        foreach (string key in referencedKeys.Where(k => !string.IsNullOrWhiteSpace(k)).Distinct())
        {
            foreach (string locale in SupportedLocales)
            {
                Assert.True(langs[locale].TryGetValue(key, out string? value) && !string.IsNullOrWhiteSpace(value),
                    $"Missing settings translation key '{key}' in {locale}.json");
            }
        }
    }

    [Fact]
    public void ArchetypesAndEconomyModes_HaveTranslationsInAllLanguages()
    {
        Dictionary<string, Dictionary<string, string>> langs = LoadAllLangFiles();
        TraderAffinitiesFile affinities = TestRepoPaths.LoadTraderAffinitiesFile();

        foreach (string locale in SupportedLocales)
        {
            foreach (string archetype in affinities.Archetypes.Keys)
            {
                string key = $"archetype-{archetype.ToLowerInvariant()}";
                Assert.True(langs[locale].ContainsKey(key), $"Missing '{key}' in {locale}.json");
            }

            foreach (EconomyMode mode in Enum.GetValues<EconomyMode>())
            {
                string key = $"mode-{mode.ToString().ToLowerInvariant()}";
                Assert.True(langs[locale].ContainsKey(key), $"Missing '{key}' in {locale}.json");
            }
        }
    }

    [Fact]
    public void ComerciantesLang_FallbacksHandleUnknownValuesGracefully()
    {
        Assert.Equal("custom_archetype", ComerciantesLang.GetArchetypeName("custom_archetype"));
        Assert.Equal("custom_mode", ComerciantesLang.GetEconomyModeName("custom_mode"));
    }
}
