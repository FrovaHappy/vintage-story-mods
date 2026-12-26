using Modules.Setting;
using Newtonsoft.Json.Linq;
using Xunit;
using static Setting.Tests.SettingsFixture;

namespace Setting.Tests;

public class SettingSearchTests
{
    [Fact]
    public void OverlayLimitsRowsAndKeepsClicksInsideTheVisiblePage()
    {
        var layout = new SearchLayout(12, 6);
        Assert.Equal(5, layout.Rows);
        Assert.Equal(5, layout.RowAt(12, SearchLayout.Header));
        Assert.Equal(9, layout.RowAt(12, layout.Footer - 1));
        Assert.Equal(-1, layout.RowAt(12, layout.Footer));
        Assert.Equal(-1, layout.RowAt(-1, SearchLayout.Header));
        var last = new SearchLayout(12, 11);
        Assert.Equal(2, last.Rows);
        Assert.True(last.Height < layout.Height);
        Assert.Equal(-1, new SearchLayout(0, 0).RowAt(12, SearchLayout.Header));
    }

    [Theory]
    [InlineData("", false)]
    [InlineData("  ", false)]
    [InlineData(" a ", false)]
    [InlineData(" ñ ", false)]
    [InlineData("n\u0303", false)]
    [InlineData("🔎", false)]
    [InlineData("ab", true)]
    [InlineData("a b", true)]
    [InlineData("ёж", true)]
    public void LiveSearchRequiresTwoNonWhitespaceCharacters(string text, bool expected)
    {
        Assert.Equal(expected, SettingSearch.CanSearch(text));
    }

    [Fact]
    public void IndexUsesLocalizedPathsAndTechnicalNamesAcrossMods()
    {
        var schema = new SettingRegistry();
        schema.AddSection("main", "general", "group", "section", 1);
        foreach (bool visible in new[] { true, false })
            schema.AddDescriptor(new SettingDescriptor<object, bool>
            {
                Id = visible ? "switch" : "hidden", JsonKey = "EnableTrade", IsVisible = visible,
                TabId = "main", SubTabId = "general", SectionId = "group",
                LabelKey = "name", HelpKey = "help", Default = true, Primitive = new BoolSettingPrimitive(),
                Get = _ => true, Set = (_, _) => { }
            });
        var index = new SettingSearch();
        foreach (var mod in new[] { "a", "b" })
            index.Add(mod, mod, schema, key => key switch
            {
                "section" => "Economía", "name" => "Comercio", "help" => "Habilitar trueques", _ => key
            });
        foreach (var query in new[] { "ECONOMIA", "comercio", "trueques", "switch", "enabletrade", "economía comercio" })
            Assert.Equal(new[] { "a", "b" }, index.Find(query, SearchFilter.All).Select(r => r.ModId));
        Assert.Empty(index.Find("hidden", SearchFilter.All));
    }

    [Fact]
    public void FiltersReadLiveDraftWithoutResettingPendingChanges()
    {
        var (manager, storage) = CreateManager();
        storage.SaveGlobal("testmod", SettingAuthority.Server, new JObject { ["Count"] = 7 });
        var ws = manager.OpenSingleplayer("testmod", "w")!;
        var draft = ws.CreateDraft();
        var index = new SettingSearch();
        index.Add(ws.ModId, ws.DisplayName, ws.Schema, key => key);
        var result = Assert.Single(index.Find("count", SearchFilter.Customized, draft));
        draft.SetValue(result.Field.EffectiveId, SettingRawValue.From(9));
        draft.SetValue("ClientFlag", SettingRawValue.From("two"));
        Assert.Single(index.Find("count", SearchFilter.Modified, draft));
        Assert.Empty(index.Find("clientflag", SearchFilter.Server, draft));
        Assert.Empty(index.Find("clientflag", SearchFilter.Customized, draft));
        Assert.Empty(index.Find("", SearchFilter.All, draft));
        Assert.Empty(index.Find("c", SearchFilter.Server, draft));
        Assert.Equal(2, draft.PendingCount());
        Assert.Equal(9, draft.GetValue("Count").Token!.Value<int>());
    }
}
