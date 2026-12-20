namespace SeraphQoL.Loot;

/// <summary>Delay only the latest local dialog. Never retry a server transfer.</summary>
internal sealed class AutoLootDialog
{
    private long _entityId;
    private long _deadline;
    private Action? _open;

    public bool Defer(long entityId, long now, Action open)
    {
        if (_open != null && _entityId == entityId)
        {
            Reset();
            return false;
        }

        _entityId = entityId;
        _deadline = now + 1500;
        _open = open;
        return true;
    }

    public void Complete(long entityId, bool leftovers)
    {
        if (_entityId != entityId) return;
        var open = _open;
        Reset();
        if (leftovers) open?.Invoke();
    }

    public void Tick(long now)
    {
        if (_open != null && now >= _deadline) Complete(_entityId, true);
    }

    public void Reset() => _open = null;
}
