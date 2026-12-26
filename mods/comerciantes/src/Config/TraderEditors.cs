using Modules.Setting;
using Newtonsoft.Json.Linq;

namespace Comerciantes;

internal static class TraderEditors
{
    private static JsonField Number(string id, double min, double max, bool integer = false, bool exclusive = false) =>
        new(integer ? "integer" : "number") { Help = "editor-" + id, Min = min, Max = max, ExclusiveMin = exclusive };

    private static JsonField Column(JsonField item) =>
        new("list") { Item = item, Length = 3, GroupByIndex = true };

    private static JsonField Limit(string label, double max, bool integer = false) =>
        Number(label, 0, max, integer) with { Optional = true, Nullable = true, Template = 0 };

    internal static JsonField For(string id) => id switch
    {
        "Prosperity" => new("object")
        {
            Fields = new()
            {
                ["CycleDays"] = Number("cycle", 1, 365, true),
                ["Contribution"] = Number("contribution", 0, 1, exclusive: true),
                ["RequiredFamilies"] = Number("families", 2, 9, true),
                ["MaxPerCycle"] = Number("maximum", 2, 9, true),
                ["Levels"] = Column(Number("points", 1, 1000, true)),
                ["Capital"] = Column(Number("capital", 1, 10)),
                ["Capacity"] = Column(Number("capacity", 1, 10))
            }
        },
        "Requests" => new("object")
        {
            Fields = new()
            {
                ["OrderDays"] = Number("order-days", 0, 365, true),
                ["OrderTargetShare"] = Number("target", 0, 1, exclusive: true),
                ["OrderBudgetShare"] = Number("budget", 0, 1, exclusive: true),
                ["EventDays"] = Number("event-days", 1, 365, true),
                ["EventUnits"] = Number("units", 0, 1e6, exclusive: true),
                ["EventFunds"] = Number("funds", 1, 1e6)
            }
        },
        "SaturationGroups" => new("map")
        {
            Help = "config-saturation-groups-comment",
            Item = new("list") { Template = new JArray(""), Item = new("text") { Template = "", PickCode = true, AllowPrefix = true } }
        },
        "SaturationCaps" => new("map")
        {
            Help = "editor-caps",
            Item = new("object")
            {
                Template = new JObject { ["MaxUnits"] = 0 },
                Fields = new()
                {
                    ["MaxUnits"] = Limit("max-units", 20, true),
                    ["MaxVolumeGev"] = Limit("volume", 1e9),
                    ["MaxDemandRecoveryDays"] = Limit("recovery", 365)
                }
            }
        },
        "ItemValueOverrides" => new("map") { Help = "config-item-value-overrides-comment", PickCode = true, AllowPrefix = true,
            Item = new("number") { Template = 0, Min = 0, Max = 1e6 } },
        _ => throw new ArgumentOutOfRangeException(nameof(id))
    };
}
