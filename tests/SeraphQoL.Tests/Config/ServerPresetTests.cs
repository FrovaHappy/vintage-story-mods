using SeraphQoL.Config;
using Vintagestory.API.Datastructures;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class ServerPresetTests
{
    [Fact]
    public void ServerConfig_PresetEntries_IncludeAllDependentSettingsAndConvertToJsonObject()
    {
        var cfg = new SeraphQoLServerConfig();
        cfg.ApplyPreset(FaunaPreset.RealisticHunt);
        cfg.ApplyStackPreset(StackSizePreset.P1nksBalanced);

        IReadOnlyList<(string Key, object Value)> faunaEntries = cfg.GetFaunaPresetEntries(includePresetKey: true);
        Assert.Equal(12, faunaEntries.Count);
        Assert.Contains(faunaEntries, e => e.Key == nameof(SeraphQoLServerConfig.FaunaPreset) && (string)e.Value == "RealisticHunt");
        Assert.Contains(faunaEntries, e => e.Key == nameof(SeraphQoLServerConfig.PredatorHealthMultiplier) && Math.Abs((float)e.Value - 3.5f) < 0.001f);

        IReadOnlyList<(string Key, object Value)> stackEntries = cfg.GetStackPresetEntries(includePresetKey: true);
        Assert.Equal(12, stackEntries.Count);
        Assert.Contains(stackEntries, e => e.Key == nameof(SeraphQoLServerConfig.StackSizePreset) && (string)e.Value == "P1nksBalanced");
        Assert.Contains(stackEntries, e => e.Key == nameof(SeraphQoLServerConfig.EnableStackSizeModifier) && (bool)e.Value);
        Assert.Contains(stackEntries, e => e.Key == nameof(SeraphQoLServerConfig.EmptyContainersMaxStack) && (int)e.Value == 8);

        cfg.ApplyBackpackPreset(BackpackPreset.BiggerBackpacks2x);
        IReadOnlyList<(string Key, object Value)> backpackEntries = cfg.GetBackpackPresetEntries(includePresetKey: true);
        Assert.Equal(8, backpackEntries.Count);
        Assert.Contains(backpackEntries, e => e.Key == nameof(SeraphQoLServerConfig.BackpackPreset) && (string)e.Value == "BiggerBackpacks2x");
        Assert.Contains(backpackEntries, e => e.Key == nameof(SeraphQoLServerConfig.EnableBackpackExpansion) && (bool)e.Value);
        Assert.Contains(backpackEntries, e => e.Key == nameof(SeraphQoLServerConfig.SaddlebagsMultiplier) && Math.Abs((float)e.Value - 2.0f) < 0.001f);

        foreach ((string _, object val) in faunaEntries.Concat(stackEntries).Concat(backpackEntries))
        {
            var jsonObj = new JsonObject(Newtonsoft.Json.Linq.JToken.FromObject(val));
            Assert.NotNull(jsonObj.Token);
        }
    }
}
