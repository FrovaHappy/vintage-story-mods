namespace SeraphQoL.Loot;

// One gate per connection. Zero denotes the server's vanilla opening, never a wire request.
internal sealed class AutoLootGate
{
    public const int WindowMs = 1000;
    private long _lastRequest;
    private long _entity;
    private long _pending;
    private long _until;

    public long Observe(long entityId, long requestId, long now)
    {
        if (requestId != 0)
        {
            if (requestId <= _lastRequest) return 0;
            _lastRequest = requestId;
        }

        if (now < _until && entityId == _entity && (requestId == 0) != (_pending == 0))
        {
            _until = 0;
            return requestId == 0 ? _pending : requestId;
        }

        _entity = entityId;
        _pending = requestId;
        _until = now + WindowMs;
        return 0;
    }

    public bool Expire(long request)
    {
        if (_until == 0 || _pending != request || request <= 0) return false;
        _until = 0;
        return true;
    }
}
