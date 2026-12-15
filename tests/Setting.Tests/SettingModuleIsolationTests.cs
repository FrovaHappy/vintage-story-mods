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
        Type[] types;
        try
        {
            types = typeof(SettingModuleRuntime).Assembly.GetTypes();
        }
        catch (System.Reflection.ReflectionTypeLoadException ex)
        {
            // Types depending on the optional VSImGui client mod (Private=false, not copied to
            // test output) fail to load here; check every type that did load.
            types = ex.Types.Where(t => t != null).ToArray()!;
        }

        var modSystems = types
            .Where(t => typeof(ModSystem).IsAssignableFrom(t))
            .ToArray();
        Assert.Empty(modSystems);
    }
}
