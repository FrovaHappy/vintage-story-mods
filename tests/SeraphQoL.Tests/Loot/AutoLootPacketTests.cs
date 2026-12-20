using SeraphQoL.Config;
using SeraphQoL.Policy;
using SeraphQoL.Network;
using static SeraphQoL.Tests.PacketCodec;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class AutoLootPacketTests
{
    [Fact]
    public void ServerPolicySync_RoundTripsAutoLootPolicy()
    {
        var cfg = new SeraphQoLServerConfig
        {
            EnableAutoLoot = true,
            AutoLootRequireSneak = true,
            AutoLootSkipPlayerCorpses = false,
            AutoLootMaxDistance = 9
        };
        cfg.AutoLootBlacklist.Add("game:gear-*");

        SharedPolicy restored = RoundTrip(ServerPolicySyncPacket.FromPolicy(
            PolicyBuilder.Build(cfg, 1))).ToPolicy();

        Assert.True(restored.AutoLoot.Enabled);
        Assert.True(restored.AutoLoot.RequireSneak);
        Assert.False(restored.AutoLoot.SkipPlayerCorpses);
        Assert.Equal(9, restored.AutoLoot.MaxDistance);
        Assert.Contains("game:gear-*", restored.AutoLoot.Blacklist);
    }

    [Fact]
    public void RejectedLootStillSignalsManualAccess()
    {
        var restored = RoundTrip(new AutoLootCompletedPacket { EntityId = 7, HasLeftovers = true });
        Assert.True(restored.HasLeftovers);
        Assert.Empty(restored.Items);
    }

    [Fact]
    public void AutoLootCompletedPacket_RoundTripsEntityId()
    {
        AutoLootCompletedPacket restored = RoundTrip(new AutoLootCompletedPacket { EntityId = 4242 });

        Assert.Equal(4242, restored.EntityId);
    }

    [Fact]
    public void AutoLootCompletedPacket_RoundTripsLootedItems()
    {
        var original = new AutoLootCompletedPacket
        {
            EntityId = 77,
            HasLeftovers = true,
            Items =
            {
                new AutoLootedItemPacket
                {
                    ItemId = 101,
                    ItemClass = "item",
                    Code = "game:gear-rusty",
                    Quantity = 2,
                    AttributesBase64 = "abc"
                },
                new AutoLootedItemPacket
                {
                    ItemId = 102,
                    ItemClass = "block",
                    Code = "game:stone-granite",
                    Quantity = 5
                }
            }
        };

        AutoLootCompletedPacket restored = RoundTrip(original);

        Assert.Equal(77, restored.EntityId);
        Assert.True(restored.HasLeftovers);
        Assert.Equal(2, restored.Items.Count);
        Assert.Equal(2, restored.Items[0].Quantity);
        Assert.Equal("game:gear-rusty", restored.Items[0].Code);
        Assert.Equal("abc", restored.Items[0].AttributesBase64);
    }
}
