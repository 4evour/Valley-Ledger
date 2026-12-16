using ValleyLedger.Core;

internal static class SnapshotChecks
{
    public static void Register(Action<string, Action> test, Action<bool, string> check)
    {
        const long host = 123;
        SnapshotInbox Start(out SnapshotRequest request)
        { var inbox = new SnapshotInbox(); inbox.Begin(host); request = inbox.Request(0); return inbox; }
        SnapshotPage Page(SnapshotRequest request, int index = 0, int count = 1, string? session = null)
            => new() { Nonce = request.Nonce, Sequence = request.Sequence, Session = session ?? "12345678901234567890123456789012", Index = index,
                Pages = Math.Max(1, (count + SnapshotPage.PageSize - 1) / SnapshotPage.PageSize), TotalRows = count, Chests = 3,
                Rows = Enumerable.Range(index * SnapshotPage.PageSize, Math.Min(SnapshotPage.PageSize, count - index * SnapshotPage.PageSize))
                    .Select(i => new SnapshotRow(i.ToString("x32"), "(O)388", "Wood", "Wood", 0, i + 1)).ToArray() };
        test("snapshot requires a connection before a request", () =>
        {
            var inbox = new SnapshotInbox(); bool threw = false;
            try { inbox.Request(0); } catch (InvalidOperationException) { threw = true; }
            check(threw && !inbox.Pending, "unbound snapshot request accepted");
        });
        test("snapshot pages assemble atomically and in index order", () =>
        {
            var inbox = Start(out var request);
            check(inbox.Accept(host, Page(request, 1, 129), 1) == SnapshotResult.Partial && inbox.Rows.Count == 0, "partial data exposed");
            check(inbox.Accept(host, Page(request, 0, 129), 2) == SnapshotResult.Completed && inbox.Rows.Count == 129 && inbox.Rows[128].Count == 129 && inbox.Chests == 3, "assembly order wrong");
        });
        test("snapshot rejects wrong sender nonce sequence and replay without replacing its view", () =>
        {
            var inbox = Start(out var request); var valid = Page(request);
            check(inbox.Accept(999, valid, 1) == SnapshotResult.Ignored, "wrong sender accepted");
            var wrongNonce = Page(request); wrongNonce.Nonce = Guid.NewGuid().ToString("N");
            check(inbox.Accept(host, wrongNonce, 1) == SnapshotResult.Ignored, "wrong nonce accepted");
            var wrongSequence = Page(request); wrongSequence.Sequence++;
            check(inbox.Accept(host, wrongSequence, 1) == SnapshotResult.Ignored, "wrong sequence accepted");
            check(inbox.Accept(host, valid, 2) == SnapshotResult.Completed && inbox.Accept(host, valid, 3) == SnapshotResult.Ignored, "replay was not ignored");
        });
        test("snapshot reconnect changes nonce and clears previous view", () =>
        {
            var inbox = Start(out var request); inbox.Accept(host, Page(request), 1); inbox.Begin(host); inbox.Request(2);
            check(inbox.Nonce != request.Nonce && inbox.Rows.Count == 0 && inbox.Accept(host, Page(request), 3) == SnapshotResult.Ignored, "old connection leaked");
        });
        test("snapshot duplicate identical page is idempotent while collecting", () =>
        {
            var inbox = Start(out var request); inbox.Accept(host, Page(request, 0, 129), 1);
            check(inbox.Accept(host, Page(request, 0, 129), 2) == SnapshotResult.Partial, "duplicate failed");
            check(inbox.Accept(host, Page(request, 1, 129), 3) == SnapshotResult.Completed && inbox.Rows.Count == 129, "duplicate changed total");
        });
        test("snapshot conflicting duplicate discards partial view", () =>
        {
            var inbox = Start(out var request); inbox.Accept(host, Page(request, 0, 129), 1);
            var conflict = Page(request, 0, 129); conflict.Rows[0] = conflict.Rows[0] with { Count = 9 };
            check(inbox.Accept(host, conflict, 2) == SnapshotResult.Rejected && !inbox.Pending && inbox.Rows.Count == 0, "conflicting data accepted");
        });
        test("snapshot inconsistent session counts and chest header are rejected", () =>
        {
            foreach (int field in new[] { 0, 1, 2 })
            {
                var inbox = Start(out var request); inbox.Accept(host, Page(request, 0, 129), 1); var other = Page(request, 1, 129);
                if (field == 0) other.Session = Guid.NewGuid().ToString("N");
                if (field == 1) other.Chests++;
                if (field == 2) { other.TotalRows++; other.Rows = other.Rows.Append(new SnapshotRow(Guid.NewGuid().ToString("N"), "(O)390", "Stone", "Stone", 0, 1)).ToArray(); }
                check(inbox.Accept(host, other, 2) == SnapshotResult.Rejected && inbox.Rows.Count == 0, "inconsistent header accepted");
            }
        });
        test("snapshot invalid protocol page bounds and oversized allocations fail closed", () =>
        {
            Action<SnapshotPage>[] corruptions = { p => p.Protocol++, p => p.Pages = int.MaxValue, p => p.Index = -1,
                p => p.Index = 1, p => p.TotalRows = int.MaxValue, p => p.TotalRows = -1, p => p.Chests = -1,
                p => p.Session = "", p => p.Rows = null!, p => p.Error = null!, p => p.Error = new string('x', 129) };
            foreach (var corrupt in corruptions)
            {
                var inbox = Start(out var request); var page = Page(request); corrupt(page);
                check(inbox.Accept(host, page, 1) == SnapshotResult.Rejected && !inbox.Pending, "bad header accepted");
            }
        });
        test("snapshot requires exact page length and valid metadata for every row", () =>
        {
            Func<SnapshotRow, SnapshotRow>[] corruptions = { r => r with { Token = "bad" }, r => r with { ItemId = "" },
                r => r with { ItemId = new string('x', 257) }, r => r with { Name = null! }, r => r with { InternalName = new string('x', 1025) },
                r => r with { Count = 0 }, r => r with { Quality = -1 }, _ => null! };
            foreach (var corrupt in corruptions)
            {
                var inbox = Start(out var request); var page = Page(request); page.Rows[0] = corrupt(page.Rows[0]);
                check(inbox.Accept(host, page, 1) == SnapshotResult.Rejected && inbox.Rows.Count == 0, "bad row accepted");
            }
            var shortInbox = Start(out var shortRequest); var shortPage = Page(shortRequest); shortPage.Rows = Array.Empty<SnapshotRow>();
            check(shortInbox.Accept(host, shortPage, 1) == SnapshotResult.Rejected, "missing row accepted");
        });
        test("snapshot duplicate tokens across pages are rejected", () =>
        {
            var inbox = Start(out var request); inbox.Accept(host, Page(request, 0, 129), 1); var last = Page(request, 1, 129);
            last.Rows[0] = last.Rows[0] with { Token = 0.ToString("x32") };
            check(inbox.Accept(host, last, 2) == SnapshotResult.Rejected && inbox.Rows.Count == 0, "duplicate tokens accepted");
        });
        test("snapshot timeout discards partial data but retains last complete display view", () =>
        {
            var inbox = Start(out var request); inbox.Accept(host, Page(request), 1); var next = inbox.Request(2);
            inbox.Accept(host, Page(next, 0, 129), 3);
            check(!inbox.Tick(10001) && inbox.Tick(10002) && inbox.Error == "timeout" && inbox.Rows.Count == 1, "timeout boundary or old view wrong");
            check(inbox.Accept(host, Page(next, 1, 129), 10003) == SnapshotResult.Ignored, "late page completed a timed out request");
        });
        test("snapshot delivery itself checks timeout even if no update tick ran", () =>
        {
            var inbox = Start(out var request);
            check(inbox.Accept(host, Page(request), 10000) == SnapshotResult.Rejected && inbox.Rows.Count == 0, "late response accepted");
        });
        test("snapshot newer request invalidates earlier partial pages", () =>
        {
            var inbox = Start(out var request); inbox.Accept(host, Page(request, 0, 129), 1); var next = inbox.Request(2);
            check(inbox.Accept(host, Page(request, 1, 129), 3) == SnapshotResult.Ignored, "stale page accepted");
            check(inbox.Accept(host, Page(next), 4) == SnapshotResult.Completed && inbox.Rows.Count == 1, "replacement request failed");
        });
        test("snapshot empty inventory is an explicit complete view", () =>
        {
            var inbox = Start(out var request); var page = Page(request, count: 0); page.Chests = 0;
            check(inbox.Accept(host, page, 1) == SnapshotResult.Completed && !inbox.Pending && inbox.Rows.Count == 0 && inbox.Chests == 0, "empty snapshot stuck");
        });
        test("snapshot explicit host failure cannot be mistaken for an empty successful scan", () =>
        {
            var inbox = Start(out var request); var page = Page(request, count: 0); page.Error = "scan-failed";
            check(inbox.Accept(host, page, 1) == SnapshotResult.Rejected && inbox.Error == "scan-failed", "host failure treated as empty");
        });
        test("snapshot copies collected page arrays rather than aliasing caller-owned slots", () =>
        {
            var inbox = Start(out var request); var first = Page(request, 0, 129); inbox.Accept(host, first, 1);
            first.Rows[0] = first.Rows[0] with { Count = 999 };
            check(inbox.Accept(host, Page(request, 1, 129), 2) == SnapshotResult.Completed && inbox.Rows[0].Count == 1, "caller mutation leaked");
        });
        const string Wood = "11111111111111111111111111111111", Stone = "22222222222222222222222222222222";
        const string Iron = "33333333333333333333333333333333", Coal = "44444444444444444444444444444444";
        StockView<ScanGroup, ScanItem> HostView(Action published)
        {
            var view = new StockView<ScanGroup, ScanItem>(group => group.Token, published);
            view.Publish(() => new StockScan<ScanGroup, ScanItem>(2,
                new[] { new ScanGroup(Wood, "wood"), new ScanGroup(Stone, "stone") },
                new[] { new ScanItem(Wood, "(O)388", "Wood", "Wood", 0, 10), new ScanItem(Stone, "(O)390", "Stone", "Stone", 0, 4) }));
            return view;
        }
        SnapshotRow[] Project(StockScan<ScanGroup, ScanItem> scan) => scan.Rows
            .Select(row => new SnapshotRow(row.Key, row.ItemId, row.Name, row.InternalName, row.Quality, row.Count)).ToArray();
        test("failed host scan leaves previous stock count groups and revision intact", () =>
        {
            int revision = 0; var view = HostView(() => revision++); int before = revision; var oldRows = view.Rows; var oldGroups = view.Groups;
            bool threw = false;
            try { view.TryPublish<SnapshotRow[]>(() => { throw new InvalidOperationException("injected group failure"); }, 10, Project, out _); }
            catch (InvalidOperationException) { threw = true; }
            check(threw && view.ChestCount == 2 && revision == before && ReferenceEquals(view.Rows, oldRows)
                && ReferenceEquals(view.Groups, oldGroups) && view.Groups[Wood].Label == "wood", "failed scan partially changed host state");
        });
        test("failed snapshot row preparation leaves previous host state and revision intact", () =>
        {
            int revision = 0; var view = HostView(() => revision++); int before = revision; var oldRows = view.Rows; var oldGroups = view.Groups;
            var next = new StockScan<ScanGroup, ScanItem>(5, new[] { new ScanGroup(Iron, "iron") },
                new[] { new ScanItem(Iron, "(O)386", "Iron", "Iron", 0, 7) });
            bool threw = false;
            try { view.TryPublish<SnapshotRow[]>(() => next, 10, _ => throw new InvalidOperationException("injected row failure"), out _); }
            catch (InvalidOperationException) { threw = true; }
            check(threw && view.ChestCount == 2 && revision == before && ReferenceEquals(view.Rows, oldRows)
                && ReferenceEquals(view.Groups, oldGroups) && !view.Groups.ContainsKey(Iron), "failed row preparation partially changed host state");
        });
        test("duplicate tokens fail before any host field changes", () =>
        {
            int revision = 0; var view = HostView(() => revision++); int before = revision; var oldRows = view.Rows; var oldGroups = view.Groups;
            var invalid = new StockScan<ScanGroup, ScanItem>(9, new[] { new ScanGroup(Coal, "a"), new ScanGroup(Coal, "b") },
                new[] { new ScanItem(Coal, "(O)388", "Wood", "Wood", 0, 1) });
            bool threw = false;
            try { view.TryPublish<SnapshotRow[]>(() => invalid, 10, Project, out _); }
            catch (ArgumentException) { threw = true; }
            check(threw && view.ChestCount == 2 && revision == before && ReferenceEquals(view.Rows, oldRows)
                && ReferenceEquals(view.Groups, oldGroups), "invalid token index leaked partial host state");
        });
        test("successful snapshot scan publishes groups rows count and revision in one step", () =>
        {
            int revision = 0; var view = HostView(() => revision++); int before = revision;
            var nextGroups = new[] { new ScanGroup(Wood, "wood"), new ScanGroup(Iron, "iron") };
            var nextRows = new[] { new ScanItem(Wood, "(O)388", "Wood", "Wood", 0, 12), new ScanItem(Iron, "(O)386", "Iron", "Iron", 0, 7) };
            var next = new StockScan<ScanGroup, ScanItem>(4, nextGroups, nextRows);
            bool published = view.TryPublish<SnapshotRow[]>(() => next, 2, Project, out var prepared);
            check(published && view.ChestCount == 4 && revision == before + 1 && ReferenceEquals(view.Rows, nextRows)
                && ReferenceEquals(view.Groups[Wood], nextGroups[0]) && ReferenceEquals(view.Groups[Iron], nextGroups[1])
                && prepared.Length == 2 && prepared[0] == new SnapshotRow(Wood, "(O)388", "Wood", "Wood", 0, 12)
                && prepared[1] == new SnapshotRow(Iron, "(O)386", "Iron", "Iron", 0, 7), "successful snapshot did not commit a consistent view and rows");
        });
        test("oversized snapshot scan is rejected without touching host view or revision", () =>
        {
            int revision = 0; var view = HostView(() => revision++); int before = revision; var oldRows = view.Rows; var oldGroups = view.Groups;
            var oversized = new StockScan<ScanGroup, ScanItem>(4, new[] { new ScanGroup(Iron, "iron") },
                new[] { new ScanItem(Wood, "(O)388", "Wood", "Wood", 0, 1), new ScanItem(Stone, "(O)390", "Stone", "Stone", 0, 1), new ScanItem(Iron, "(O)386", "Iron", "Iron", 0, 1) });
            bool published = view.TryPublish<SnapshotRow[]>(() => oversized, 2, Project, out var prepared);
            check(!published && prepared is null && view.ChestCount == 2 && revision == before
                && ReferenceEquals(view.Rows, oldRows) && ReferenceEquals(view.Groups, oldGroups), "oversized scan changed host view");
        });
        test("normal refresh still publishes and refresh failure clear keeps previous groups", () =>
        {
            int revision = 0; var view = HostView(() => revision++); int before = revision;
            var refreshed = new StockScan<ScanGroup, ScanItem>(3, new[] { new ScanGroup(Iron, "iron") },
                new[] { new ScanItem(Iron, "(O)386", "Iron", "Iron", 0, 6) });
            view.Publish(() => refreshed);
            check(view.ChestCount == 3 && revision == before + 1 && ReferenceEquals(view.Rows, refreshed.Rows)
                && view.Groups.ContainsKey(Iron) && !view.Groups.ContainsKey(Wood), "normal refresh did not publish");
            before = revision; var oldGroups = view.Groups; var oldRows = view.Rows;
            bool threw = false;
            try { view.Publish(() => { throw new InvalidOperationException("injected refresh failure"); }); }
            catch (InvalidOperationException) { threw = true; }
            check(threw && view.ChestCount == 3 && revision == before && ReferenceEquals(view.Rows, oldRows)
                && ReferenceEquals(view.Groups, oldGroups), "failed refresh publish changed view");
            view.ClearStock(); revision++;
            check(view.ChestCount == 0 && view.Rows.Count == 0 && view.Groups.ContainsKey(Iron) && revision == before + 1,
                "refresh failure clear did not preserve old groups or bump revision");
        });
    }
}

internal sealed class ScanGroup
{
    public string Token { get; set; }
    public string Label { get; }
    public ScanGroup(string token, string label) { Token = token; Label = label; }
}

internal sealed record ScanItem(string Key, string ItemId, string Name, string InternalName, int Quality, int Count);
