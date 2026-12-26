using Modules.Setting;
using Newtonsoft.Json.Linq;
using Xunit;
using static Setting.Tests.SettingsFixture;

namespace Setting.Tests;

public class SettingP2Tests
{
    [Fact]
    public void ReviewTreeGroupsPendingFieldsAndCollapsesWithoutEditing()
    {
        var (manager, _) = CreateManager();
        var draft = manager.OpenSingleplayer("testmod", "w")!.CreateDraft();
        draft.SetValue("Count", SettingRawValue.From(8));
        draft.SetValue("Enabled", SettingRawValue.From(false));
        var index = new SettingSearch();
        index.Add("testmod", "", draft.Workspace.Schema, k => k == "tab-main" ? "A / B" : k);
        var rows = ReviewTree.Build(index.Entries, draft, []);
        Assert.Equal(["A / B", "tab-general", "section-general", "Enabled", "Count"], rows.Select(r => r.Label));
        Assert.Equal([0, 1, 2, 3, 3], rows.Select(r => r.Depth));
        Assert.Equal(2, rows[0].Count);
        Assert.Equal(8, rows[^1].Diff!.After!.Value<int>());
        Assert.Single(ReviewTree.Build(index.Entries, draft, [rows[0].Branch!]));
        Assert.Equal(2, draft.PendingCount());
    }

    [Fact]
    public void ReviewJsonChildrenHaveOneRevertTarget()
    {
        var (manager, _) = CreateManager();
        var draft = manager.OpenSingleplayer("testmod", "w")!.CreateDraft();
        draft.Baseline["Count"] = JArray.Parse("[1,2]");
        draft.Values["Count"] = JArray.Parse("[3,4]");
        var index = new SettingSearch();
        index.Add("testmod", "", draft.Workspace.Schema, k => k);
        var rows = ReviewTree.Build(index.Entries, draft, []);
        var field = Assert.Single(rows, r => r.IsField);
        Assert.Equal(["/0", "/1"], rows.Where(r => r.Diff != null).Select(r => r.Label));
        Assert.DoesNotContain(ReviewTree.Build(index.Entries, draft, [field.Branch!]), r => r.Diff != null);
    }

    [Fact]
    public void ReviewHoverIgnoresDetachedBounds()
    {
        var row = Vintagestory.API.Client.ElementBounds.Fixed(4, 40, 752, 58);
        Assert.False(SettingHelp.Contains(row, 80, 60));
    }

    [Fact]
    public void HelpPropertiesHighlightLabelsAndTreatDraftMarkupAsLiteral()
    {
        string row = SettingHelp.Property("Default", "<strong>6</strong>");
        Assert.Contains("weight=\"bold\">Default:</font>", row);
        Assert.DoesNotContain("<strong>", row);
        Assert.Contains("6", row);
        Assert.Equal(2, row.Split("</font>").Length - 1);
    }

    private sealed class Dependencies(string? parent = null) : ISettingsProvider
    {
        public string ModId => "testmod";
        public string DisplayName => "Test";
        public string LogoAsset => "";
        public string RequiredApiRange => "1.0.0";
        public void Register(ISettingRegistry registry)
        {
            foreach (var (id, requirement) in new[] { ("A", parent), ("B", "A"), ("C", "B") })
                registry.AddDescriptor(new SettingDescriptor<TestConfig, bool>
                {
                    Id = id, JsonKey = id, Requires = requirement, Default = true,
                    Applies = SettingApplication.World,
                    Primitive = new BoolSettingPrimitive(), Get = c => true, Set = (_, _) => { }
                });
        }
    }

    [Fact]
    public void DependenciesValidateAndReadUnsavedValuesWithoutGrantingPermissions()
    {
        var manager = new SettingManager(new InMemorySettingsStorage());
        Assert.False(manager.RegisterProvider(new Dependencies("C"), out _));
        Assert.False(manager.RegisterProvider(new Dependencies("unknown"), out _));
        Assert.True(manager.RegisterProvider(new Dependencies(), out _));
        var draft = manager.OpenSingleplayer("testmod", "w")!.CreateDraft();
        Assert.True(draft.CanEdit("C"));
        draft.SetValue("A", SettingRawValue.From(false));
        Assert.Equal("A", draft.Blocker("C")!.EffectiveId);
        Assert.False(draft.CanEdit("C"));
        Assert.True(draft.GetValue("C").Token!.Value<bool>());
        Assert.True(draft.Undo());
        Assert.True(draft.CanEdit("C"));
        Assert.Empty(draft.Workspace.ConfirmedActions);
        Assert.True(draft.Redo());
        Assert.True(draft.Save().Success);
        Assert.Equal(SettingApplication.World, Assert.Single(draft.Workspace.ConfirmedActions));
        Assert.True(draft.Workspace.Effective("A").Token!.Value<bool>());
        Assert.False(draft.GetValue("A").Token!.Value<bool>());
        Assert.False(manager.OpenMultiplayerClient("testmod", "mp", false)!.CreateDraft().CanEdit("C"));
    }

    [Fact]
    public void HistoryGroupsTypingAndResetsAndClearsAfterSaveOrRebase()
    {
        var (manager, _) = CreateManager();
        var draft = manager.OpenSingleplayer("testmod", "w")!.CreateDraft();
        draft.Edit("Count", SettingRawValue.From(6), true);
        draft.Edit("Count", SettingRawValue.From(8), true);
        Assert.True(draft.Undo());
        Assert.False(draft.IsDirty);
        Assert.True(draft.Redo());
        draft.SetValue("Label", SettingRawValue.From("beta"));
        draft.ResetAll();
        Assert.True(draft.Undo());
        Assert.Equal(2, draft.PendingCount());
        Assert.True(draft.Revert("Count"));
        Assert.False(draft.Redo());
        Assert.Equal("Label", Assert.Single(draft.DirtyKeys));
        Assert.True(draft.Save().Success);
        Assert.False(draft.Undo());
        var client = manager.OpenMultiplayerClient("testmod", "mp", true)!;
        var mp = client.CreateDraft();
        mp.SetValue("Count", SettingRawValue.From(8));
        client.ApplyServerSnapshot(new JObject { ["Count"] = 4 }, 2, false);
        Assert.False(mp.Undo());
        Assert.False(mp.CanEdit("Count"));
    }

    [Fact]
    public void TypingBackToTheOriginalValueDoesNotConsumeAnUndoStep()
    {
        var (manager, _) = CreateManager();
        var draft = manager.OpenSingleplayer("testmod", "w")!.CreateDraft();
        draft.SetValue("Label", SettingRawValue.From("beta"));
        draft.Edit("Count", SettingRawValue.From(8), true);
        draft.Edit("Count", SettingRawValue.From(5), true);
        Assert.True(draft.Undo());
        Assert.False(draft.IsDirty);
        Assert.False(draft.Undo());
    }

    [Fact]
    public void GroupResetAndInheritanceAreAtomic()
    {
        var (manager, storage) = CreateManager();
        storage.SaveWorldOverride("w", "testmod", new JObject { ["Count"] = 7, ["Enabled"] = false });
        var draft = manager.OpenSingleplayer("testmod", "w")!.CreateDraft();
        Assert.True(draft.ResetGroup(["Count", "Enabled"]));
        Assert.Equal(2, draft.PendingCount());
        Assert.True(draft.Undo());
        Assert.False(draft.IsDirty);
        Assert.True(draft.InheritGlobalGroup(["Count", "Enabled"]));
        Assert.True(draft.Undo());
        Assert.Empty(draft.Inherited);
        Assert.True(draft.Redo());
        Assert.Equal(2, draft.Inherited.Count);
    }

    [Fact]
    public void ReviewPreservesPathsMissingValuesAndJsonNull()
    {
        var rows = SettingDiff.Compare(JObject.Parse("""{"a/b":[1,2],"old":{"v":2}}"""),
            JObject.Parse("""{"a/b":[3],"~new":null}""")).ToArray();
        Assert.Contains(rows, r => r.Path == "/a~1b/0" && r.After!.Value<int>() == 3);
        Assert.Contains(rows, r => r.Path == "/a~1b/1" && r.After == null);
        Assert.Contains(rows, r => r.Path == "/old" && r.After == null);
        Assert.Contains(rows, r => r.Path == "/~0new" && r.Before == null && r.After!.Type == JTokenType.Null);
    }

    [Fact]
    public void HistoryBoundsBothActionsAndMemory()
    {
        var h = new EditHistory<string>(2, 10);
        h.Push("a", "b", 2);
        h.Push("b", "c", 2);
        h.Push("c", "d", 2);
        Assert.True(h.Move(false, out _));
        Assert.True(h.Move(false, out var value));
        Assert.Equal("b", value);
        Assert.False(h.Move(false, out _));
        h.Push("b", "too large", 11);
        Assert.False(h.Move(true, out _));
        Assert.False(h.Move(false, out _));
    }
}
