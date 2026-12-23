using Xunit;

namespace SeraphAtlas.Tests;

public sealed class AtlasTests
{
    [Theory]
    [InlineData("127.0.0.1:42421", "127.0.0.1", 42421, true)]
    [InlineData(null, "127.0.0.1", 42421, false)]
    [InlineData("127.0.0.1:42421", "127.0.0.1", 42422, false)]
    [InlineData("127.0.0.1:42421", "example.org", 42421, false)]
    [InlineData("example.org:42421", "example.org", 42421, false)]
    [InlineData("127.0.0.1:42421", null, 42421, false)]
    public void MultiplayerRequiresExplicitLocalServer(string? profile, string? host, int port, bool allowed)
    {
        Assert.Equal(allowed, AtlasSystem.MatchesServer(profile, host, port));
    }

    [Theory]
    [InlineData("vanilla-sp")]
    [InlineData("mods-sp")]
    public void AutomaticDebugActivationRequiresDedicatedProfileAndNoVanillaMap(string profile)
    {
        var root = Directory.CreateTempSubdirectory();
        try
        {
            var legacy = root.CreateSubdirectory("atlas-sp");
            Assert.False(AtlasSystem.IsSandbox(legacy.FullName, legacy.FullName, "world"));
            var data = root.CreateSubdirectory(profile);
            Assert.False(AtlasSystem.IsSandbox(data.FullName, null, "world"));
            Assert.False(AtlasSystem.IsSandbox(root.FullName, data.FullName, "world"));
            Assert.True(AtlasSystem.IsSandbox(data.FullName, data.FullName, "world"));
            var maps = data.CreateSubdirectory("Maps");
            File.WriteAllText(Path.Combine(maps.FullName, "world.db"), "original");
            Assert.False(AtlasSystem.IsSandbox(data.FullName, data.FullName, "world"));
            Assert.True(AtlasSystem.IsSandbox(data.FullName, data.FullName, "another"));
        }
        finally { root.Delete(true); }
    }

    [Theory]
    [InlineData(-257, -9, -2, 255)]
    [InlineData(-256, -8, -1, 0)]
    [InlineData(-1, -1, -1, 255)]
    [InlineData(0, 0, 0, 0)]
    [InlineData(31, 0, 0, 31)]
    [InlineData(32, 1, 0, 32)]
    [InlineData(256, 8, 1, 0)]
    public void CoordinatesPartitionBothAxes(int block, int chunk, int page, int offset)
    {
        var address = ChunkAddress.At(block, block);
        Assert.Equal(new ChunkAddress(chunk, chunk), address);
        Assert.Equal((page, page), address.Page(256));
        Assert.Equal(offset, address.Offset(256).X + (block & 31));
        Assert.Equal(offset, address.Offset(256).Z + (block & 31));
    }

    [Fact]
    public void IdentityIncludesServerWorldAndProfile()
    {
        var keys = from server in new[] { "local", "remote" }
                   from world in new[] { "../a", "b" }
                   from profile in new[] { "a", "b" }
                   select new AtlasIdentity(server, world, profile).Key;
        Assert.Equal(8, keys.Distinct().Count());
        Assert.All(keys, key => Assert.Matches("^[A-F0-9]{64}$", key));
        Assert.Throws<ArgumentException>(() => new AtlasIdentity("local", "a", " "));
    }

    [Fact]
    public void UnknownAndImageOnlyDoNotImplyObservedDeposits()
    {
        var page = new AtlasPage(256);
        var image = ChunkImage.Import(new int[1024]);
        page.Apply(new(-1, -1), image);
        Assert.Equal(Coverage.Imported, page.At(255, 255));
        Assert.Equal(Coverage.Unknown, page.At(223, 255));
        Assert.Throws<ArgumentException>(() => ChunkImage.Import(new int[1023]));
    }

    [Fact]
    public void ActivationRequiresEveryPrerequisite()
    {
        for (int bits = 0; bits < 32; bits++)
        {
            var gate = new AtlasStartup((bits & 1) != 0, (bits & 2) != 0,
                (bits & 4) != 0, (bits & 8) != 0, (bits & 16) != 0);
            Assert.Equal(bits == 31, gate.CanReplace);
        }
    }
}
