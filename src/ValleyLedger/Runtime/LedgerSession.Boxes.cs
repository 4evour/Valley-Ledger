using StardewModdingAPI;
using StardewValley;
using StardewValley.Objects;
using ValleyLedger.Catalog;
using ValleyLedger.Core;
using ValleyLedger.Storage;

namespace ValleyLedger.Runtime;

internal sealed record BoxSource(string BoxToken, string Label, int Count);

internal sealed partial class LedgerSession
{
    private sealed record HostBox(string Token, Chest Chest, string LocationId, int X, int Y, BoxRow Row);

    private readonly BoxDirectoryInbox directories = new();
    private readonly Dictionary<long, long> lastDirectoryRequests = new();
    private Dictionary<Chest, HostBox> hostBoxesByChest = new(ReferenceEqualityComparer.Instance);
    private Dictionary<string, HostBox> hostBoxesByToken = new(StringComparer.Ordinal);
    private IReadOnlyList<BoxRow> boxes = Array.Empty<BoxRow>();
    private string lastOutcome = "";
    private bool peerWasBusy;
    private long retryDirectoryAt;
    private int directoryRetries;
    private bool transferWithdraw;
    private string transferTargetLabel = "";
    private List<Chest> transferChests = new();
    private Dictionary<Chest, int> transferBefore = new(ReferenceEqualityComparer.Instance);
    private Item? transferSample;

    public IReadOnlyList<BoxRow> Boxes => boxes;
    public string Outcome => lastOutcome;

    private static string BoxLabel(BoxRow box) => BoxNaming.Label(box.Location, box.Kind, box.Color);

    public IReadOnlyList<BoxSource> BoxSources(string groupToken)
    {
        if (groupToken.Length == 0) return Array.Empty<BoxSource>();
        List<BoxSource> result = new();
        foreach (BoxRow box in boxes)
        {
            int count = 0;
            foreach (BoxItemRow item in box.Items)
                if (item.GroupToken == groupToken) count += item.Count;
            if (count > 0) result.Add(new(box.Token, BoxLabel(box), count));
        }
        return result;
    }

    /// <summary>Rebuilds the host-only box directory after a successful stock publication.</summary>
    private void PublishHostBoxes()
    {
        Dictionary<Item, string> groupByItem = new(ReferenceEqualityComparer.Instance);
        foreach (StockGroup group in groups.Values)
            foreach (StockSource source in group.Sources)
                groupByItem[source.Item] = group.Token;

        List<WorldChest> entries = WorldStorage.GetChestEntries();
        Dictionary<Chest, HostBox> nextByChest = new(ReferenceEqualityComparer.Instance);
        Dictionary<string, HostBox> nextByToken = new(StringComparer.Ordinal);
        List<BoxRow> rows = new(entries.Count);
        foreach (WorldChest entry in entries)
        {
            Chest chest = entry.Chest;
            GameLocation location = entry.Location;
            int x = (int)Math.Floor(chest.TileLocation.X), y = (int)Math.Floor(chest.TileLocation.Y);
            string locationId = location.NameOrUniqueName;
            string token = hostBoxesByChest.TryGetValue(chest, out HostBox? old)
                && old.LocationId == locationId && old.X == x && old.Y == y
                    ? old.Token : Guid.NewGuid().ToString("N");
            List<BoxItemRow> items = new();
            foreach (Item? item in chest.GetItemsForPlayer(Game1.MasterPlayer.UniqueMultiplayerID))
            {
                if (item is null || item.Stack <= 0) continue;
                if (!groupByItem.TryGetValue(item, out string? groupToken))
                {
                    StockGroup? match = groups.Values.FirstOrDefault(group => GameStacks.Instance.Compatible(group.Sample, item));
                    groupToken = match?.Token ?? Guid.NewGuid().ToString("N");
                }
                items.Add(new(groupToken, item.QualifiedItemId, item.DisplayName, item.Name, item.Quality, item.Stack));
            }
            int used = items.Count;
            int capacity = Math.Max(chest.GetActualCapacity(), used);
            BoxRow row = new(token, WorldStorage.LocationName(location), locationId, WorldStorage.Kind(chest),
                WorldStorage.ColorName(chest), x, y, capacity, used, items.ToArray());
            HostBox host = new(token, chest, locationId, x, y, row);
            nextByChest[chest] = host;
            nextByToken[token] = host;
            rows.Add(row);
        }
        hostBoxesByChest = nextByChest;
        hostBoxesByToken = nextByToken;
        boxes = rows;
    }

    private static int MeasureCompatible(Chest chest, Item sample)
    {
        int count = 0;
        foreach (Item? item in chest.GetItemsForPlayer(Game1.MasterPlayer.UniqueMultiplayerID))
            if (item is not null && item.Stack > 0 && GameStacks.Instance.Compatible(sample, item))
                count += item.Stack;
        return count;
    }

    private string LabelForChest(Chest chest)
    {
        if (hostBoxesByChest.TryGetValue(chest, out HostBox? box)) return BoxLabel(box.Row);
        if (chest.Location is not null) return BoxNaming.Label(WorldStorage.LocationName(chest.Location), WorldStorage.Kind(chest), WorldStorage.ColorName(chest));
        return WorldStorage.Descriptor(chest);
    }

    private bool TryRefreshTarget(string token, out HostBox box)
    {
        box = null!;
        try { ScanHostStock(); }
        catch (Exception ex)
        {
            monitor.Log($"Box target refresh failed before movement: {ex}", LogLevel.Error);
            return false;
        }
        if (token.Length == 0 || !hostBoxesByToken.TryGetValue(token, out HostBox? found)) return false;
        box = found;
        return true;
    }

    private void StartHostAutoWithdraw(StockGroup group, int amount)
    {
        lastOutcome = "";
        List<TransferCandidate<Item>> candidates = group.Sources
            .GroupBy<StockSource, Chest>(source => source.Chest, ReferenceEqualityComparer.Instance)
            .Select(sources => new TransferCandidate<Item>(Container(sources.Key), sources.Select(source => source.Item).ToArray()))
            .ToList();
        transferChests = candidates.Select(candidate => (Chest)candidate.Container.Key).ToList();
        transferBefore = new Dictionary<Chest, int>(ReferenceEqualityComparer.Instance);
        foreach (Chest chest in transferChests) transferBefore[chest] = MeasureCompatible(chest, group.Sample);
        transferWithdraw = true;
        transferSample = group.Sample;
        transferTargetLabel = "";
        transfer = TransferBatch<Item>.Withdraw(candidates, Game1.player.Items, () => Game1.player.MaxItems, amount, GameStacks.Instance);
        Status = "正在获取箱锁并移动真实物品……";
        Revision++;
    }

    private void StartHostBoxWithdraw(HostBox box, StockGroup group, int amount)
    {
        Item[] items = group.Sources.Where(source => ReferenceEquals(source.Chest, box.Chest))
            .Select(source => source.Item).ToArray();
        lastOutcome = "";
        transferChests = new List<Chest> { box.Chest };
        transferBefore = new Dictionary<Chest, int>(ReferenceEqualityComparer.Instance) { [box.Chest] = MeasureCompatible(box.Chest, group.Sample) };
        transferWithdraw = true;
        transferSample = group.Sample;
        transferTargetLabel = BoxLabel(box.Row);
        transfer = TransferBatch<Item>.Withdraw(new[]
        {
            new TransferCandidate<Item>(Container(box.Chest), items)
        }, Game1.player.Items, () => Game1.player.MaxItems, amount, GameStacks.Instance);
        Status = $"正在只操作 {transferTargetLabel}……";
        Revision++;
    }

    private void StartHostAutoDeposit(int slot, Item expectedItem, int amount)
    {
        lastOutcome = "";
        List<Chest> chests = WorldStorage.GetChests();
        transferChests = chests;
        transferBefore = new Dictionary<Chest, int>(ReferenceEqualityComparer.Instance);
        foreach (Chest chest in chests) transferBefore[chest] = MeasureCompatible(chest, expectedItem);
        transferWithdraw = false;
        transferSample = expectedItem;
        transferTargetLabel = "";
        transfer = TransferBatch<Item>.Deposit(chests.Select(Container), Game1.player.Items, slot, expectedItem, amount, GameStacks.Instance);
        Status = "正在获取箱锁并移动真实物品……";
        Revision++;
    }

    private void StartHostBoxDeposit(HostBox box, int slot, Item expectedItem, int amount)
    {
        lastOutcome = "";
        transferChests = new List<Chest> { box.Chest };
        transferBefore = new Dictionary<Chest, int>(ReferenceEqualityComparer.Instance) { [box.Chest] = MeasureCompatible(box.Chest, expectedItem) };
        transferWithdraw = false;
        transferSample = expectedItem;
        transferTargetLabel = BoxLabel(box.Row);
        transfer = TransferBatch<Item>.Deposit(new[] { Container(box.Chest) }, Game1.player.Items, slot, expectedItem, amount, GameStacks.Instance);
        Status = $"正在只操作 {transferTargetLabel}……";
        Revision++;
    }

    private string DescribeHostCompletion(TransferReceipt receipt)
    {
        List<(string Label, int Count)> moves = new();
        if (transferSample is not null)
        {
            foreach (Chest chest in transferChests)
            {
                int after = MeasureCompatible(chest, transferSample);
                int before = transferBefore.GetValueOrDefault(chest);
                int delta = transferWithdraw ? before - after : after - before;
                if (delta > 0) moves.Add((LabelForChest(chest), delta));
            }
        }
        return TransferNarrative.Describe(transferWithdraw, transferTargetLabel, receipt.Requested, receipt.Moved,
            receipt.End, receipt.BusyContainers, receipt.StaleContainers, moves);
    }

    public void WithdrawFromBox(string boxToken, LedgerItem? selected, int amount)
    {
        if (!CanTransfer)
        {
            lastOutcome = "";
            Status = TransferBusy ? "正在执行取放，请等待完成。" : peers.Suspended ? "正在存档，请稍候再取放。" : peers.Status;
            return;
        }
        if (!Context.IsMainPlayer)
        {
            BoxRow? box = boxes.FirstOrDefault(row => row.Token == boxToken);
            if (box is null || selected is null || !CreativeGate.ValidAmount(amount)
                || !box.Items.Any(item => item.GroupToken == selected.Key))
            {
                lastOutcome = "";
                Status = "所选物品或当前箱子已变化；请刷新后重试，不会改从其他箱子取。";
                Revision++;
                return;
            }
            lastOutcome = "";
            peers.Start("withdraw", selected.Key, -1, amount, boxToken);
            SyncPeerStatus();
            Revision++;
            return;
        }
        if (selected is null || !CreativeGate.ValidAmount(amount))
        {
            lastOutcome = "";
            Status = "请选择箱内物品和有效数量。";
            Revision++;
            return;
        }
        if (!TryRefreshTarget(boxToken, out HostBox boxTarget))
        {
            lastOutcome = "";
            Status = "目标箱子已变化、被移走或不可用；未移动任何物品，不会从其他箱子取。";
            Revision++;
            return;
        }
        if (!groups.TryGetValue(selected.Key, out StockGroup? group)
            || !group.Sources.Any(source => ReferenceEquals(source.Chest, boxTarget.Chest)))
        {
            lastOutcome = "";
            Status = $"{BoxLabel(boxTarget.Row)} 中已没有所选物品；未移动物品，不会从其他箱子取。";
            Revision++;
            return;
        }
        StartHostBoxWithdraw(boxTarget, group, amount);
    }

    public void DepositToBox(string boxToken, int slot, Item? expectedItem, int amount)
    {
        if (!CanTransfer)
        {
            lastOutcome = "";
            Status = TransferBusy ? "正在执行取放，请等待完成。" : peers.Suspended ? "正在存档，请稍候再取放。" : peers.Status;
            return;
        }
        if (expectedItem is null || !CreativeGate.ValidAmount(amount) || slot < 0
            || slot >= Game1.player.Items.Count || !ReferenceEquals(Game1.player.Items[slot], expectedItem))
        {
            lastOutcome = "";
            Status = "请选择本人背包中尚未变化的物品和有效数量。";
            Revision++;
            return;
        }
        if (!Context.IsMainPlayer)
        {
            if (!boxes.Any(box => box.Token == boxToken))
            {
                lastOutcome = "";
                Status = "目标箱子已变化或不可用；未存入物品，不会改存其他箱子。";
                Revision++;
                return;
            }
            lastOutcome = "";
            peers.Start("deposit", "", slot, amount, boxToken);
            SyncPeerStatus();
            Revision++;
            return;
        }
        if (!TryRefreshTarget(boxToken, out HostBox target))
        {
            lastOutcome = "";
            Status = "目标箱子已变化、被移走或不可用；未移动任何物品，不会转存到其他箱子。";
            Revision++;
            return;
        }
        StartHostBoxDeposit(target, slot, expectedItem, amount);
    }

    private void RequestBoxDirectory(bool announce = true, bool retry = false)
    {
        if (!Context.IsWorldReady || Context.IsMainPlayer || directories.Nonce.Length == 0) return;
        if (!retry) { retryDirectoryAt = 0; directoryRetries = 0; }
        BoxDirectoryRequest request = directories.Request(Environment.TickCount64);
        helper.Multiplayer.SendMessage(request, "box-directory-request-v1", new[] { modId }, new[] { directories.Host });
        if (announce) Status = "正在向房主请求逐箱目录；刷新前显示上次完整目录（如有）。";
    }

    private void SendBoxDirectory(long peer, BoxDirectoryRequest request)
    {
        if (request.Protocol != 1 || !Guid.TryParseExact(request.Nonce, "N", out _) || request.Sequence <= 0
            || !helper.Multiplayer.GetConnectedPlayers().Any(player => player.PlayerID == peer)) return;
        long now = Environment.TickCount64;
        string error = "";
        BoxRow[] rows = Array.Empty<BoxRow>();
        if (lastDirectoryRequests.TryGetValue(peer, out long last) && now - last < 1000) error = "rate-limited";
        else
        {
            lastDirectoryRequests[peer] = now;
            try
            {
                ScanHostStock();
                if (boxes.Count > BoxDirectoryPage.MaximumBoxes) error = "too-many-boxes";
                else rows = boxes.ToArray();
            }
            catch (Exception ex) { error = "scan-failed"; monitor.Log(ex.ToString(), LogLevel.Error); }
        }
        int count = Math.Max(1, (rows.Length + BoxDirectoryPage.PageSize - 1) / BoxDirectoryPage.PageSize);
        for (int index = 0; index < count; index++)
            helper.Multiplayer.SendMessage(new BoxDirectoryPage
            {
                Nonce = request.Nonce, Sequence = request.Sequence, Session = session, Index = index, Pages = count,
                TotalBoxes = rows.Length, Error = error,
                Boxes = rows.Skip(index * BoxDirectoryPage.PageSize).Take(BoxDirectoryPage.PageSize).ToArray()
            }, "box-directory-page-v1", new[] { modId }, new[] { peer });
    }

    private void ReceiveBoxDirectory(long peer, BoxDirectoryPage page)
    {
        BoxDirectoryResult result = directories.Accept(peer, page, Environment.TickCount64);
        if (result == BoxDirectoryResult.Completed)
        {
            retryDirectoryAt = 0; directoryRetries = 0;
            boxes = directories.Boxes;
            Status = $"房主逐箱目录：{boxes.Count} 个受支持箱子。物品数量可能变化，取放时由房主重新核对。";
            Revision++;
        }
        else if (result == BoxDirectoryResult.Rejected)
        {
            if (directories.Error == "rate-limited" && directoryRetries < 5)
            {
                directoryRetries++; retryDirectoryAt = Environment.TickCount64 + 1200;
                Status = "房主逐箱目录请求过快；稍后自动重试，当前仍显示上次完整目录。";
            }
            else
            {
                retryDirectoryAt = 0;
                Status = $"房主逐箱目录未更新（{directories.Error}）；仅保留上次完整目录。可稍后刷新。";
            }
            Revision++;
        }
    }
}
