namespace ValleyLedger.Core;

/// <summary>Game-independent real-stack movement. No item is created from a network payload.</summary>
internal interface IStacks<T> where T : class
{
    int Count(T item);
    int Limit(T item);
    void SetCount(T item, int count);
    bool Compatible(T a, T b);
    T SplitCopy(T item, int count);
}

internal static class Transfer
{
    /// <summary>Moves at most requested. Existing slots are never removed or reordered.</summary>
    public static int Move<T>(IList<T?> source, int slot, IList<T?> destination, int capacity, int requested, IStacks<T> stacks) where T : class
    {
        if (ReferenceEquals(source, destination) || slot < 0 || slot >= source.Count || requested <= 0 || capacity <= 0)
            return 0;
        T? item = source[slot];
        if (item is null || stacks.Count(item) <= 0) return 0;
        int remaining = Math.Min(requested, stacks.Count(item)), moved = 0;
        for (int i = 0; i < Math.Min(destination.Count, capacity) && remaining > 0; i++)
        {
            T? target = destination[i];
            if (target is null || ReferenceEquals(item, target) || !stacks.Compatible(item, target)) continue;
            int n = Math.Min(remaining, Math.Max(0, stacks.Limit(target) - stacks.Count(target)));
            if (n == 0) continue;
            // Game setters for ordinary objects are synchronous; do not yield within a move.
            stacks.SetCount(target, stacks.Count(target) + n);
            stacks.SetCount(item, stacks.Count(item) - n);
            remaining -= n; moved += n;
        }
        for (int i = 0; i < capacity && remaining > 0; i++)
        {
            if (i < destination.Count && destination[i] is not null) continue;
            int n = Math.Min(remaining, Math.Max(1, stacks.Limit(item)));
            bool whole = n == stacks.Count(item);
            T part = whole ? item : stacks.SplitCopy(item, n);
            if (i < destination.Count) destination[i] = part; else destination.Add(part);
            if (whole) source[slot] = null;
            else stacks.SetCount(item, stacks.Count(item) - n);
            remaining -= n; moved += n;
            if (whole) return moved;
        }
        if (stacks.Count(item) == 0) source[slot] = null;
        return moved;
    }
}

/// <summary>A connection/session-scoped monotonic fence. Old requests never execute again, even when response cache expires.</summary>
internal sealed class RequestFence
{
    private readonly Dictionary<long, long> highest = new();
    public bool Accept(long player, long sequence)
    {
        if (sequence <= 0 || (highest.TryGetValue(player, out long last) && sequence <= last)) return false;
        highest[player] = sequence;
        return true;
    }
    public void Clear() => highest.Clear();
}
