using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;

namespace SeraphQoL.Backpacks;

// One synchronous world-thread resize. Never spawn overflow during a reversible step.
internal sealed class BackpackResize
{
    private readonly Dictionary<ItemStack, ITreeAttribute> _before = new(ReferenceEqualityComparer.Instance);
    private readonly Queue<Action> _drops = new();

    public void Capture(ItemStack bag)
    {
        if (!_before.ContainsKey(bag)) _before.Add(bag, bag.Clone().Attributes);
    }

    public void Defer(Action drop) => _drops.Enqueue(drop);

    public void Restore()
    {
        _drops.Clear();
        foreach (var (bag, attributes) in _before) bag.Attributes = attributes;
        _before.Clear();
    }

    public void Finish()
    {
        _before.Clear();
        while (_drops.TryDequeue(out var drop)) drop();
    }
}
