using Modules.Setting;
using Vintagestory.API.Common;
using Xunit;

namespace Setting.Tests;

public sealed class SettingModuleIsolationTests
{
    [Fact]
    public void SharedModuleAssembly_DoesNotExposeDuplicateModSystemType()
    {
        // Both mods compile this module into their own assembly. A shared ModSystem subclass
        // would register the same full type name twice in Vintage Story's ModLoader, so each mod
        // provides a uniquely named wrapper ModSystem around SettingModuleRuntime instead.
        Type[] types = typeof(SettingModuleRuntime).Assembly.GetTypes();

        var modSystems = types
            .Where(t => typeof(ModSystem).IsAssignableFrom(t))
            .ToArray();
        Assert.Empty(modSystems);
    }
}
