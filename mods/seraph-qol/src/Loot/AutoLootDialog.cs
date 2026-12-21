namespace SeraphQoL.Loot;

/// <summary>Delay only the latest local dialog. Never retry a server transfer.</summary>
internal sealed class AutoLootDialog
{
    private long _entityId;
    private long _deadline;
    private Action? _open;
    private Action<bool>? _release;
    public long RequestId { get; private set; }

    public bool Defer(long entityId, long now, Action open, Action<bool>? release = null)
    {
        if (_open != null && _entityId == entityId)
        {
            Reset();
            return false;
        }

        Cancel(entityId);
        RequestId++;
        _entityId = entityId;
        _deadline = now + 1500;
        _open = open;
        _release = release;
        return true;
    }

    public void Complete(long entityId, long requestId, bool leftovers)
    {
        if (_entityId != entityId || requestId != RequestId) return;
        var open = _open;
        var release = _release;
        Reset();
        if (leftovers) open?.Invoke();
        else release?.Invoke(false);
    }

    public void Tick(long now)
    {
        if (_open != null && now >= _deadline) Complete(_entityId, RequestId, true);
    }

    public void Reset()
    {
        _open = null;
        _release = null;
    }

    public void Cancel(long nextEntity)
    {
        var release = _release;
        Reset();
        if (nextEntity != _entityId) release?.Invoke(true);
    }
}
