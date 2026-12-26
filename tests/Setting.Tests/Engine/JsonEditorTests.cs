using Modules.Setting;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Setting.Tests;

public class JsonEditorTests
{
    [Fact]
    public void ContractDescribesNestedTypesAndLocalizedConstraints()
    {
        var field = new JsonField("object") { Fields = new()
        {
            ["Levels"] = new("list") { Length = 3, Item = new("integer") { Min = 1, Max = 10, Help = "points" } },
            ["by-code"] = new("map") { Optional = true, Item = new("boolean") { Nullable = true } },
            ["Mode"] = new("choice") { Choices = ["a", "b"] },
            ["Names"] = new("list") { Item = new("text") }
        }};
        var contract = new JsonContract(field, k => k == "points" ? "Puntos por nivel" : k, "entero");
        string text = string.Join("\n", contract.Rows.Select(r => r.Text));
        Assert.DoesNotContain("//", text);
        string help = contract.Rows[1].Property!.Help;
        Assert.Contains("Puntos por nivel", help);
        Assert.Contains("entero", help);
        Assert.Contains("[1, 10]", help);
        Assert.Contains("Levels: [number, number, number];", text);
        Assert.Contains("\"by-code\"?: Record<string, boolean | null>;", text);
        Assert.Contains("Mode: \"a\" | \"b\";", text);
        Assert.Contains("Names: Array<string>;", text);
    }

    [Fact]
    public void HoverFollowsNestedKeysInIncompleteJsonAndWrappedContract()
    {
        var shared = new JsonField("integer") { Help = "days" };
        var schema = new JsonField("object") { Fields = new()
        {
            ["Days"] = shared,
            ["Caps"] = new("map") { Help = "limits", Item = new("list") { Item = new("object")
                { Fields = new() { ["Days"] = shared } } } }
        }};
        var contract = new JsonContract(schema, k => k, "integer");
        const string text = """{"Unknown":{"Days":0},"Days":1,"Caps":{"a.b":[{"D\u0061ys":""";
        var hits = contract.Keys(text).ToArray();
        Assert.Equal(4, hits.Length);
        Assert.Same(hits[1].Property, hits[2].Property);
        Assert.NotSame(hits[0].Property, hits[3].Property);
        Assert.Equal("Days", hits[3].Property.Name);
        Assert.Equal(text.LastIndexOf('"') - 10, hits[3].Start);
        Assert.True(contract.Wrapped(12).Count(r => r.Property == hits[3].Property) > 1);
    }

    [Fact]
    public void ShortArraysStayOnOneLineAndEscapesRoundTrip()
    {
        var edit = new JsonEditSession(Map, JObject.Parse("""{"Levels":[6,12,18],"a\"b":[1]}"""));
        Assert.Equal("{\n  \"Levels\": [6, 12, 18],\n  \"a\\\"b\": [1]\n}", edit.Formatted);
        Assert.True(edit.Load(edit.Formatted));
        Assert.False(edit.Dirty);
    }

    [Fact]
    public void ColoringPreservesEscapesWhitespaceAndIncompleteInput()
    {
        const string text = """{ "a\"b" : ["<<icon:gear>>", -3.5e+2, false, null, "unfinished""";
        var runs = JsonSyntax.Scan(text).ToArray();
        Assert.Equal(text, string.Concat(runs.Select(r => text[r.Start..r.End])));
        Assert.Equal(new[] { "key", "string", "number", "boolean", "null", "error" },
            runs.Where(r => r.Kind != "plain").Select(r => r.Kind));
    }

    private static readonly JsonField Map = new("map")
    {
        Item = new("list") { Template = new JArray(), Item = new("integer") { Template = 0, Min = 0 } }
    };

    [Fact]
    public void EditsAreLocalAndPreserveSpecialKeysAndListOrder()
    {
        var source = new JObject();
        var edit = new JsonEditSession(Map, source);
        Assert.True(edit.Load("""{"a.b/[3]":[2,0]}"""));
        Assert.False(edit.Load("""{"new":[-]}"""));
        Assert.Equal(2, (int)edit.Root["a.b/[3]"]![0]!);
        Assert.True(edit.Load("""{"new":[0,2]}"""));
        Assert.True(edit.Validate());
        Assert.True(edit.Load(edit.Formatted));
        Assert.Equal(2, (int)edit.Root["new"]![1]!);
        Assert.Empty(source);
        Assert.False(edit.Load("""{"new":[]," NEW ":[]}"""));
    }

    [Theory]
    [InlineData("{\"a\":[1],\"a\":[]}")]
    [InlineData("{\"a\":[],\"A\":[]}")]
    [InlineData("{\"a\":[1.1]}")]
    [InlineData("{\"a\":[-1]}")]
    [InlineData("{\"a\":[\"1\"]}")]
    [InlineData("{\"a\":[],}")]
    [InlineData("{\"a\":[1e999]}")]
    public void BadTextNeverReplacesDocument(string text)
    {
        var edit = new JsonEditSession(Map, new JObject());
        Assert.False(edit.Load(text));
        Assert.Empty(edit.Root);
        Assert.NotNull(edit.Error);
    }

    [Fact]
    public void PageEditsKeepBothNeighbors()
    {
        var text = string.Join("\n", Enumerable.Range(1, 41));
        var pages = JsonPages.Split(text);
        Assert.Equal(text, string.Concat(pages));
        Assert.True(pages.Count >= 3);
        pages[1] = "x\n";
        Assert.StartsWith("1\n", string.Concat(pages));
        Assert.EndsWith("\n41", string.Concat(pages));
    }

    [Fact]
    public void DepthAndNodeLimitsAreInclusive()
    {
        var schema = new JsonField("integer");
        JToken value = new JValue(1);
        for (int i = 1; i <= JsonEditSession.MaxDepth; i++)
        {
            schema = new("list") { Item = schema };
            value = new JArray { value };
            Assert.Equal(i < JsonEditSession.MaxDepth, new JsonEditSession(schema, value).Validate());
        }
        var list = new JArray(Enumerable.Repeat(0, JsonEditSession.MaxNodes - 1));
        var field = new JsonField("list") { Item = new("integer") };
        Assert.True(new JsonEditSession(field, list).Validate());
        list.Add(0);
        Assert.False(new JsonEditSession(field, list).Validate());
    }

    [Fact]
    public void BoundsAndScalarGuards()
    {
        var edit = new JsonEditSession(Map, new JObject());
        Assert.True(edit.Load("{}".PadRight(JsonEditSession.MaxChars)));
        Assert.False(edit.Load("{}".PadRight(JsonEditSession.MaxChars + 1)));
        Assert.False(new IntSettingPrimitive().TryParse(SettingRawValue.From(new JArray()), out _));
        Assert.Null(JsonField.Read(JObject.Parse("{\"Kind\":\"map\"}")));
        Assert.Null(JsonField.Read(JObject.Parse("{\"Kind\":\"future\"}")));
        Assert.Null(JsonField.Read(JObject.Parse("""{"Kind":"object","Fields":{"a":{"Kind":"integer","GroupByIndex":true}}}""")));
        Assert.Null(JsonField.Read(JObject.Parse("""{"Kind":"object","Fields":{"a":{"Kind":"list","GroupByIndex":true,"Length":3,"Optional":true,"Item":{"Kind":"integer"}}}}""")));
    }
}
