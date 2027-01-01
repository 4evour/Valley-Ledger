using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.Objects;
using ValleyLedger.Catalog;
using ValleyLedger.Core;
using ValleyLedger.Storage;

namespace ValleyLedger.Runtime;

internal sealed class PolicyRequest
{
    public int Protocol { get; set; } = 1;
    public string Nonce { get; set; } = "";
    public int NativeTransferVersion { get; set; }
}
internal sealed class PolicyReply
{
    public int Protocol { get; set; } = 1;
    public string Nonce { get; set; } = "";
    public string Session { get; set; } = "";
    public bool Creative { get; set; }
    public int NativeTransferVersion { get; set; }
}

/// <summary>No transit inventories or save-data hooks. Creative actions only affect the local farmer.</summary>
internal sealed partial class LedgerSession
{
    private readonly IModHelper helper;
    private readonly IMonitor monitor;
    private readonly ModConfig config;
    private readonly string modId;
    private readonly CreativeGate gate = new();
    private readonly SnapshotInbox snapshots = new();
    private readonly PeerTransferRuntime peers;
    private string peerStatus = "";
    public bool BlockMenuExit => peers.Busy;
    private readonly Dictionary<long, long> lastSnapshotRequests = new();
    private readonly Dictionary<long, string> peerNonces = new();
    private string session = "";
    private long retrySnapshotAt;
    private int snapshotRetries;
    private TransferBatch<Item>? transfer;
    private readonly StockView<StockGroup, LedgerItem> stockView;
    private IReadOnlyDictionary<string, StockGroup> groups => stockView.Groups;
    public bool TransferBusy => transfer is not null || peers.Busy;
    public bool CanTransfer => Context.IsWorldReady && !peers.Suspended && (Context.IsMainPlayer || peers.Available) && !TransferBusy;
    public void LogUiFailure(string message, Exception error) => monitor.Log($"{message}: {error}", LogLevel.Error);
    public ItemCatalog Catalog { get; }
    public KnowledgeBook Knowledge { get; private set; } = KnowledgeBook.Empty;
    public string KnowledgeLoadWarning { get; private set; } = "";
    private void LoadKnowledge()
    {
        string path = Path.Combine(helper.DirectoryPath, "assets", "knowledge", "ledger.json");
        if (!File.Exists(path)) { KnowledgeLoadWarning = Knowledge.ItemCount > 0 ? "百科文件缺失；仍显示此前通过结构校验的离线资料。" : "未附离线百科数据；不是物品没有用途。"; return; }
        try { Knowledge = KnowledgeBook.Load(path); KnowledgeLoadWarning = ""; }
        catch (Exception ex)
        {
            KnowledgeLoadWarning = "新百科文件未通过结构或分发元数据校验；仍显示上一份已校验资料（如有），请查看日志。";
            monitor.Log($"Knowledge import rejected without replacing the previous book: {ex}", LogLevel.Error);
        }
    }
    public IReadOnlyList<LedgerItem> Stock => stockView.Rows;
    public int ChestCount => stockView.ChestCount;
    public bool CreativeEnabled => Context.IsWorldReady && (Context.IsMainPlayer ? config.EnableCreativeMode : gate.Enabled);
    public string Status { get; private set; } = "加载农场后可查看共享库存与离线百科。";
    public int Revision { get; private set; }
    public LedgerSession(IModHelper helper, IMonitor monitor, ModConfig config, string modId)
    { this.helper = helper; this.monitor = monitor; this.config = config; preferences = CopyPreferences(config); this.modId = modId; stockView = new(group => group.Token, () => Revision++); Catalog = new(monitor); peers = new(helper, monitor, modId, ExecutePeerTransfer); }

    public void Begin()
    {
        Reset(); ApplySavedPreferences(); session = Guid.NewGuid().ToString("N"); peers.Begin(session); LoadKnowledge(); Catalog.Load(Knowledge.ItemName);
        if (!Context.IsMainPlayer)
        {
            gate.Begin(Game1.MasterPlayer.UniqueMultiplayerID);
            snapshots.Begin(gate.Host);
            directories.Begin(gate.Host);
            peerWasBusy = false;
            RequestPolicy();
        }
        Refresh();
    }
    public void Reset()
    {
        peers.Reset(); peerStatus = ""; transfer?.Cancel(); transfer = null; stockView.ClearAll(); snapshots.Reset(); directories.Reset();
        lastSnapshotRequests.Clear(); lastDirectoryRequests.Clear(); gate.Reset(); peerNonces.Clear(); session = ""; Catalog.Clear();
        hostBoxesByChest = new(ReferenceEqualityComparer.Instance); hostBoxesByToken = new(StringComparer.Ordinal);
        boxes = Array.Empty<BoxRow>(); lastOutcome = ""; peerWasBusy = false; transferTargetLabel = "";
        retrySnapshotAt = 0; snapshotRetries = 0; retryDirectoryAt = 0; directoryRetries = 0;
        transferChests = new(); transferBefore = new(ReferenceEqualityComparer.Instance); transferSample = null; Revision++;
    }
    public void Refresh()
    {
        if (!Context.IsWorldReady) return;
        lastOutcome = "";
        if (!Context.IsMainPlayer)
        {
            // The host scans its entire world. A local partial-map scan must never masquerade as global inventory.
            RequestStockSnapshot(); RequestBoxDirectory(); RequestPolicy(); Revision++; return;
        }
        try
        {
            ScanHostStock();
            Status = $"已汇总 {ChestCount} 个普通箱子。跨箱汇总可自动取放；逐个箱子可只操作当前箱。";
        }
        catch (Exception ex)
        { stockView.ClearStock(); Status = "库存读取失败；未修改任何物品。详见 SMAPI 日志。"; monitor.Log(ex.ToString(), LogLevel.Error); }
        Revision++;
    }
    private StockScan<StockGroup, LedgerItem> ScanHostStock()
    {
        StockScan<StockGroup, LedgerItem> scan = stockView.Publish(StageHostStock);
        PublishHostBoxes();
        return scan;
    }
    private StockScan<StockGroup, LedgerItem> StageHostStock()
    {
        var chests = WorldStorage.GetChests();
        List<StockGroup> next = WorldStorage.Group(chests);
        HashSet<string> reused = new(StringComparer.Ordinal);
        foreach (StockGroup group in next)
        {
            StockGroup? old = groups.Values.FirstOrDefault(previous => !reused.Contains(previous.Token)
                && (previous.Sources.Any(a => group.Sources.Any(b => ReferenceEquals(a.Item, b.Item)))
                    || GameStacks.Instance.Compatible(previous.Sample, group.Sample)));
            if (old is not null) { group.Token = old.Token; reused.Add(old.Token); }
        }
        LedgerItem[] rows = next.Select(g => new LedgerItem { Key = g.Token,
            ItemId = g.Sample.QualifiedItemId, Name = g.Sample.DisplayName, InternalName = g.Sample.Name,
            Description = g.Sample.getDescription(), Quality = g.Sample.Quality, Count = g.Count, Icon = g.Sample,
            Category = ItemCategories.For(g.Sample.QualifiedItemId, g.Sample.Category, ItemRegistry.GetData(g.Sample.QualifiedItemId)?.ObjectType) }).ToArray();
        return new StockScan<StockGroup, LedgerItem>(chests.Count, next, rows);
    }
    private void RequestStockSnapshot(bool announce = true, bool retry = false)
    {
        if (!Context.IsWorldReady || Context.IsMainPlayer || snapshots.Nonce.Length == 0) return;
        if (!retry) { retrySnapshotAt = 0; snapshotRetries = 0; }
        SnapshotRequest request = snapshots.Request(Environment.TickCount64);
        helper.Multiplayer.SendMessage(request, "stock-snapshot-request-v1", new[] { modId }, new[] { snapshots.Host });
        if (announce) Status = "正在向房主请求全地图普通箱子库存；刷新前显示上次完整快照（如有）。";
    }
    private void SendStockSnapshot(long peer, SnapshotRequest request)
    {
        if (request.Protocol != 1 || !Guid.TryParseExact(request.Nonce, "N", out _) || request.Sequence <= 0
            || !helper.Multiplayer.GetConnectedPlayers().Any(player => player.PlayerID == peer)) return;
        long now = Environment.TickCount64;
        string error = "";
        SnapshotRow[] rows = Array.Empty<SnapshotRow>();
        if (lastSnapshotRequests.TryGetValue(peer, out long last) && now - last < 1000) error = "rate-limited";
        else
        {
            lastSnapshotRequests[peer] = now;
            try
            {
                if (stockView.TryPublish<SnapshotRow[]>(StageHostStock, SnapshotPage.PageSize * SnapshotPage.MaximumPages,
                    scan => scan.Rows.Select(row => new SnapshotRow(row.Key, row.ItemId, row.Name, row.InternalName, row.Quality, row.Count)).ToArray(),
                    out SnapshotRow[] published)) { rows = published; PublishHostBoxes(); }
                else error = "too-many-rows";
            }
            catch (Exception ex) { error = "scan-failed"; monitor.Log(ex.ToString(), LogLevel.Error); }
        }
        int count = Math.Max(1, (rows.Length + SnapshotPage.PageSize - 1) / SnapshotPage.PageSize);
        for (int index = 0; index < count; index++)
            helper.Multiplayer.SendMessage(new SnapshotPage { Nonce = request.Nonce, Sequence = request.Sequence, Session = session,
                Index = index, Pages = count, TotalRows = rows.Length, Chests = ChestCount, Error = error,
                Rows = rows.Skip(index * SnapshotPage.PageSize).Take(SnapshotPage.PageSize).ToArray() },
                "stock-snapshot-page-v1", new[] { modId }, new[] { peer });
    }
    private void ReceiveStockSnapshot(long peer, SnapshotPage page)
    {
        SnapshotResult result = snapshots.Accept(peer, page, Environment.TickCount64);
        if (result == SnapshotResult.Completed)
        {
            retrySnapshotAt = 0; snapshotRetries = 0;
            // ID-based icons/descriptions are display-only. They never enter any transfer inventory.
            var catalog = Catalog.Items.ToDictionary(row => row.ItemId, StringComparer.Ordinal);
            stockView.ShowSnapshot(snapshots.Rows.Select(row => new LedgerItem { Key = row.Token, ItemId = row.ItemId, Name = row.Name,
                InternalName = row.InternalName, Quality = row.Quality, Count = row.Count,
                Category = catalog.GetValueOrDefault(row.ItemId)?.Category ?? ItemCategories.Other,
                Description = catalog.GetValueOrDefault(row.ItemId)?.Description ?? "本机没有此物品的有效说明，可能需要安装与房主相同的内容 Mod。" }).ToArray(), snapshots.Chests);
            Status = $"房主全地图库存快照：{ChestCount} 个普通箱子，{Stock.Count} 组物品。数量可能变化，取放时会重新核对。";
            Revision++;
        }
        else if (result == SnapshotResult.Rejected)
        {
            if (snapshots.Error == "rate-limited" && snapshotRetries < 5)
            {
                snapshotRetries++; retrySnapshotAt = Environment.TickCount64 + 1200;
                Status = "房主库存快照请求过快；稍后自动重试，当前仍显示上次完整快照。";
            }
            else
            {
                retrySnapshotAt = 0;
                Status = $"房主库存快照未更新（{snapshots.Error}）；仅保留上次完整快照。可稍后刷新。";
            }
            Revision++;
        }
    }
    public void Tick()
    {
        bool wasBusy = peerWasBusy;
        peers.Tick();
        SyncPeerStatus();
        peerWasBusy = peers.Busy;
        if (!Context.IsMainPlayer && wasBusy && !peerWasBusy)
        {
            if (peers.State == "completed")
            {
                lastOutcome = peers.Detail.Length > 0 ? peers.Detail : peers.Status;
                RequestStockSnapshot(announce: false);
                RequestBoxDirectory(announce: false);
                Revision++;
            }
            else if (peers.State is "rejected" or "cancelled")
            {
                lastOutcome = peers.Status;
                Revision++;
            }
        }
        if (peers.Busy && Context.IsWorldReady && Game1.activeClickableMenu is not ValleyLedger.UI.LedgerMenu)
            Game1.activeClickableMenu = new ValleyLedger.UI.LedgerMenu(this);
        if (snapshots.Tick(Environment.TickCount64))
        { Status = "房主库存快照等待超时；显示上次完整快照（如有），不是实时库存。请刷新重试。"; Revision++; }
        if (directories.Tick(Environment.TickCount64))
        { Status = "房主逐箱目录等待超时；显示上次完整目录（如有），不是实时库存。请刷新重试。"; Revision++; }
        long now = Environment.TickCount64;
        if (retrySnapshotAt > 0 && now >= retrySnapshotAt && Context.IsWorldReady && !Context.IsMainPlayer && !snapshots.Pending)
        { retrySnapshotAt = 0; RequestStockSnapshot(announce: false, retry: true); }
        if (retryDirectoryAt > 0 && now >= retryDirectoryAt && Context.IsWorldReady && !Context.IsMainPlayer && !directories.Pending)
        { retryDirectoryAt = 0; RequestBoxDirectory(announce: false, retry: true); }
        if (transfer is null) return;
        if (!Context.IsWorldReady || !Context.IsMainPlayer) transfer.Cancel();
        else transfer.Tick(Environment.TickCount64);
        CompleteTransfer();
    }
    public void CancelTransfer()
    { peers.CancelPrepare(); transfer?.Cancel(); CompleteTransfer(); }
    public void SetSaving(bool value) { peers.Suspended = value; if (value) CancelTransfer(); }
    private void SyncPeerStatus()
    {
        if (peerStatus == peers.Status) return;
        peerStatus = peers.Status;
        if (!Context.IsMainPlayer && peers.State != "disabled") { Status = peerStatus; Revision++; }
    }
    private PeerTransferExecution ExecutePeerTransfer(long player, PeerTransferMessage request)
    {
        try
        {
            var root = PeerTransferRuntime.Root(player); Farmer farmer = root.Value;
            bool withdraw = request.Direction == "withdraw";
            bool targeted = request.Target.Length > 0;
            TransferBatch<Item> batch;
            List<Chest> candidates = new();
            Dictionary<Chest, int> before = new(ReferenceEqualityComparer.Instance);
            Item? sample = null;
            string targetLabel = "";
            try { ScanHostStock(); }
            catch (Exception ex)
            {
                monitor.Log($"Host stock scan failed before peer movement: {ex}", LogLevel.Error);
                return new(request.Before, Array.Empty<byte>(), 0, "库存读取失败，未执行取放。");
            }
            if (withdraw)
            {
                if (!groups.TryGetValue(request.Token, out StockGroup? group))
                    return new(request.Before, Array.Empty<byte>(), 0, "所选物品来源已变化，请刷新库存。");
                sample = group.Sample;
                if (targeted)
                {
                    if (!hostBoxesByToken.TryGetValue(request.Target, out HostBox? target))
                        return new(request.Before, Array.Empty<byte>(), 0, "目标箱子已变化、被移走或不可用；未取出物品，未从其他箱子补。");
                    targetLabel = BoxLabel(target.Row);
                    Item[] items = group.Sources.Where(source => ReferenceEquals(source.Chest, target.Chest))
                        .Select(source => source.Item).ToArray();
                    if (items.Length == 0)
                        return new(request.Before, Array.Empty<byte>(), 0, $"{targetLabel} 中已没有所选物品；未取出物品，未从其他箱子补。");
                    candidates.Add(target.Chest);
                    before[target.Chest] = MeasureCompatible(target.Chest, sample);
                    batch = TransferBatch<Item>.Withdraw(new[]
                    {
                        new TransferCandidate<Item>(Container(target.Chest), items)
                    }, farmer.Items, () => farmer.MaxItems, request.Amount, GameStacks.Instance);
                }
                else
                {
                    var all = group.Sources.GroupBy<StockSource, Chest>(source => source.Chest, ReferenceEqualityComparer.Instance)
                        .Select(sources => new TransferCandidate<Item>(Container(sources.Key), sources.Select(source => source.Item).ToArray())).ToArray();
                    foreach (TransferCandidate<Item> candidate in all)
                    {
                        Chest chest = (Chest)candidate.Container.Key;
                        candidates.Add(chest);
                        before[chest] = MeasureCompatible(chest, sample);
                    }
                    batch = TransferBatch<Item>.Withdraw(all, farmer.Items, () => farmer.MaxItems, request.Amount, GameStacks.Instance);
                }
            }
            else
            {
                if (request.Slot < 0 || request.Slot >= farmer.Items.Count || farmer.Items[request.Slot] is not Item item)
                    return new(request.Before, Array.Empty<byte>(), 0, "背包物品已变化，请重新选择。");
                sample = item;
                if (targeted)
                {
                    if (!hostBoxesByToken.TryGetValue(request.Target, out HostBox? target))
                        return new(request.Before, Array.Empty<byte>(), 0, "目标箱子已变化、被移走或不可用；未存入物品，未转存其他箱子。");
                    targetLabel = BoxLabel(target.Row);
                    candidates.Add(target.Chest);
                    before[target.Chest] = MeasureCompatible(target.Chest, item);
                    batch = TransferBatch<Item>.Deposit(new[] { Container(target.Chest) }, farmer.Items,
                        request.Slot, item, request.Amount, GameStacks.Instance);
                }
                else
                {
                    candidates = WorldStorage.GetChests();
                    foreach (Chest chest in candidates) before[chest] = MeasureCompatible(chest, item);
                    batch = TransferBatch<Item>.Deposit(candidates.Select(Container), farmer.Items,
                        request.Slot, item, request.Amount, GameStacks.Instance);
                }
            }
            PeerTransferExecution result = NativePeerTransfer.Execute(root, request, batch, Environment.TickCount64);
            TransferReceipt? receipt = batch.Receipt;
            List<(string Label, int Count)> moves = new();
            if (sample is not null)
            {
                foreach (Chest chest in candidates)
                {
                    int after = MeasureCompatible(chest, sample);
                    int movedHere = withdraw ? before.GetValueOrDefault(chest) - after : after - before.GetValueOrDefault(chest);
                    if (movedHere > 0) moves.Add((LabelForChest(chest), movedHere));
                }
            }
            string detail = TransferNarrative.Describe(withdraw, targetLabel, receipt?.Requested ?? request.Amount, result.Moved,
                receipt?.End ?? TransferEnd.Completed, receipt?.BusyContainers ?? 0, receipt?.StaleContainers ?? 0, moves);
            // The affected peer receives the guarded packet; observers receive the same native
            // Farmer delta through the game's normal queue. Real ordering remains an in-game test.
            try
            {
                if (result.Delta.Length > 0)
                    foreach (Farmer observer in Game1.otherFarmers.Values.Where(f => f.UniqueMultiplayerID != player && f != Game1.player))
                        observer.queueMessage(0, farmer, player, result.Delta);
            }
            catch (Exception ex) { monitor.Log($"Native observer queue failed after real movement; preserve result: {ex}", LogLevel.Error); }
            // A display-only refresh failure must not discard an already serialized real receipt.
            try { ScanHostStock(); }
            catch (Exception ex) { monitor.Log($"Stock refresh failed after real movement; preserve result: {ex}", LogLevel.Error); }
            return new(result.After, result.Delta, result.Moved, detail);
        }
        catch (Exception ex) { monitor.Log($"Host peer transfer failed; never repeat movement: {ex}", LogLevel.Error); throw; }
    }
    private void CompleteTransfer()
    {
        if (transfer?.Receipt is not TransferReceipt receipt) return;
        transfer = null;
        Refresh();
        if (receipt.End == TransferEnd.Faulted)
        {
            Status = "取放异常，可能已完成部分移动；请停止重试并保留日志。不会自动生成或补发物品。";
            lastOutcome = Status;
            monitor.Log(receipt.Error?.ToString() ?? "Unknown transfer failure", LogLevel.Error);
        }
        else
        {
            string summary = DescribeHostCompletion(receipt);
            Status = summary;
            lastOutcome = summary;
        }
        transferTargetLabel = ""; transferChests = new(); transferBefore = new(ReferenceEqualityComparer.Instance); transferSample = null;
        Revision++;
    }
    private NativeChestContainer Container(Chest chest)
    {
        string epoch = session;
        return new NativeChestContainer(chest, Game1.MasterPlayer.UniqueMultiplayerID,
            () => epoch == session && Context.IsWorldReady && Context.IsMainPlayer && WorldStorage.GetChests().Contains(chest),
            mutex => mutex.Update(Game1.getOnlineFarmers()));
    }
    public void Withdraw(LedgerItem? selected, int amount)
    {
        if (!CanTransfer) { Status = TransferBusy ? "正在执行取放，请等待完成。" : peers.Suspended ? "正在存档，请稍候再取放。" : peers.Status; return; }
        if (!Context.IsMainPlayer)
        {
            if (selected is null || !Stock.Any(row => row.Key == selected.Key) || !CreativeGate.ValidAmount(amount))
            { Status = "请选择房主完整库存快照中的物品和有效数量。"; return; }
            lastOutcome = "";
            peers.Start("withdraw", selected.Key, -1, amount); SyncPeerStatus(); Revision++; return;
        }
        if (selected is null || !CreativeGate.ValidAmount(amount) || !groups.TryGetValue(selected.Key, out StockGroup? group))
        { Status = "请选择当前箱子库存中的物品和 1—9999 的数量；目录项不是实物来源。"; return; }
        StartHostAutoWithdraw(group, amount);
    }
    public void Deposit(int slot, Item? expectedItem, int amount)
    {
        if (!CanTransfer) { Status = TransferBusy ? "正在执行取放，请等待完成。" : peers.Suspended ? "正在存档，请稍候再取放。" : peers.Status; return; }
        if (expectedItem is null || !CreativeGate.ValidAmount(amount) || slot < 0 || slot >= Game1.player.Items.Count || !ReferenceEquals(Game1.player.Items[slot], expectedItem))
        { Status = "请选择本人背包中尚未变化的物品和有效数量。"; return; }
        if (!Context.IsMainPlayer) { lastOutcome = ""; peers.Start("deposit", "", slot, amount); SyncPeerStatus(); Revision++; return; }
        StartHostAutoDeposit(slot, expectedItem, amount);
    }
    private void RequestPolicy()
    {
        if (!Context.IsWorldReady || Context.IsMainPlayer || gate.Nonce.Length == 0) return;
        helper.Multiplayer.SendMessage(new PolicyRequest { Nonce = gate.Nonce, NativeTransferVersion = PeerTransferWire.ProtocolVersion }, "creative-policy-request", new[] { modId }, new[] { gate.Host });
    }
    public void Receive(ModMessageReceivedEventArgs e)
    {
        if (!Context.IsWorldReady || e.FromModID != modId) return;
        try
        {
            if (e.Type == PeerTransferRuntime.MessageType) peers.Receive(e.FromPlayerID, e.ReadAs<PeerTransferMessage>());
            else if (e.Type == "stock-snapshot-request-v1" && Context.IsMainPlayer)
                SendStockSnapshot(e.FromPlayerID, e.ReadAs<SnapshotRequest>());
            else if (e.Type == "stock-snapshot-page-v1" && !Context.IsMainPlayer)
                ReceiveStockSnapshot(e.FromPlayerID, e.ReadAs<SnapshotPage>());
            else if (e.Type == "box-directory-request-v1" && Context.IsMainPlayer)
                SendBoxDirectory(e.FromPlayerID, e.ReadAs<BoxDirectoryRequest>());
            else if (e.Type == "box-directory-page-v1" && !Context.IsMainPlayer)
                ReceiveBoxDirectory(e.FromPlayerID, e.ReadAs<BoxDirectoryPage>());
            else if (e.Type == "creative-policy-request" && Context.IsMainPlayer)
            {
                PolicyRequest request = e.ReadAs<PolicyRequest>();
                if (request.Protocol != 1 || request.Nonce.Length is not 32 || !Guid.TryParseExact(request.Nonce, "N", out _)
                    || !helper.Multiplayer.GetConnectedPlayers().Any(p => p.PlayerID == e.FromPlayerID)) return;
                if (peerNonces.TryGetValue(e.FromPlayerID, out string? oldNonce) && oldNonce != request.Nonce) return;
                peerNonces[e.FromPlayerID] = request.Nonce;
                bool native = request.NativeTransferVersion == PeerTransferWire.ProtocolVersion && peers.Register(e.FromPlayerID, request.Nonce);
                SendPolicy(e.FromPlayerID, request.Nonce, native);
            }
            else if (e.Type == "creative-policy" && !Context.IsMainPlayer)
            {
                PolicyReply reply = e.ReadAs<PolicyReply>();
                if (reply.Protocol == 1 && gate.Apply(e.FromPlayerID, reply.Nonce, reply.Session, reply.Creative))
                { peers.ApplyPolicy(e.FromPlayerID, reply.Session, reply.Nonce, reply.NativeTransferVersion == PeerTransferWire.ProtocolVersion); Revision++; }
            }
        }
        catch (Exception ex) { monitor.Log($"Rejected malformed ledger message: {ex.Message}", LogLevel.Warn); }
    }
    public void Connected(long peer)
    {
        if (!Context.IsMainPlayer && Context.IsWorldReady && peer == Game1.MasterPlayer.UniqueMultiplayerID)
        { RequestPolicy(); if (!snapshots.Pending) RequestStockSnapshot(); if (!directories.Pending) RequestBoxDirectory(); }
    }
    public void Disconnected(long peer)
    {
        peers.Disconnected(peer); peerNonces.Remove(peer); lastSnapshotRequests.Remove(peer); lastDirectoryRequests.Remove(peer);
        if (peer == gate.Host)
        {
            gate.Reset(); snapshots.Reset(); directories.Reset(); retrySnapshotAt = 0; snapshotRetries = 0;
            retryDirectoryAt = 0; directoryRetries = 0; boxes = Array.Empty<BoxRow>(); stockView.ClearStock();
            Status = "与房主的连接已断开；已清空旧会话库存。"; Revision++;
        }
    }
    private void SendPolicy(long peer, string nonce, bool native = false) => helper.Multiplayer.SendMessage(
        new PolicyReply { Nonce = nonce, Session = session, Creative = config.EnableCreativeMode,
            NativeTransferVersion = native ? PeerTransferWire.ProtocolVersion : 0 }, "creative-policy", new[] { modId }, new[] { peer });
    public void SetCreative(bool enabled)
    {
        if (!Context.IsWorldReady || !Context.IsMainPlayer) return;
        if (TransferBusy) { Status = "取放尚未结束，请完成后再修改设置。"; Revision++; return; }
        ModConfig next = CopyPreferences(preferences); next.EnableCreativeMode = enabled;
        if (!SavePreferences(next)) return;
        config.EnableCreativeMode = enabled;
        foreach (var pair in peerNonces) SendPolicy(pair.Key, pair.Value);
        Status = enabled ? "房主已开启独立生成模式；生成不会扣除箱子库存。" : "房主已关闭独立生成模式。"; Revision++;
    }
    public void Generate(LedgerItem? selected, int amount, int quality)
    {
        if (TransferBusy) { Status = "取放尚未结束，请完成后再生成。"; return; }
        if (!CreativeEnabled) { Status = "生成模式未启用：由房主明确开启，默认关闭。"; return; }
        if (selected is null || !CreativeGate.ValidAmount(amount) || !CreativeGate.ValidQuality(quality))
        { Status = "请选择有效物品、1—9999 的数量和适用品质。"; return; }
        try
        {
            if (!ItemRegistry.Exists(selected.ItemId) || ItemRegistry.GetData(selected.ItemId)?.IsErrorItem != false)
            { Status = "物品定义已失效，未生成。"; return; }
            Item? item = ItemRegistry.Create(selected.ItemId, 1, 0, allowNull: true);
            if (item is null) { Status = "当前物品无法通过注册目录创建。"; return; }
            bool supportsQuality = item is StardewValley.Object obj && !obj.bigCraftable.Value;
            if (quality != 0 && !supportsQuality) { Status = "此物品不提供品质选项，未生成。"; return; }
            item.Quality = quality;
            // Artificial sources exist only in this explicit creative action, never for withdrawals.
            int moved = 0;
            while (moved < amount)
            {
                int chunk = Math.Min(amount - moved, Math.Max(1, item.maximumStackSize()));
                item.Quality = quality; item.Stack = chunk;
                List<Item?> source = new() { item };
                int added = Transfer.Move(source, 0, Game1.player.Items, Game1.player.MaxItems, chunk, GameStacks.Instance);
                moved += added;
                if (added < chunk || moved == amount) break;
                item = ItemRegistry.Create(selected.ItemId, 1, quality, allowNull: true);
                if (item is null) break;
            }
            Status = moved > 0 ? $"已生成到本人背包 {moved}/{amount} 件（不扣箱子库存）；未装下的不会丢到地上。" : "背包容量不足，未生成到背包。";
            if (moved > 0) Game1.playSound("coin"); Revision++;
        }
        catch (Exception ex)
        { Status = "生成操作异常；请停止重试并保留 SMAPI 日志。"; monitor.Log(ex.ToString(), LogLevel.Error); }
    }
}
