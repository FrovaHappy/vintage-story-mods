using Vintagestory.API.Common;

namespace Comerciantes;

/// <summary>Stage the entire exchange before publishing any change to player slots.</summary>
public sealed class TradeDelivery(IReadOnlyList<ItemSlot> bag)
{
    private readonly Dictionary<ItemSlot, ItemStack?> _after = [];
    private readonly Dictionary<ItemSlot, ItemStack?> _before = [];
    private bool _failed;

    private ItemStack? Planned(ItemSlot slot) => _after.GetValueOrDefault(slot, slot.Itemstack);

    private static bool Same(ItemStack? a, ItemStack? b) => a == null ? b == null :
        b != null && a.Collectible.Code.Equals(b.Collectible.Code) && a.ToBytes().AsSpan().SequenceEqual(b.ToBytes());

    private void Set(ItemSlot slot, ItemStack? stack, int count)
    {
        if (!_before.ContainsKey(slot)) _before[slot] = slot.Itemstack?.Clone();
        var copy = count == 0 ? null : stack!.Clone();
        if (copy != null) copy.StackSize = count;
        _after[slot] = copy;
    }

    public bool Remove(ItemSlot slot, int count)
    {
        var current = Planned(slot);
        if (_failed || current == null || count <= 0 || count > current.StackSize)
        {
            _failed = true;
            return false;
        }
        Set(slot, current, current.StackSize - count);
        return true;
    }

    public bool Debit(int count)
    {
        foreach (var slot in bag)
        {
            var stack = Planned(slot);
            if (stack?.Collectible.Code.ToString() != "game:gear-rusty") continue;
            int take = Math.Min(count, stack.StackSize);
            if (!Remove(slot, take)) return false;
            count -= take;
            if (count == 0) return true;
        }
        _failed = true;
        return false;
    }

    public bool Put(ItemStack template, int count)
    {
        var source = new DummySlot(template.Clone());
        source.Itemstack!.StackSize = 1;
        foreach (bool empty in new[] { false, true })
        foreach (var slot in bag)
        {
            var current = Planned(slot);
            if (empty != (current == null)) continue;
            if (current != null)
            {
                var single = current.Clone();
                single.StackSize = 1;
                if (!Same(single, source.Itemstack)) continue;
            }
            if (slot is not DummySlot && !slot.CanHold(source)) continue;
            int size = current?.StackSize ?? 0;
            int room = Math.Min(slot.MaxSlotStackSize, template.Collectible.MaxStackSize) - size;
            if (room <= 0) continue;
            int add = Math.Min(room, count);
            Set(slot, template, size + add);
            count -= add;
            if (count == 0) return true;
        }
        _failed = true;
        return false;
    }

    public bool Commit(Action apply, Action undo)
    {
        if (_failed || _before.Any(p => !Same(p.Key.Itemstack, p.Value))) return false;
        _failed = true;
        bool started = false;
        try
        {
            foreach (var (slot, stack) in _after) slot.Itemstack = stack;
            started = true;
            apply();
            foreach (var slot in _after.Keys) slot.MarkDirty();
            return true;
        }
        catch (Exception)
        {
            foreach (var (slot, stack) in _before) slot.Itemstack = stack;
            if (started) undo();
            foreach (var slot in _before.Keys)
                try { slot.MarkDirty(); } catch (Exception) { /* Restored; a failing listener must not block other slots. */ }
            return false;
        }
    }
}
