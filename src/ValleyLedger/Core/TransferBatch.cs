namespace ValleyLedger.Core;

/// <summary>A single-use lease. Dispose must be idempotent and must never release somebody else's lock.</summary>
internal interface IInventoryLease : IDisposable
{
    bool IsHeld { get; }
}

/// <summary>Main-thread access to a real inventory, not a display DTO or a factory.</summary>
internal interface ITransferContainer<T> where T : class
{
    object Key { get; }
    bool IsAvailable { get; }
    IList<T?> Items { get; }
    int Capacity { get; }
    void RequestLease(Action<IInventoryLease> acquired, Action failed);
}

internal sealed record TransferCandidate<T>(ITransferContainer<T> Container, IReadOnlyList<T> ExpectedItems) where T : class;
internal enum TransferEnd { Completed, Cancelled, TimedOut, SourceChanged, Faulted }
internal sealed record TransferReceipt(int Requested, int Moved, int BusyContainers, int StaleContainers, TransferEnd End, Exception? Error);

/// <summary>
/// One click may span multiple chests. Every individual move is guarded and synchronous;
/// waiting/cancellation never leaves items in a hidden inventory. Previously completed moves
/// remain completed on cancellation. A late callback can only dispose its own lease.
/// </summary>
internal sealed class TransferBatch<T> where T : class
{
    private readonly IReadOnlyList<TransferCandidate<T>> candidates;
    private readonly IList<T?> backpack;
    private readonly Func<int> backpackCapacity;
    private readonly IStacks<T> stacks;
    private readonly T? depositItem;
    private readonly int depositSlot;
    private readonly int targetAmount;
    private readonly long timeoutMilliseconds;
    private object? pending;
    private int index, moved, busy, stale;
    private long waitingSince;
    public int Requested { get; }
    public bool IsFinished => Receipt is not null;
    public TransferReceipt? Receipt { get; private set; }

    private TransferBatch(IEnumerable<TransferCandidate<T>> candidates, IList<T?> backpack, Func<int> capacity,
        int requested, IStacks<T> stacks, int depositSlot, T? depositItem, long timeoutMilliseconds)
    {
        HashSet<object> seen = new(ReferenceEqualityComparer.Instance);
        this.candidates = candidates.Where(c => seen.Add(c.Container.Key)).ToArray();
        this.backpack = backpack;
        backpackCapacity = capacity;
        this.stacks = stacks;
        this.depositSlot = depositSlot;
        this.depositItem = depositItem;
        this.timeoutMilliseconds = Math.Max(1, timeoutMilliseconds);
        Requested = Math.Max(0, requested);
        targetAmount = depositItem is null ? Requested : Math.Min(Requested, Math.Max(0, stacks.Count(depositItem)));
    }
    public static TransferBatch<T> Withdraw(IEnumerable<TransferCandidate<T>> candidates, IList<T?> backpack,
        Func<int> capacity, int amount, IStacks<T> stacks, long timeoutMilliseconds = 10000)
        => new(candidates, backpack, capacity, amount, stacks, -1, null, timeoutMilliseconds);
    public static TransferBatch<T> Deposit(IEnumerable<ITransferContainer<T>> containers, IList<T?> backpack,
        int slot, T expectedItem, int amount, IStacks<T> stacks, long timeoutMilliseconds = 10000)
        => new(containers.Select(c => new TransferCandidate<T>(c, Array.Empty<T>())), backpack, () => 0,
            amount, stacks, slot, expectedItem, timeoutMilliseconds);

    public void Tick(long monotonicMilliseconds, int maximumContainers = 4)
    {
        if (IsFinished) return;
        if (pending is not null)
        {
            if (monotonicMilliseconds - waitingSince >= timeoutMilliseconds) Finish(TransferEnd.TimedOut);
            return;
        }
        for (int step = 0; step < Math.Max(1, maximumContainers) && !IsFinished && pending is null; step++)
        {
            if (moved >= targetAmount || index >= candidates.Count) { Finish(TransferEnd.Completed); break; }
            if (depositItem is not null && !DepositSourceMatches()) { Finish(TransferEnd.SourceChanged); break; }
            TransferCandidate<T> candidate = candidates[index++];
            object request = new();
            try
            {
                if (!candidate.Container.IsAvailable) { stale++; continue; }
                pending = request; waitingSince = monotonicMilliseconds;
                candidate.Container.RequestLease(lease => Acquired(request, candidate, lease), () => Failed(request));
            }
            catch (Exception ex) { Finish(TransferEnd.Faulted, ex); }
        }
    }
    private void Acquired(object request, TransferCandidate<T> candidate, IInventoryLease lease)
    {
        try
        {
            if (IsFinished || !ReferenceEquals(pending, request)) return;
            if (!lease.IsHeld || !candidate.Container.IsAvailable) { stale++; return; }
            if (depositItem is not null)
            {
                if (!DepositSourceMatches()) { Finish(TransferEnd.SourceChanged); return; }
                moved += Transfer.Move(backpack, depositSlot, candidate.Container.Items, candidate.Container.Capacity,
                    targetAmount - moved, stacks);
            }
            else
            {
                // Reference identity also supports unstackable tools/items; stack compatibility alone cannot select those.
                foreach (T expected in candidate.ExpectedItems.Distinct<T>(ReferenceEqualityComparer.Instance))
                {
                    int slot = FindReference(candidate.Container.Items, expected);
                    if (slot < 0) { stale++; continue; }
                    moved += Transfer.Move(candidate.Container.Items, slot, backpack, backpackCapacity(), targetAmount - moved, stacks);
                    if (moved >= targetAmount) break;
                }
            }
        }
        catch (Exception ex) { Finish(TransferEnd.Faulted, ex); }
        finally
        {
            try { lease.Dispose(); }
            catch (Exception ex) { Finish(TransferEnd.Faulted, ex); }
            if (ReferenceEquals(pending, request)) pending = null;
        }
    }
    private void Failed(object request)
    {
        if (IsFinished || !ReferenceEquals(pending, request)) return;
        pending = null; busy++;
    }
    private bool DepositSourceMatches() => depositSlot >= 0 && depositSlot < backpack.Count && ReferenceEquals(backpack[depositSlot], depositItem);
    private static int FindReference(IList<T?> inventory, T item)
    {
        for (int i = 0; i < inventory.Count; i++) if (ReferenceEquals(inventory[i], item)) return i;
        return -1;
    }
    public void Cancel() { if (!IsFinished) Finish(TransferEnd.Cancelled); }
    private void Finish(TransferEnd end, Exception? error = null)
    {
        if (IsFinished) return;
        pending = null;
        Receipt = new(Requested, moved, busy, stale, end, error);
    }
}
