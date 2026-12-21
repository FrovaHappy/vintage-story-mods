using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Modules.Setting;
using SeraphQoL.Config;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class LocalizationTests
{
    private static readonly string[] SupportedLocales = ["en", "es-es", "es-419", "ru"];

    [Fact]
    public void SettingsHelpDoesNotContainBareComparisonOperators()
    {
        foreach (var lang in LoadAllLangFiles().Values)
            foreach (var (key, text) in lang)
                if (key.StartsWith("config-") && key.EndsWith("-comment"))
                    Assert.DoesNotMatch(@"[<>]=?\s*\d", text);
    }

    private static string GetAssetsDir()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir != null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "VintageStoryMods.sln")))
            {
                return Path.Combine(dir.FullName, "mods", "seraph-qol", "assets", "seraphqol");
            }
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("Could not locate VintageStoryMods.sln from test output directory.");
    }

    private static Dictionary<string, Dictionary<string, string>> LoadAllLangFiles()
    {
        var result = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        string langDir = Path.Combine(GetAssetsDir(), "lang");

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
    public void AlloyStatus_ShowsSlotUseAndDistinguishesMissingMetalFromInsufficientSpace()
    {
        foreach (var lang in LoadAllLangFiles().Values)
        {
            foreach (string key in new[] { "alloy-status-ready", "alloy-status-missing" })
            {
                string status = string.Format(lang[key], 1084, 3, 4);
                Assert.Contains("1084", status);
                Assert.Contains("3/4", status);
            }
            Assert.True(lang.TryGetValue("alloy-status-no-space", out string? warning));
            Assert.False(string.IsNullOrWhiteSpace(warning));
            Assert.NotEqual(lang["alloy-status-missing"], warning);
        }
    }

    [Fact]
    public void SettingsNavigation_GroupsSectionsByTopicWithoutNumberedHeadings()
    {
        var registry = new SettingRegistry();
        new SeraphQoLSettingsProvider().Register(registry);

        foreach (var lang in LoadAllLangFiles().Values)
        {
            foreach (string key in registry.Tabs.Select(t => t.LabelKey)
                .Concat(registry.SubTabs.Select(t => t.LabelKey))
                .Concat(registry.Sections.Select(s => s.LabelKey)))
                Assert.False(Regex.IsMatch(lang[key], @"^\s*\d"), lang[key]);
        }

        Assert.Equal(22, registry.Sections.Count);
        Assert.Single(registry.Sections, s => s.TabId == "client" && s.SubTabId == "entities" && s.Id == "interaction");
        Assert.Equal(7, registry.Descriptors.Count(d => d.SectionId == "interaction" && d.IsVisible));
        Assert.Equal(10, registry.SubTabs.Count);
        foreach (var section in registry.Sections)
        {
            Assert.Single(registry.SubTabs, t => t.TabId == section.TabId && t.Id == section.SubTabId);
            Assert.True(registry.Descriptors.Any(d => d.IsVisible && d.TabId == section.TabId &&
                d.SubTabId == section.SubTabId && d.SectionId == section.Id), section.Id);
        }
        foreach (var d in registry.Descriptors)
            Assert.True(registry.Sections.Any(s => s.TabId == d.TabId && s.SubTabId == d.SubTabId &&
                s.Id == d.SectionId), d.EffectiveId);
    }

    [Fact]
    public void SettingsSchema_AllTranslationKeysExistInAllLanguages()
    {
        Dictionary<string, Dictionary<string, string>> langs = LoadAllLangFiles();
        var provider = new SeraphQoLSettingsProvider();
        var registry = new SettingRegistry();
        provider.Register(registry);

        var referencedKeys = new List<string>();
        foreach (SettingDescriptor descriptor in registry.Descriptors.Where(d => d.IsVisible))
        {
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
    public void BuriedLootParticleComments_StateOneAndAHalfBlockCapInEveryLocale()
    {
        Dictionary<string, Dictionary<string, string>> langs = LoadAllLangFiles();
        string[] keys =
        [
            "config-highlight-ruined-chest-comment",
            "config-highlight-cracked-vessel-comment",
            "config-highlight-bony-soil-comment"
        ];
        var expectedCapByLocale = new Dictionary<string, string>
        {
            ["en"] = "1.5",
            ["es-es"] = "1,5",
            ["es-419"] = "1,5",
            ["ru"] = "1,5"
        };
        string[] forbidden = ["3 block", "3 bloque", "3 блок", "2.5 block", "2,5 bloque", "2,5 блок"];

        foreach ((string locale, Dictionary<string, string> dict) in langs)
        {
            foreach (string key in keys)
            {
                string value = dict[key];
                Assert.Contains(expectedCapByLocale[locale], value);
                foreach (string text in forbidden)
                {
                    Assert.DoesNotContain(text, value);
                }
            }
        }
    }

    [Fact]
    public void SeraphQoLLang_FallbackHandlesUnloadedRuntime()
    {
        Assert.Equal("custom-missing-key", SeraphQoLLang.Get("custom-missing-key"));
    }
}
