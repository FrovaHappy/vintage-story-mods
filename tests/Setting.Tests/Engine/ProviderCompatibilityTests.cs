using Modules.Setting;
using Xunit;
using static Setting.Tests.SettingsFixture;

namespace Setting.Tests;

public sealed class ProviderCompatibilityTests
{
    private sealed class IncompatibleProvider : TestProvider
    {
        public override string ModId => "incompatible";
        public override string RequiredApiRange => "[9.0,10.0)";
    }

    [Fact]
    public void RegisterProvider_DisablesIncompatibleApiRange()
    {
        var manager = new SettingManager(new InMemorySettingsStorage());
        Assert.False(manager.RegisterProvider(new IncompatibleProvider(), out string? error));
        Assert.NotNull(error);
        Assert.Contains("incompatible", manager.DisabledProviders);
        Assert.False(manager.IsProviderActive("incompatible"));
    }
}
