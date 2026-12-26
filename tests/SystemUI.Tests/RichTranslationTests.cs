using System.Text.Json;
using System.Text.RegularExpressions;
using Xunit;

namespace SystemUI.Tests;

public class RichTranslationTests
{
    [Theory]
    [InlineData("trade")]
    [InlineData("settings")]
    [InlineData("qol")]
    public void TranslationsPreserveValuesAndIcons(string folder)
    {
        Dictionary<string, string> Load(string locale) => JsonSerializer.Deserialize<Dictionary<string, string>>(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, folder, locale + ".json")),
            new JsonSerializerOptions { ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true })!;

        var baseline = Load("en");
        foreach (var locale in new[] { "es-es", "es-419", "ru" })
        {
            var translated = Load(locale);
            var keys = baseline.Concat(translated).Where(pair => pair.Value.Contains("<<"))
                .Select(pair => pair.Key).Distinct().ToArray();
            Assert.NotEmpty(keys);
            foreach (string key in keys)
            {
                Assert.Equal(Signature(baseline[key]), Signature(translated[key]));
            }
        }
    }

    private static string[] Signature(string message)
    {
        var values = new List<string>();
        foreach (var run in InlineMarkup.Parse(message))
        {
            if (run.Kind != "")
            {
                Assert.Equal("icon", run.Kind);
                Assert.Contains(run.Value, new[] { "gear", "right", "up", "down", "return", "check" });
                values.Add(run.Value);
                continue;
            }
            Assert.DoesNotContain("<<", run.Value);
            Assert.DoesNotContain(">>", run.Value);
            values.AddRange(Regex.Matches(run.Value, @"\{\d+\}").Select(match => match.Value));
            Assert.DoesNotMatch("[{}]", Regex.Replace(run.Value, @"\{\d+\}", ""));
        }
        return values.Order().ToArray();
    }
}
