using Modules.Utils;
using SeraphQoL.Config;
using SeraphQoL.Inventory;
using SystemUI;
using Vintagestory.API.Client;
using Vintagestory.API.Config;

namespace SeraphQoL.Client;

public enum ActivityHistoryFilter
{
    All,
    PickupsOnly,
    DropsOnly
}

/// <summary>
/// Graphical dialog displaying the chronologically ordered activity history of item pickups and drops.
/// </summary>
public sealed class GuiDialogItemActivityHistory : UiDialogBase
{
    private readonly ItemActivityTracker _tracker;
    private readonly SeraphQoLClientConfig _config;
    private readonly ItemActivityCardRenderer _cards;
    private ActivityHistoryFilter _currentFilter = ActivityHistoryFilter.All;

    protected override string ComposerKey => "seraphqol-item-activity-history";
    protected override string DialogTitle => Lang.Get("seraphqol:itemactivity-history-title");
    protected override double DialogWidth => 580;
    protected override double DialogHeight => 420;

    public GuiDialogItemActivityHistory(
        ICoreClientAPI capi,
        SeraphQoLClientConfig config,
        ItemActivityTracker tracker,
        SystemUITheme? theme = null) : base(capi, theme)
    {
        _config = config;
        _tracker = tracker;
        _cards = new ItemActivityCardRenderer(capi);
        _tracker.ActivityRecorded += _ => RefreshIfOpen();
        _tracker.HistoryCleared += RefreshIfOpen;
    }

    private void RefreshIfOpen()
    {
        if (IsOpened())
        {
            RefreshView();
        }
    }

    protected override void ComposeContent(GuiComposer composer, ElementBounds contentBounds)
    {
        ElementBounds filterRowBounds = ElementBounds.Fixed(0, 0, DialogWidth, 30);
        ElementBounds btnAllBounds = ElementBounds.Fixed(0, 0, 80, 26);
        ElementBounds btnPickupsBounds = ElementBounds.Fixed(90, 0, 110, 26);
        ElementBounds btnDropsBounds = ElementBounds.Fixed(210, 0, 110, 26);
        ElementBounds btnClearBounds = ElementBounds.Fixed(DialogWidth - 120, 0, 120, 26);

        ElementBounds listBounds = ElementBounds.Fixed(0, 36, DialogWidth, DialogHeight - 44);

        var history = _tracker.GetHistory();
        long nowMs = capi.World?.ElapsedMilliseconds ?? 0;

        var filtered = history.Where(r => _currentFilter switch
        {
            ActivityHistoryFilter.PickupsOnly => r.ActivityType == ItemActivityType.PickedUp ||
                                                 r.ActivityType == ItemActivityType.RetrievedFromContainer,
            ActivityHistoryFilter.DropsOnly => r.ActivityType == ItemActivityType.Dropped ||
                                               r.ActivityType == ItemActivityType.StoredInContainer,
            _ => true
        }).ToList();

        composer
            .AddSmallButton(Lang.Get("seraphqol:itemactivity-filter-all"), () => SetFilter(ActivityHistoryFilter.All), btnAllBounds, EnumButtonStyle.Normal, "btnAll")
            .AddSmallButton(Lang.Get("seraphqol:itemactivity-filter-pickups"), () => SetFilter(ActivityHistoryFilter.PickupsOnly), btnPickupsBounds, EnumButtonStyle.Normal, "btnPickups")
            .AddSmallButton(Lang.Get("seraphqol:itemactivity-filter-drops"), () => SetFilter(ActivityHistoryFilter.DropsOnly), btnDropsBounds, EnumButtonStyle.Normal, "btnDrops")
            .AddSmallButton(Lang.Get("seraphqol:itemactivity-clear"), OnClearHistory, btnClearBounds, EnumButtonStyle.Normal, "btnClear");

        if (filtered.Count == 0)
        {
            var rtb = new UiRichTextBuilder(capi, Theme);
            rtb.Muted(Lang.Get("seraphqol:itemactivity-history-empty")).NewLine();
            composer.AddRichtext(rtb.Build(), listBounds, "historyText");
            return;
        }

        composer.AddInteractiveElement(
            new ItemActivityHistoryListElement(
                capi,
                listBounds,
                _cards,
                filtered,
                nowMs,
                _config.ItemActivityShowTotalInPossession),
            "historyList");
    }

    private bool SetFilter(ActivityHistoryFilter filter)
    {
        if (_currentFilter == filter) return true;

        _currentFilter = filter;
        if (ModDebug.Enabled)
        {
            ModDebug.LogThrottled(
                "ItemActivity/History",
                "filter",
                1000,
                "{0}",
                ItemActivityLogFormatter.FormatHistory($"filter-{filter}", null, _tracker.GetHistory().Count));
        }
        RefreshView();
        return true;
    }

    private bool OnClearHistory()
    {
        _tracker.Clear();
        RefreshView();
        return true;
    }

    public void Reset()
    {
        _cards.Clear();
    }

    public override void Dispose()
    {
        _cards.Dispose();
        base.Dispose();
    }
}
