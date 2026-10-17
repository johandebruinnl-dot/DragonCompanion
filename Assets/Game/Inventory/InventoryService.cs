using System;
using System.Collections.Generic;

namespace DragonCompanion
{
    [Serializable]
    public class SlotSave
    {
        public int slot;
        public string item;
        public int count;
    }

    public class ItemStack
    {
        public string ItemId;
        public int Count;
        public ItemStack(string id, int count) { ItemId = id; Count = count; }
    }

    /// <summary>
    /// The Storage Ring: exactly 20 quick-inventory slots, each holding up to 20 of one stackable item
    /// (non-stackables occupy a slot each). All mutating operations are transactional: they either fully
    /// succeed or leave the ring unchanged, except Add() which reports the overflow it could not place.
    /// Pure C# — no rendering dependencies — so it is unit-tested in EditMode.
    /// </summary>
    public class InventoryService
    {
        public const int SlotCount = 20;
        public const int MaxStack = 20;

        readonly ItemStack[] _slots;
        readonly Func<string, ItemDef> _lookup;

        public event Action Changed;

        public InventoryService(Func<string, ItemDef> lookup, int slotCount = SlotCount)
        {
            _lookup = lookup ?? (id => null);
            _slots = new ItemStack[slotCount];
        }

        public int Capacity => _slots.Length;

        public ItemStack Get(int index) => index >= 0 && index < _slots.Length ? _slots[index] : null;

        public int FreeSlots
        {
            get { int n = 0; foreach (var s in _slots) if (s == null) n++; return n; }
        }

        /// <summary>Stack limit for an item (clamped 1..20). Unknown items return 0 and are rejected.</summary>
        public int StackLimit(string itemId)
        {
            var def = _lookup(itemId);
            if (def == null) return 0;
            return Math.Max(1, Math.Min(MaxStack, def.stackLimit));
        }

        public int Count(string itemId)
        {
            int n = 0;
            foreach (var s in _slots) if (s != null && s.ItemId == itemId) n += s.Count;
            return n;
        }

        public bool Has(string itemId, int amount) => Count(itemId) >= amount;

        /// <summary>How many of this item could be added right now.</summary>
        public int SpaceFor(string itemId)
        {
            int limit = StackLimit(itemId);
            if (limit == 0) return 0;
            int space = 0;
            foreach (var s in _slots)
            {
                if (s == null) space += limit;
                else if (s.ItemId == itemId) space += Math.Max(0, limit - s.Count);
            }
            return space;
        }

        public bool CanAdd(string itemId, int amount) => amount > 0 && SpaceFor(itemId) >= amount;

        /// <summary>Adds as many as fit (existing stacks first, then empty slots). Returns the overflow not added.</summary>
        public int Add(string itemId, int amount)
        {
            if (amount <= 0) return 0;
            int limit = StackLimit(itemId);
            if (limit == 0) return amount;
            int remaining = amount;
            for (int i = 0; i < _slots.Length && remaining > 0; i++)
            {
                var s = _slots[i];
                if (s == null || s.ItemId != itemId || s.Count >= limit) continue;
                int put = Math.Min(limit - s.Count, remaining);
                s.Count += put;
                remaining -= put;
            }
            for (int i = 0; i < _slots.Length && remaining > 0; i++)
            {
                if (_slots[i] != null) continue;
                int put = Math.Min(limit, remaining);
                _slots[i] = new ItemStack(itemId, put);
                remaining -= put;
            }
            if (remaining != amount) Changed?.Invoke();
            return remaining;
        }

        /// <summary>All-or-nothing add.</summary>
        public bool TryAddAll(string itemId, int amount)
        {
            if (!CanAdd(itemId, amount)) return false;
            Add(itemId, amount);
            return true;
        }

        /// <summary>All-or-nothing removal (takes from the last stacks first).</summary>
        public bool Remove(string itemId, int amount)
        {
            if (amount <= 0) return true;
            if (Count(itemId) < amount) return false;
            int remaining = amount;
            for (int i = _slots.Length - 1; i >= 0 && remaining > 0; i--)
            {
                var s = _slots[i];
                if (s == null || s.ItemId != itemId) continue;
                int take = Math.Min(s.Count, remaining);
                s.Count -= take;
                remaining -= take;
                if (s.Count == 0) _slots[i] = null;
            }
            Changed?.Invoke();
            return true;
        }

        public bool RemoveAt(int index, int amount)
        {
            var s = Get(index);
            if (s == null || amount <= 0 || s.Count < amount) return false;
            s.Count -= amount;
            if (s.Count == 0) _slots[index] = null;
            Changed?.Invoke();
            return true;
        }

        /// <summary>Requirement check for several items at once (used by research, promotion, crafting).</summary>
        public bool HasAll(IEnumerable<MaterialRequirement> reqs)
        {
            foreach (var r in reqs) if (Count(r.item) < r.count) return false;
            return true;
        }

        /// <summary>Removes several items atomically: nothing is removed unless everything is available.</summary>
        public bool RemoveAll(IList<MaterialRequirement> reqs)
        {
            var totals = new Dictionary<string, int>();
            foreach (var r in reqs) { totals.TryGetValue(r.item, out int t); totals[r.item] = t + r.count; }
            foreach (var kv in totals) if (Count(kv.Key) < kv.Value) return false;
            foreach (var kv in totals) Remove(kv.Key, kv.Value);
            return true;
        }

        /// <summary>
        /// Moves a stack between slots: into an empty slot it moves; onto the same stackable item it merges
        /// (remainder stays in the source); onto a different item it swaps.
        /// </summary>
        public bool Move(int from, int to)
        {
            if (from == to || Get(from) == null || to < 0 || to >= _slots.Length) return false;
            var src = _slots[from];
            var dst = _slots[to];
            if (dst == null)
            {
                _slots[to] = src;
                _slots[from] = null;
            }
            else if (dst.ItemId == src.ItemId && StackLimit(src.ItemId) > 1)
            {
                int limit = StackLimit(src.ItemId);
                int put = Math.Min(limit - dst.Count, src.Count);
                if (put <= 0) { _slots[to] = src; _slots[from] = dst; }
                else
                {
                    dst.Count += put;
                    src.Count -= put;
                    if (src.Count == 0) _slots[from] = null;
                }
            }
            else
            {
                _slots[to] = src;
                _slots[from] = dst;
            }
            Changed?.Invoke();
            return true;
        }

        /// <summary>Splits 'amount' off a stack into the first empty slot.</summary>
        public bool Split(int index, int amount)
        {
            var s = Get(index);
            if (s == null || amount <= 0 || amount >= s.Count) return false;
            int empty = Array.IndexOf(_slots, null);
            if (empty < 0) return false;
            s.Count -= amount;
            _slots[empty] = new ItemStack(s.ItemId, amount);
            Changed?.Invoke();
            return true;
        }

        public void Clear()
        {
            for (int i = 0; i < _slots.Length; i++) _slots[i] = null;
            Changed?.Invoke();
        }

        public List<SlotSave> ToSave()
        {
            var list = new List<SlotSave>();
            for (int i = 0; i < _slots.Length; i++)
                if (_slots[i] != null) list.Add(new SlotSave { slot = i, item = _slots[i].ItemId, count = _slots[i].Count });
            return list;
        }

        /// <summary>Restores from save data, dropping unknown items and clamping invalid counts.</summary>
        public int LoadFrom(List<SlotSave> data)
        {
            for (int i = 0; i < _slots.Length; i++) _slots[i] = null;
            int rejected = 0;
            if (data != null)
            {
                foreach (var s in data)
                {
                    int limit = StackLimit(s.item);
                    if (limit == 0 || s.count <= 0 || s.slot < 0 || s.slot >= _slots.Length || _slots[s.slot] != null) { rejected++; continue; }
                    _slots[s.slot] = new ItemStack(s.item, Math.Min(limit, s.count));
                }
            }
            Changed?.Invoke();
            return rejected;
        }
    }
}
