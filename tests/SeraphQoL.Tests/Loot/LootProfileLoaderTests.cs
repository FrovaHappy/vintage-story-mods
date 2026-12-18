using SeraphQoL.Loot;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class LootProfileLoaderTests
{
    [Fact]
    public void Loader_ParsesValidJson()
    {
        const string json = """
        {
          "id": "sample",
          "entities": [
            {
              "entityPatterns": ["game:drifter"],
              "tiers": [
                {
                  "tierPatterns": ["*-surface"],
                  "drops": [
                    { "code": "flint", "avg": 0.5, "var": 0.0 }
                  ]
                }
              ]
            }
          ]
        }
        """;

        LootProfileDefinition? profile = LootProfileLoader.Parse(json);

        Assert.NotNull(profile);
        Assert.Equal("sample", profile!.Id);
        LootEntityRule rule = Assert.Single(profile.Entities);
        Assert.Equal("game:drifter", Assert.Single(rule.EntityPatterns));
        Assert.Equal("flint", Assert.Single(rule.Tiers[0].Drops).Code);
    }

    [Fact]
    public void Loader_ReturnsNullForInvalidOrEmptyJson()
    {
        Assert.Null(LootProfileLoader.Parse("not-json"));
        Assert.Null(LootProfileLoader.Parse("{}"));
        Assert.Null(LootProfileLoader.Parse(string.Empty));
        Assert.Null(LootProfileLoader.Parse("""{"id":"x","entities":null}"""));
    }

    [Fact]
    public void Parse_ToleratesNullEntriesAndInvalidJson()
    {
        const string json = """
            {
              "id": "robust-profile",
              "entities": [
                null,
                {
                  "entityPatterns": ["game:drifter"],
                  "tiers": [
                    null,
                    {
                      "tierPatterns": ["*"],
                      "drops": [
                        null,
                        { "code": "game:flint", "avg": 1.0 },
                        { "code": "  ", "avg": 99.0 }
                      ]
                    }
                  ]
                }
              ]
            }
            """;

        LootProfileDefinition? profile = LootProfileLoader.Parse(json);

        Assert.NotNull(profile);
        LootEntityRule entity = Assert.Single(profile!.Entities);
        LootTierRule tier = Assert.Single(entity.Tiers);
        LootDropDefinition drop = Assert.Single(tier.Drops);
        Assert.Equal("game:flint", drop.Code);
        Assert.Null(LootProfileLoader.Parse("{not-json"));
        Assert.Null(LootProfileLoader.Parse("""{"id": "", "entities": []}"""));
    }
}
