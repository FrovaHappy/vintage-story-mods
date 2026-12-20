using Modules.Setting;
using Xunit;

namespace Setting.Tests;

public sealed class SettingModuleHubTests
{
    [Theory]
    [InlineData("seraphqol", false)]
    [InlineData("seraphqol", true)]
    [InlineData("tradersoverhaul", true)]
    public void IntegratedWorldSelectsOneHostPerSideAndRelaysPreparation(string preferred, bool both)
    {
        SettingModuleHub.ResetForTests();
        try
        {
            int applied = 0;
            var server = new SettingModuleRuntime { PrepareSettings = (_, _) => new(() => applied++, () => applied--) };
            var client = new SettingModuleRuntime();
            foreach (string side in new[] { "Server", "Client" })
            {
                SettingModuleHub.RegisterCandidate(side == "Server" ? server : client, "seraphqol", "1.2.0",
                    preferred == "seraphqol" ? "2.0" : "1.0", side);
                if (both) SettingModuleHub.RegisterCandidate(new SettingModuleRuntime(), "tradersoverhaul",
                    "1.2.0", preferred == "tradersoverhaul" ? "2.0" : "1.0", side);
                Assert.Equal(preferred, SettingModuleHub.SelectActiveCandidate(side)!.ModId);
            }
            Assert.NotSame(SettingModuleHub.GetActiveHost(client), SettingModuleHub.GetActiveHost(server));
            var actions = SettingModuleHub.Invoke<Action[]>(server, nameof(SettingModuleRuntime.BridgePrepare), "{}", 1L)!;
            actions[0]();
            Assert.Equal(1, applied);
            actions[1]();
            Assert.Equal(0, applied);
        }
        finally { SettingModuleHub.ResetForTests(); }
    }

    private sealed class FakeHost
    {
        public string Ping(string value) => $"pong:{value}";
        public void Fail() => throw new InvalidOperationException("boom");
    }

    [Fact]
    public void SelectActiveCandidate_PrefersHighestModuleVersion()
    {
        SettingModuleHub.ResetForTests();
        try
        {
            var older = new FakeHost();
            var newer = new FakeHost();
            SettingModuleHub.RegisterCandidate(older, "mod-a", "1.0.0", "9.9.9");
            SettingModuleHub.RegisterCandidate(newer, "mod-b", "1.1.0", "0.1.0");

            SettingModuleHub.Candidate? active = SettingModuleHub.SelectActiveCandidate();
            Assert.NotNull(active);
            Assert.Same(newer, active!.Host);
            Assert.True(SettingModuleHub.IsActiveHost(newer));
            Assert.False(SettingModuleHub.IsActiveHost(older));
        }
        finally
        {
            SettingModuleHub.ResetForTests();
        }
    }

    [Fact]
    public void SelectActiveCandidate_UsesModVersionTieBreaker()
    {
        SettingModuleHub.ResetForTests();
        try
        {
            var olderMod = new FakeHost();
            var newerMod = new FakeHost();
            SettingModuleHub.RegisterCandidate(olderMod, "mod-a", "1.0.0", "0.3.0");
            SettingModuleHub.RegisterCandidate(newerMod, "mod-b", "1.0.0", "0.5.4");

            Assert.Same(newerMod, SettingModuleHub.SelectActiveCandidate()!.Host);
        }
        finally
        {
            SettingModuleHub.ResetForTests();
        }
    }

    [Fact]
    public void RegisterCandidate_UpdatesSameHostWithoutDuplicating()
    {
        SettingModuleHub.ResetForTests();
        try
        {
            var host = new FakeHost();
            SettingModuleHub.RegisterCandidate(host, "unknown", "1.0.0", string.Empty);
            SettingModuleHub.RegisterCandidate(host, "realmod", "1.0.0", "0.2.0");

            IReadOnlyList<SettingModuleHub.Candidate> candidates = SettingModuleHub.GetCandidates();
            Assert.Single(candidates);
            Assert.Equal("realmod", candidates[0].ModId);
            Assert.Equal("0.2.0", candidates[0].ModVersion);
        }
        finally
        {
            SettingModuleHub.ResetForTests();
        }
    }

    [Fact]
    public void Invoke_BridgesBclMethodsAndContainsFailures()
    {
        SettingModuleHub.ResetForTests();
        try
        {
            var host = new FakeHost();
            SettingModuleHub.RegisterCandidate(host, "mod", "1.0.0", "1.0.0");
            Assert.Equal("pong:ok", SettingModuleHub.Invoke<string>(SettingModuleHub.GetActiveHost(), "Ping", "ok"));
            Assert.Null(SettingModuleHub.Invoke(SettingModuleHub.GetActiveHost(), "Fail"));
            Assert.Null(SettingModuleHub.Invoke(host, "Missing"));
        }
        finally
        {
            SettingModuleHub.ResetForTests();
        }
    }
}
