using StardewModdingAPI;
using StardewValley;
using StardewValley.Network;
using StardewValley.Objects;
using ValleyLedger.Core;

namespace ValleyLedger.Storage;

/// <summary>Metadata travels over SMAPI; real items travel only through vanilla synchronized inventories.</summary>
internal sealed class StorageService
{
    internal const string Prefix = "ValleyLedger.v1.";
    private readonly IModHelper helper;
    private readonly IMonitor log;
    private readonly string modId;
    private readonly RequestFence fence = new();
    private readonly Dictionary<long, Dictionary<string, Item>> samples = new();
    private readonly Dictionary<long, HostJob> jobs = new();
    private string hostSession = Guid.NewGuid().ToString("N");
    private int generation;
    private long sequence;
    private bool clientLockPending;
    public string Session { get; private set; } = "";
    public Reply View { get; private set; } = new();
    public string Status { get; private set; } = "正在连接房主…";
    public bool Busy { get; private set; }
    public event Action? Changed;

    public StorageService(IModHelper helper, IMonitor log, string modId) { this.helper = helper; this.log = log; this.modId = modId; }
    internal static string InboxId(long id) => Prefix + id + ".in";
    internal static string OutboxId(long id) => Prefix + id + ".out";
    internal static string MutexId(long id) => Prefix + id + ".lock";
    private static IList<Item?> Inbox(long id) => Game1.player.team.GetOrCreateGlobalInventory(InboxId(id));
    private static IList<Item?> Outbox(long id) => Game1.player.team.GetOrCreateGlobalInventory(OutboxId(id));
    private static NetMutex MailLock(long id) => Game1.player.team.GetOrCreateGlobalInventoryMutex(MutexId(id));
    private static int Total(IList<Item?> items) => (int)Math.Min(int.MaxValue, items.Where(i => i is not null).Sum(i => (long)i!.Stack));
    private void Notify(string status) { Status = status; Changed?.Invoke(); }

    public void Reset()
    {
        generation++;
        foreach (HostJob job in jobs.Values) job.Cancel();
        jobs.Clear(); samples.Clear(); fence.Clear(); sequence = 0;
        Session = ""; View = new(); Busy = clientLockPending = false;
        hostSession = Guid.NewGuid().ToString("N");
    }
    public void Refresh()
    {
        if (!Context.IsWorldReady) return;
        Send(new() { Action = "snapshot" });
    }
    private void Send(Envelope message)
    {
        if (Context.IsMainPlayer) Receive(Game1.player.UniqueMultiplayerID, message);
        else helper.Multiplayer.SendMessage(message, "request", new[] { modId }, new[] { Game1.MasterPlayer.UniqueMultiplayerID });
    }
    public void OnReply(Reply reply)
    {
        if (reply.Protocol != 1) { Notify("房主的协议版本不兼容，请安装相同版本。"); return; }
        Session = reply.Session; View = reply;
        if (reply.Transaction) Busy = false;
        Notify(reply.Message);
    }
    private void Respond(long player, long seq, string message, bool transaction)
    {
        List<Chest> chests = WorldStorage.GetChests();
        List<StockGroup> groups = WorldStorage.Group(chests);
        samples[player] = groups.ToDictionary(g => g.Token, g => g.Sample);
        // Only the host creates these synchronized inventories. Unfinished transit survives disconnect/save.
        _ = MailLock(player);
        Reply reply = new()
        {
            Session = hostSession, Sequence = seq, Message = message, Transaction = transaction,
            ChestCount = chests.Count, Inbox = Total(Inbox(player)), Outbox = Total(Outbox(player)),
            Stock = groups.Select(g => new StockRow { Token = g.Token, ItemId = g.Sample.QualifiedItemId,
                Name = g.Sample.DisplayName, EnglishName = g.Sample.Name, Quality = g.Sample.Quality, Count = g.Count }).ToList()
        };
        if (player == Game1.player.UniqueMultiplayerID) OnReply(reply);
        else helper.Multiplayer.SendMessage(reply, "reply", new[] { modId }, new[] { player });
    }
    public void Receive(long sender, Envelope request)
    {
        if (!Context.IsMainPlayer || !Context.IsWorldReady) return;
        if (sender != Game1.player.UniqueMultiplayerID && helper.Multiplayer.GetConnectedPlayer(sender) is null) return;
        if (request.Protocol != 1) { Respond(sender, request.Sequence, "协议版本不同，请所有使用者安装相同版本。", true); return; }
        if (request.Action == "snapshot")
        {
            Respond(sender, request.Sequence, jobs.ContainsKey(sender) ? "房主正在处理取放…" : "库存已刷新。", false);
            return;
        }
        if (request.Session != hostSession) { Respond(sender, request.Sequence, "连接已更新，请刷新后重新操作。", true); return; }
        if (request.Action is not ("withdraw" or "deposit")) return;
        if (jobs.ContainsKey(sender)) { Respond(sender, request.Sequence, "上一次取放还在进行，请稍候。", true); return; }
        if (!fence.Accept(sender, request.Sequence)) { Respond(sender, request.Sequence, "此请求已处理，不会重复取放；可查看或收回中转物品。", true); return; }
        Item? sample = null;
        if (request.Action == "withdraw" && (request.Amount is < 1 or > 9999 || !samples.TryGetValue(sender, out var index) || !index.TryGetValue(request.Token, out sample)))
        { Respond(sender, request.Sequence, "库存选择已过期或数量无效，请刷新后重选。", true); return; }
        NetMutex gate = MailLock(sender);
        if (gate.IsLocked()) { Respond(sender, request.Sequence, "中转库存正在使用，请稍后重试。", true); return; }
        int epoch = generation;
        HostJob job = new(sender, request, sample, WorldStorage.GetChests(), gate, epoch,
            () => generation, (message) => { jobs.Remove(sender); if (epoch == generation && Context.IsWorldReady) Respond(sender, request.Sequence, message, true); }, log);
        jobs[sender] = job;
        gate.RequestLock(job.Acquired, () => job.Fail("未能锁定中转库存，请重试。"));
    }
    public void Tick()
    {
        foreach (HostJob job in jobs.Values.ToArray()) job.Tick();
    }
    public void Withdraw(StockRow row, int amount)
    {
        if (Busy || Session.Length == 0 || amount is < 1 or > 9999) return;
        Busy = true; Notify("正在向房主申请取出…");
        Send(new() { Session = Session, Sequence = ++sequence, Action = "withdraw", Token = row.Token, Amount = amount });
    }
    private bool TryMailbox(out long id)
    {
        id = Game1.player.UniqueMultiplayerID;
        var team = Game1.player.team;
        if (!team.globalInventories.ContainsKey(InboxId(id)) || !team.globalInventories.ContainsKey(OutboxId(id)) || !team.globalInventoryMutexes.ContainsKey(MutexId(id)))
        { Notify("中转库存尚未同步，请稍后刷新再试。"); return false; }
        return true;
    }
    public void Deposit(int backpackSlot, int amount)
    {
        if (Busy || amount is < 1 or > 9999 || Session.Length == 0 || !TryMailbox(out long id)) return;
        WithClientLock(id, () =>
        {
            int n = Transfer.Move(Game1.player.Items, backpackSlot, Outbox(id), 72, amount, GameStacks.Instance);
            if (n == 0) { Notify("未能存入中转库存，请检查物品与空间。"); return; }
            Busy = true;
            Dispatch(new() { Session = Session, Sequence = ++sequence, Action = "deposit" });
        }, releaseBeforeContinuation: true);
    }
    public void FlushDeposit()
    {
        if (Busy || Session.Length == 0) return;
        Busy = true; Send(new() { Session = Session, Sequence = ++sequence, Action = "deposit" });
    }
    public void Recover()
    {
        if (Busy || !TryMailbox(out long id)) return;
        WithClientLock(id, () =>
        {
            int n = 0;
            foreach (IList<Item?> source in new[] { Inbox(id), Outbox(id) })
                for (int i = 0; i < source.Count; i++) n += Transfer.Move(source, i, Game1.player.Items, Game1.player.MaxItems, int.MaxValue, GameStacks.Instance);
            Notify(n > 0 ? $"已收回 {n} 件物品；空间不足的仍在中转库存。" : "没有可收回物品，或背包空间不足；也可能仍在等待网络同步。");
        });
    }
    public void Collect()
    {
        if (Busy || !TryMailbox(out long id)) return;
        WithClientLock(id, () =>
        {
            int n = 0; IList<Item?> inbox = Inbox(id);
            for (int i = 0; i < inbox.Count; i++) n += Transfer.Move(inbox, i, Game1.player.Items, Game1.player.MaxItems, int.MaxValue, GameStacks.Instance);
            Notify(n > 0 ? $"已放入背包 {n} 件；未装下的物品可用“收回中转”领取。" : "未取到物品：请检查背包，稍后用“收回中转”重试。");
        });
    }
    private void WithClientLock(long id, Action action, bool releaseBeforeContinuation = false)
    {
        if (clientLockPending) return;
        NetMutex gate = MailLock(id);
        if (gate.IsLocked()) { Notify("中转库存正被锁定，请稍后重试。"); return; }
        clientLockPending = true; int epoch = generation;
        gate.RequestLock(() =>
        {
            clientLockPending = false;
            if (epoch != generation || !Context.IsWorldReady) { if (gate.IsLockHeld()) gate.ReleaseLock(); return; }
            // Deposit must release before asking the host to acquire the same mutex.
            if (releaseBeforeContinuation)
            {
                int n = 0;
                // The action stages and sends; defer the send until after release via an outbound queue.
                deferred = new();
                try { action(); n = deferred.Count; }
                finally { if (gate.IsLockHeld()) gate.ReleaseLock(); }
                Queue<Action> pending = deferred; deferred = null;
                foreach (Action send in pending) send();
                _ = n;
            }
            else
            {
                try { action(); } finally { if (gate.IsLockHeld()) gate.ReleaseLock(); }
                Refresh();
            }
        }, () => { clientLockPending = false; Notify("未能锁定中转库存，请稍后重试。"); });
    }
    private Queue<Action>? deferred;
    internal void Dispatch(Envelope message)
    {
        if (deferred is not null) deferred.Enqueue(() => Send(message)); else Send(message);
    }

    private sealed class HostJob
    {
        private readonly long owner;
        private readonly Envelope request;
        private readonly Item? sample;
        private readonly List<Chest> chests;
        private readonly NetMutex gate;
        private readonly int epoch;
        private readonly Func<int> getEpoch;
        private readonly Action<string> completed;
        private readonly IMonitor log;
        private int index, moved, ticks;
        private bool acquired, waiting, ended;
        public HostJob(long owner, Envelope request, Item? sample, List<Chest> chests, NetMutex gate, int epoch, Func<int> getEpoch, Action<string> completed, IMonitor log)
        { this.owner = owner; this.request = request; this.sample = sample; this.chests = chests; this.gate = gate; this.epoch = epoch; this.getEpoch = getEpoch; this.completed = completed; this.log = log; }
        public void Acquired() { if (ended || epoch != getEpoch()) { if (gate.IsLockHeld()) gate.ReleaseLock(); return; } acquired = true; }
        public void Cancel() { ended = true; if (acquired && gate.IsLockHeld()) gate.ReleaseLock(); }
        public void Fail(string message)
        {
            if (ended) return;
            ended = true;
            if (acquired && gate.IsLockHeld()) gate.ReleaseLock();
            completed(message);
        }
        public void Tick()
        {
            if (ended || epoch != getEpoch()) return;
            if (++ticks > 600) { Fail("取放已停止等待；已移动的真实物品仍在中转库存，可稍后收回。请勿重复点击。"); return; }
            if (!acquired || waiting) return;
            if (index >= chests.Count || (request.Action == "withdraw" && moved >= request.Amount))
            {
                Fail(request.Action == "withdraw" ? $"已取出 {moved} 件至中转库存，点击“领取到背包”。忙碌箱子已跳过。" : $"已向箱子存入 {moved} 件。未存下的物品可“收回中转”，或稍后“继续存入”。"); return;
            }
            Chest chest = chests[index++]; NetMutex mutex = chest.GetMutex();
            if (mutex.IsLocked() || !WorldStorage.GetChests().Contains(chest)) return;
            waiting = true;
            mutex.RequestLock(() =>
            {
                try
                {
                    if (ended || epoch != getEpoch() || !gate.IsLockHeld() || !WorldStorage.GetChests().Contains(chest)) return;
                    var items = chest.GetItemsForPlayer(Game1.MasterPlayer.UniqueMultiplayerID);
                    if (request.Action == "withdraw")
                    {
                        for (int i = 0; i < items.Count && moved < request.Amount; i++)
                            if (items[i] is Item item && sample is not null && GameStacks.Instance.Compatible(sample, item))
                                moved += Transfer.Move(items, i, Inbox(owner), 72, request.Amount - moved, GameStacks.Instance);
                    }
                    else
                    {
                        IList<Item?> outbox = Outbox(owner);
                        for (int i = 0; i < outbox.Count; i++) moved += Transfer.Move(outbox, i, items, chest.GetActualCapacity(), int.MaxValue, GameStacks.Instance);
                    }
                }
                catch (Exception ex) { log.Log($"Transfer interrupted; transit inventory is retained. {ex}", LogLevel.Error); Fail("取放异常已停止；请保留日志，收回中转物品并检查库存。"); }
                finally { if (mutex.IsLockHeld()) mutex.ReleaseLock(); waiting = false; }
            }, () => waiting = false);
        }
    }
}
