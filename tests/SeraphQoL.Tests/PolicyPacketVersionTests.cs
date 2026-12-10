using ProtoBuf;
using SeraphQoL.Config;
using SeraphQoL.Network;
using SeraphQoL.Policy;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class PolicyPacketVersionTests
{
    private static T RoundTrip<T>(T value)
    {
        using var stream = new MemoryStream();
        Serializer.Serialize(stream, value);
        stream.Position = 0;
        return Serializer.Deserialize<T>(stream);
    }

    [Fact]
    public void ServerPolicySyncPacket_RoundTripsVersionAsNewProtoMember()
    {
        SharedPolicy policy = PolicyBuilder.Build(new SeraphQoLServerConfig(), version: 42);

        ServerPolicySyncPacket decoded = RoundTrip(ServerPolicySyncPacket.FromPolicy(policy));

        Assert.Equal(42u, decoded.Version);
        Assert.Equal(42u, decoded.ToPolicy().Version);
    }

    [Fact]
    public void SharedState_FirstSnapshotWinsEvenAtVersionZero()
    {
        var registry = new SharedStateRegistry();

        Assert.True(registry.TryApplySnapshot(SharedPolicy.Vanilla));
        Assert.False(registry.TryApplySnapshot(SharedPolicy.Vanilla));
        Assert.Equal(0u, registry.Policy.Version);
    }

    [Fact]
    public void SharedState_AcceptsOnlyStrictlyNewerVersions()
    {
        var registry = new SharedStateRegistry();
        var first = RegistrySnapshot(version: 3, enabled: true);
        var newer = RegistrySnapshot(version: 4, enabled: false);
        var stale = RegistrySnapshot(version: 2, enabled: true);

        Assert.True(registry.TryApplySnapshot(first));
        Assert.True(registry.TryApplySnapshot(newer));
        Assert.False(registry.TryApplySnapshot(stale));
        Assert.False(registry.TryApplySnapshot(newer));
        Assert.Equal(4u, registry.Policy.Version);
        Assert.False(registry.Policy.Stacks.Enabled);
    }

    [Fact]
    public void PolicyStore_DropsDuplicateAndOutOfOrderPackets()
    {
        var registry = new SharedStateRegistry();
        var store = new PolicyStore(registry);
        int changes = 0;
        registry.PolicyChanged += _ => changes++;

        Assert.True(store.TryApply(Packet(version: 1, enabled: true)));
        Assert.False(store.TryApply(Packet(version: 1, enabled: false)));
        Assert.False(store.TryApply(Packet(version: 0, enabled: false)));
        Assert.True(store.TryApply(Packet(version: 2, enabled: false)));

        Assert.Equal(2, changes);
        Assert.False(registry.Policy.Stacks.Enabled);
    }

    [Fact]
    public void SharedState_ResetAllowsVersionedSnapshotAfterWorldChange()
    {
        var registry = new SharedStateRegistry();

        Assert.True(registry.TryApplySnapshot(RegistrySnapshot(version: 5, enabled: true)));
        registry.Reset();
        Assert.True(registry.TryApplySnapshot(RegistrySnapshot(version: 1, enabled: false)));
        Assert.Equal(1u, registry.Policy.Version);
        Assert.False(registry.Policy.Stacks.Enabled);
    }

    [Fact]
    public void SharedState_IsFeatureEnabledMapsSharedFlags()
    {
        var registry = new SharedStateRegistry();
        var policy = SharedPolicy.Vanilla with
        {
            Inventory = InventoryPolicy.Default with { StoreNearbyEnabled = false }
        };

        registry.Publish(policy);

        Assert.True(registry.IsFeatureEnabled("inventory-management"));
        Assert.False(registry.IsFeatureEnabled("store-nearby"));
        Assert.False(registry.IsFeatureEnabled("fauna"));
        Assert.False(registry.IsFeatureEnabled("unknown"));
    }

    private static ServerPolicySyncPacket Packet(uint version, bool enabled) =>
        ServerPolicySyncPacket.FromPolicy(RegistrySnapshot(version, enabled));

    private static SharedPolicy RegistrySnapshot(uint version, bool enabled) =>
        SharedPolicy.Vanilla with
        {
            Version = version,
            Stacks = StackPolicy.Vanilla with { Enabled = enabled }
        };
}
