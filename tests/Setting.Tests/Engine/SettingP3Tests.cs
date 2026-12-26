using Modules.Setting;
using Newtonsoft.Json.Linq;
using Xunit;
using static Setting.Tests.SettingsFixture;

namespace Setting.Tests;

public class SettingP3Tests
{
    [Fact]
    public void ExportIncludesUnsavedEditsWithoutChangingTheDraft()
    {
        var draft = Draft();
        var field = draft.ProfileFields(SettingAuthority.Server).Single(f => f.EffectiveId == "Count");
        Assert.True(draft.SetValue(field.EffectiveId, SettingRawValue.From(7)));
        var json = JObject.Parse(draft.ExportSettings(field.Authority));
        Assert.Equal(7, (int)json["values"]!["Count"]!);
        Assert.True(draft.IsDirty);
    }

    private static SettingsDraft Draft() => CreateManager().Item1.OpenSingleplayer("testmod", "world")!.CreateDraft();

    [Fact]
    public void PreferencesAreLocalAndStable()
    {
        var draft = Draft();
        var preferences = new SettingPreferences();
        Assert.False(preferences.Basic);
        preferences.Toggle("testmod", "Count");
        preferences.Basic = true;
        var copy = JObject.FromObject(preferences).ToObject<SettingPreferences>()!;
        Assert.True(copy.Basic);
        Assert.True(copy.Has("testmod", "Count"));
        Assert.False(copy.Has("another", "Count"));
        var index = new SettingSearch();
        index.Add("testmod", "Test", draft.Workspace.Schema, key => "Otro idioma");
        index.Add("another", "Other", draft.Workspace.Schema, key => key);
        copy.Toggle("missing", "Count");
        Assert.Equal("testmod", Assert.Single(index.Find("", SearchFilter.Favorites, draft, copy)).ModId);
        Assert.False(draft.IsDirty);
    }

    [Fact]
    public void ProfilesAreScopedPartialNormalizedAndUndoable()
    {
        var draft = Draft();
        draft.SetValue("Enabled", SettingRawValue.From(false));
        var json = draft.ExportSettings(SettingAuthority.Server);
        Assert.DoesNotContain("ClientFlag", json);
        Assert.DoesNotContain("world", json);
        Assert.Empty(draft.Profile(json, SettingAuthority.Server).Changes);
        var doc = JObject.Parse(json);
        doc["values"] = new JObject { ["Count"] = 80, ["Scale"] = 2.0 };
        var plan = draft.Profile(doc.ToString(), SettingAuthority.Server);
        Assert.Null(plan.Error);
        Assert.Equal(2, plan.Changes.Count);
        Assert.Equal(5, draft.Values["Count"].Value<int>());
        Assert.True(draft.ApplyProfile(plan));
        Assert.Equal(10, draft.Values["Count"].Value<int>());
        Assert.True(draft.Undo());
        Assert.Equal(5, draft.Values["Count"].Value<int>());
        Assert.False(draft.Values["Enabled"].Value<bool>());
    }

    [Theory]
    [InlineData("\"Count\":false")]
    [InlineData("\"Enabled\":true,\"Enabled\":false")]
    [InlineData("\"Count\":1,\"count\":2")]
    [InlineData("\"ClientFlag\":\"two\"")]
    [InlineData("\"private\":123")]
    public void InvalidProfilesNeverMutate(string body)
    {
        var draft = Draft();
        var doc = JObject.Parse(draft.ExportSettings(SettingAuthority.Server));
        doc["values"] = "body";
        string json = doc.ToString().Replace("\"body\"", "{" + body + "}");
        Assert.NotNull(draft.Profile(json, SettingAuthority.Server).Error);
        Assert.False(draft.IsDirty);
    }

    [Fact]
    public void ProfilesRejectStalePreviewAndIncompatibleDocuments()
    {
        var draft = Draft();
        string json = draft.ExportSettings(SettingAuthority.Client);
        Assert.NotNull(draft.Profile(json, SettingAuthority.Server).Error);
        Assert.NotNull(draft.Profile(json.Replace("testmod", "other"), SettingAuthority.Client).Error);
        var doc = JObject.Parse(json);
        doc["schema"] = 999;
        Assert.Equal("schema", draft.Profile(doc.ToString(), SettingAuthority.Client).Error);
        Assert.NotNull(draft.Profile(new string(' ', JsonEditSession.MaxChars) + json, SettingAuthority.Client).Error);
        var plan = draft.Profile(json, SettingAuthority.Client);
        draft.SetValue("ClientFlag", SettingRawValue.From("two"));
        Assert.False(draft.ApplyProfile(plan));
        Assert.Equal("two", draft.Values["ClientFlag"].Value<string>());
    }

    [Fact]
    public void CatalogMatchesLocalNamesAndProviderPrefixes()
    {
        var catalog = new CodeCatalog([new("mod:stone", "Piedra", true), new("mod:stone", "Piedra", true),
            new("mod:steel", "Acero", false), new("game:stone", "Piedra", true)]);
        Assert.Equal(2, catalog.Find("piedra", null).Count);
        Assert.Single(catalog.Find("mod:", false));
        Assert.Equal(2, catalog.Find("", null, "mod:st*").Count);
        Assert.True(CodeCatalog.Valid("missing:thing", false));
        Assert.False(CodeCatalog.Valid(null, true));
        Assert.False(CodeCatalog.Valid("mod:a*", false));
        Assert.False(CodeCatalog.Valid("mod:*a", true));
        var map = new JObject();
        Assert.True(CodeCatalog.Insert(map, "group", "mod:st*", null));
        Assert.False(CodeCatalog.Insert(map, "group", "mod:st*", null));
        Assert.Equal("mod:st*", map["group"]![0]!.Value<string>());
        Assert.True(CodeCatalog.Insert(map, "", "mod:steel", 1.5));
        Assert.False(CodeCatalog.Insert(map, "", "mod:STEEL", 2));
    }
}
