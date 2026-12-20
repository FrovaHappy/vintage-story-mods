namespace SeraphQoL.Inventory.ItemEvents;

public readonly record struct NotificationView(ItemNotification Notification, double Alpha);

/// <summary>Bounded presentation queue. Only a rendered frame starts a card's clock.</summary>
public sealed class NotificationService(int waitingLimit = 128)
{
    private sealed class Card(ItemNotification notification, long now)
    {
        public ItemNotification Notification = notification;
        public long LastChange = now;
        public long? Started;
    }

    private readonly List<Card> _cards = new();
    private readonly List<NotificationView> _frame = new();
    public int Count => _cards.Count;
    public int PeakCount { get; private set; }
    public long Summarized { get; private set; }

    public void Clear()
    {
        _cards.Clear();
        _frame.Clear();
    }

    public void Accept(JournalEntry entry, long now, int visible, int duration,
        Func<ItemKey, string> name, string summary)
    {
        var e = entry.Activity;
        if (!e.Visible) return;
        string sign = ItemEventReconciler.IsPossession(e.Destination.Kind) ? "+" : "-";
        var group = _cards.FindLast(c => !c.Notification.IsSummary && c.Notification.Item == e.Item
            && c.Notification.Kind == e.Kind && c.Notification.Sign == sign
            && now - c.LastChange <= 500 && c.Notification.Quantity <= int.MaxValue - e.Quantity
            && (c.Started == null || now - c.Started.Value < duration * 0.75));
        if (group != null)
        {
            group.Notification = group.Notification with
            {
                Quantity = group.Notification.Quantity + e.Quantity,
                TotalAfter = entry.PossessionAfter
            };
            group.LastChange = now;
            return;
        }

        bool overflow = _cards.Count >= Math.Max(1, visible) + Math.Max(0, waitingLimit);
        if (overflow)
        {
            Summarized++;
            var pending = _cards.Find(c => c.Notification.IsSummary && c.Started == null);
            if (pending != null)
            {
                pending.Notification = pending.Notification with { Quantity = pending.Notification.Quantity + 1 };
                return;
            }
        }
        var notification = new ItemNotification(e.EventId, now, e.Item, overflow ? summary : name(e.Item),
            overflow ? 1 : e.Quantity, overflow ? null : entry.PossessionAfter, e.Kind,
            overflow ? "+" : sign, overflow);
        _cards.Add(new Card(notification, now));
        PeakCount = Math.Max(PeakCount, Count);
    }

    public IReadOnlyList<NotificationView> Frame(long now, int visible, int duration)
    {
        _frame.Clear();
        for (int i = 0; i < _cards.Count && _frame.Count < visible;)
        {
            Card card = _cards[i];
            card.Started ??= now;
            double progress = (now - card.Started.Value) / (double)Math.Max(1, duration);
            if (progress >= 1)
            {
                _cards.RemoveAt(i);
                continue;
            }
            _frame.Add(new(card.Notification, Math.Min(1, (1 - progress) * 4)));
            i++;
        }
        return _frame;
    }
}
