using ValleyLedger.Core;

internal static class BatchChecks
{
    public static void Register(Action<string, Action> test, Action<bool, string> check)
    {
        var stacks = new TestStacks();
        TransferCandidate<TestItem> Candidate(TestContainer box, params TestItem[] items) => new(box, items);
        TransferBatch<TestItem> Withdraw(List<TestItem?> target, int amount, params TransferCandidate<TestItem>[] candidates)
            => TransferBatch<TestItem>.Withdraw(candidates, target, () => 12, amount, stacks);
        void Complete(TransferBatch<TestItem> batch) { for (int i = 0; i < 20 && !batch.IsFinished; i++) batch.Tick(i); check(batch.IsFinished, "batch did not complete"); }

        test("batch withdraw spans chests with real references and exact partial quantity", () =>
        {
            TestItem a = new("ore", 3), b = new("ore", 9); var one = new TestContainer(a); var two = new TestContainer(b); List<TestItem?> bag = new();
            var batch = Withdraw(bag, 7, Candidate(one, a), Candidate(two, b)); Complete(batch);
            check(batch.Receipt!.Moved == 7 && one.Values[0] is null && b.Count == 5 && bag[0]!.Count == 7, "wrong totals");
            check(ReferenceEquals(bag[0], a) && !one.IsLocked && !two.IsLocked, "whole item identity or lock cleanup lost");
        });
        test("batch can withdraw a specifically selected unstackable object", () =>
        {
            TestItem tool = new("tool", 1, limit: 1); var box = new TestContainer(tool); List<TestItem?> bag = new();
            var batch = Withdraw(bag, 1, Candidate(box, tool)); Complete(batch);
            check(batch.Receipt!.Moved == 1 && ReferenceEquals(bag[0], tool), "unstackable item selection used stack compatibility");
        });
        test("batch skips a busy chest without releasing another lock", () =>
        {
            TestItem a = new("ore", 8), b = new("ore", 8); var one = new TestContainer(a) { Busy = true }; var two = new TestContainer(b); List<TestItem?> bag = new();
            var batch = Withdraw(bag, 4, Candidate(one, a), Candidate(two, b)); Complete(batch);
            check(batch.Receipt!.Moved == 4 && batch.Receipt.BusyContainers == 1 && a.Count == 8 && one.Busy && one.Releases == 0, "busy lock was touched");
        });
        test("batch ignores a container removed before requesting a lock", () =>
        {
            TestItem a = new("ore", 8); var box = new TestContainer(a) { Available = false }; List<TestItem?> bag = new();
            var batch = Withdraw(bag, 4, Candidate(box, a)); Complete(batch);
            check(batch.Receipt!.Moved == 0 && batch.Receipt.StaleContainers == 1 && box.Requests == 0 && a.Count == 8, "removed chest changed");
        });
        test("batch rechecks availability after delayed acquisition", () =>
        {
            TestItem a = new("ore", 8); var box = new TestContainer(a) { Deferred = true }; List<TestItem?> bag = new();
            var batch = Withdraw(bag, 4, Candidate(box, a)); batch.Tick(0); box.Available = false; box.Grant(); Complete(batch);
            check(batch.Receipt!.Moved == 0 && a.Count == 8 && box.Releases == 1 && !box.IsLocked, "removed chest mutated after wait");
        });
        test("batch never substitutes another same-ID object in a stale slot", () =>
        {
            TestItem a = new("ore", 8), replacement = new("ore", 8); var box = new TestContainer(a) { Deferred = true }; List<TestItem?> bag = new();
            var batch = Withdraw(bag, 4, Candidate(box, a)); batch.Tick(0); box.Values[0] = replacement; box.Grant(); Complete(batch);
            check(batch.Receipt!.Moved == 0 && replacement.Count == 8 && bag.Count == 0, "replacement item was moved");
        });
        test("batch locates the original object after a chest slot reorder", () =>
        {
            TestItem a = new("ore", 8); var box = new TestContainer(a) { Deferred = true }; List<TestItem?> bag = new();
            var batch = Withdraw(bag, 4, Candidate(box, a)); batch.Tick(0); box.Values.Insert(0, null); box.Grant(); Complete(batch);
            check(batch.Receipt!.Moved == 4 && a.Count == 4 && box.Values[0] is null, "reordered source was not found by reference");
        });
        test("batch deposits across capacities and preserves whole remainder identity", () =>
        {
            TestItem a = new("ore", 8, limit: 10), existing = new("ore", 8, limit: 10); var one = new TestContainer(existing) { Limit = 1 }; var two = new TestContainer() { Limit = 1 }; List<TestItem?> bag = new() { a };
            var batch = TransferBatch<TestItem>.Deposit(new[] { one, two }, bag, 0, a, 8, stacks); Complete(batch);
            check(batch.Receipt!.Moved == 8 && existing.Count == 10 && bag[0] is null && ReferenceEquals(two.Values[0], a) && a.Count == 6, "deposit split/remainder wrong");
        });
        test("batch deposit rejects a different object replacing the selected backpack slot", () =>
        {
            TestItem a = new("ore", 8), replacement = new("ore", 8); var box = new TestContainer() { Deferred = true }; List<TestItem?> bag = new() { a };
            var batch = TransferBatch<TestItem>.Deposit(new[] { box }, bag, 0, a, 4, stacks); batch.Tick(0); bag[0] = replacement; box.Grant();
            check(batch.Receipt?.End == TransferEnd.SourceChanged && box.Values.Count == 0 && replacement.Count == 8 && !box.IsLocked, "replacement backpack item deposited");
        });
        test("batch cancellation prevents all late-acquisition mutations", () =>
        {
            TestItem a = new("ore", 8); var box = new TestContainer(a) { Deferred = true }; List<TestItem?> bag = new();
            var batch = Withdraw(bag, 4, Candidate(box, a)); batch.Tick(0); batch.Cancel(); box.Grant();
            check(batch.Receipt?.End == TransferEnd.Cancelled && a.Count == 8 && bag.Count == 0 && box.Releases == 1 && !box.IsLocked, "cancelled callback mutated or retained lock");
        });
        test("batch timeout is monotonic and a late callback only releases its lease", () =>
        {
            TestItem a = new("ore", 8); var box = new TestContainer(a) { Deferred = true }; List<TestItem?> bag = new();
            var batch = TransferBatch<TestItem>.Withdraw(new[] { Candidate(box, a) }, bag, () => 12, 4, stacks, 10);
            batch.Tick(100); batch.Tick(109); check(!batch.IsFinished, "timeout too early"); batch.Tick(110); box.Grant();
            check(batch.Receipt?.End == TransferEnd.TimedOut && a.Count == 8 && bag.Count == 0 && box.Releases == 1, "late timeout callback changed items");
        });
        test("batch duplicate acquisition callback does not execute movement twice", () =>
        {
            TestItem a = new("ore", 8); var box = new TestContainer(a) { Deferred = true }; List<TestItem?> bag = new();
            var batch = Withdraw(bag, 4, Candidate(box, a)); batch.Tick(0); box.Grant(); box.Grant(); Complete(batch);
            check(batch.Receipt!.Moved == 4 && a.Count == 4 && bag[0]!.Count == 4 && box.Releases == 1, "duplicate callback repeated movement");
        });
        test("batch old failure callback cannot change a terminal receipt", () =>
        {
            TestItem a = new("ore", 8); var box = new TestContainer(a) { Deferred = true }; List<TestItem?> bag = new();
            var batch = Withdraw(bag, 4, Candidate(box, a)); batch.Tick(0); batch.Cancel(); var receipt = batch.Receipt; box.Fail();
            check(ReferenceEquals(receipt, batch.Receipt) && batch.Receipt!.BusyContainers == 0, "late failure replaced receipt");
        });
        test("batch reads the current runtime backpack capacity after waiting", () =>
        {
            TestItem a = new("ore", 8); var box = new TestContainer(a) { Deferred = true }; List<TestItem?> bag = new(); int capacity = 0;
            var batch = TransferBatch<TestItem>.Withdraw(new[] { Candidate(box, a) }, bag, () => capacity, 4, stacks);
            batch.Tick(0); capacity = 72; box.Grant(); Complete(batch);
            check(batch.Receipt!.Moved == 4, "backpack capacity was captured or hardcoded");
        });
        test("batch cancellation keeps already completed per-chest moves without hidden storage", () =>
        {
            TestItem a = new("ore", 3), b = new("ore", 9); var one = new TestContainer(a); var two = new TestContainer(b); List<TestItem?> bag = new();
            var batch = Withdraw(bag, 8, Candidate(one, a), Candidate(two, b)); batch.Tick(0, maximumContainers: 1); batch.Cancel(); batch.Tick(1);
            check(batch.Receipt?.End == TransferEnd.Cancelled && batch.Receipt.Moved == 3 && bag[0]!.Count == 3 && b.Count == 9 && two.Requests == 0, "partial cancel lost/moved additional items");
        });
        test("batch full destination is a zero-mutation result", () =>
        {
            TestItem a = new("ore", 8); var box = new TestContainer(a); List<TestItem?> bag = Enumerable.Range(0,12).Select(i => (TestItem?)new TestItem("tool"+i,1,limit:1)).ToList();
            var batch = Withdraw(bag, 8, Candidate(box, a)); Complete(batch);
            check(batch.Receipt!.Moved == 0 && a.Count == 8 && !box.IsLocked, "full bag changed source");
        });
        test("batch terminal ticks and cancellation cannot repeat a completed move", () =>
        {
            TestItem a = new("ore", 8); var box = new TestContainer(a); List<TestItem?> bag = new(); var batch = Withdraw(bag, 4, Candidate(box,a)); Complete(batch);
            var receipt=batch.Receipt; batch.Tick(10000); batch.Cancel(); batch.Tick(20000);
            check(ReferenceEquals(receipt,batch.Receipt) && a.Count == 4 && box.Requests == 1, "terminal batch executed again");
        });
        test("batch zero and negative requests never acquire locks", () =>
        {
            foreach (int amount in new[] { 0,-1,int.MinValue })
            { TestItem a=new("ore",8);var box=new TestContainer(a);var batch=Withdraw(new(),amount,Candidate(box,a)); Complete(batch); check(batch.Receipt!.Moved==0 && box.Requests==0 && a.Count==8,"invalid request mutated"); }
        });
        test("batch lock request exception faults closed without implicit retry", () =>
        {
            TestItem a=new("ore",8);var box=new TestContainer(a){ThrowOnRequest=true};var batch=Withdraw(new(),4,Candidate(box,a));Complete(batch);batch.Tick(1000);
            check(batch.Receipt?.End==TransferEnd.Faulted && batch.Receipt.Error is InvalidOperationException && box.Requests==1 && a.Count==8,"request exception retried or hidden");
        });
        test("batch duplicate container handles are processed at most once", () =>
        {
            TestItem a=new("ore",8);var box=new TestContainer(a);List<TestItem?> bag=new();var batch=Withdraw(bag,20,Candidate(box,a),Candidate(box,a));Complete(batch);
            check(batch.Receipt!.Moved==8 && box.Requests==1,"duplicate container processed twice");
        });
    }
}

internal sealed class TestContainer : ITransferContainer<TestItem>
{
    private object? owner;
    private Action<IInventoryLease>? acquired;
    private Action? failed;
    private Lease? lease;
    public List<TestItem?> Values { get; }
    public bool Available { get; set; } = true;
    public bool Deferred { get; set; }
    public bool Busy { get; set; }
    public bool ThrowOnRequest { get; set; }
    public int Limit { get; set; } = 12;
    public int Requests { get; private set; }
    public int Releases { get; private set; }
    public bool IsLocked => Busy || owner is not null;
    public object Key => this;
    public bool IsAvailable => Available;
    public IList<TestItem?> Items => Values;
    public int Capacity => Limit;
    public TestContainer(params TestItem?[] items) => Values = items.ToList();
    public void RequestLease(Action<IInventoryLease> success, Action failure)
    {
        Requests++;
        if (ThrowOnRequest) throw new InvalidOperationException("synthetic request failure");
        if (IsLocked) { failure(); return; }
        acquired = success; failed = failure;
        if (!Deferred) Grant();
    }
    public void Grant()
    {
        if (lease is null) { owner = new object(); lease = new Lease(this, owner); }
        acquired?.Invoke(lease);
    }
    public void Fail() => failed?.Invoke();
    private sealed class Lease : IInventoryLease
    {
        private readonly TestContainer box;
        private readonly object token;
        private bool disposed;
        public Lease(TestContainer box, object token) { this.box = box; this.token = token; }
        public bool IsHeld => !disposed && ReferenceEquals(box.owner, token);
        public void Dispose()
        {
            if (disposed) return; disposed = true;
            if (ReferenceEquals(box.owner, token)) { box.owner = null; box.Releases++; }
        }
    }
}
