namespace ValleyLedger.Core;

// Display-only metadata. These DTOs must never be accepted as real inventory or a spawn request.
internal sealed record SnapshotRow(string Token, string ItemId, string Name, string InternalName, int Quality, int Count);
internal sealed class SnapshotRequest
{
    public int Protocol { get; set; } = 1;
    public string Nonce { get; set; } = "";
    public long Sequence { get; set; }
}
internal sealed class SnapshotPage
{
    public const int PageSize = 128, MaximumPages = 256;
    public int Protocol { get; set; } = 1;
    public string Nonce { get; set; } = "";
    public long Sequence { get; set; }
    public string Session { get; set; } = "";
    public int Index { get; set; }
    public int Pages { get; set; }
    public int TotalRows { get; set; }
    public int Chests { get; set; }
    public string Error { get; set; } = "";
    public SnapshotRow[] Rows { get; set; } = Array.Empty<SnapshotRow>();
}
internal enum SnapshotResult { Ignored, Partial, Completed, Rejected }

/// <summary>Connection-bound, paged, all-or-nothing read-only view. No game references or item factories.</summary>
internal sealed class SnapshotInbox
{
    private readonly Dictionary<int, SnapshotRow[]> pages = new();
    private SnapshotPage? header;
    private long sequence, started;
    public string Nonce { get; private set; } = "";
    public long Host { get; private set; }
    public bool Pending { get; private set; }
    public IReadOnlyList<SnapshotRow> Rows { get; private set; } = Array.Empty<SnapshotRow>();
    public int Chests { get; private set; }
    public string Error { get; private set; } = "";
    public void Begin(long host)
    {
        Reset(); Host = host; Nonce = Guid.NewGuid().ToString("N");
    }
    public void Reset()
    {
        Pending = false; pages.Clear(); header = null; sequence = 0; started = 0;
        Host = 0; Nonce = ""; Rows = Array.Empty<SnapshotRow>(); Chests = 0; Error = "";
    }
    public SnapshotRequest Request(long monotonicMilliseconds)
    {
        if (Nonce.Length == 0) throw new InvalidOperationException("Begin a connection before requesting a snapshot.");
        pages.Clear(); header = null; Pending = true; started = monotonicMilliseconds; Error = "";
        return new() { Nonce = Nonce, Sequence = checked(++sequence) };
    }
    public bool Tick(long monotonicMilliseconds)
    {
        if (!Pending || monotonicMilliseconds - started < 10000) return false;
        Reject("timeout"); return true;
    }
    public SnapshotResult Accept(long sender, SnapshotPage page, long monotonicMilliseconds)
    {
        if (!Pending || sender != Host || page.Nonce != Nonce || page.Sequence != sequence) return SnapshotResult.Ignored;
        if (Tick(monotonicMilliseconds)) return SnapshotResult.Rejected;
        if (page.Protocol != 1 || !Guid.TryParseExact(page.Session, "N", out _)
            || page.Pages is < 1 or > SnapshotPage.MaximumPages || page.Index < 0 || page.Index >= page.Pages
            || page.TotalRows < 0 || page.TotalRows > SnapshotPage.MaximumPages * SnapshotPage.PageSize
            || page.Pages != Math.Max(1, (page.TotalRows + SnapshotPage.PageSize - 1) / SnapshotPage.PageSize)
            || page.Chests < 0 || page.Error is null || page.Error.Length > 128 || page.Rows is null)
            return Reject("invalid-header");
        if (page.Error.Length > 0) return Reject(page.Error);
        int expected = Math.Min(SnapshotPage.PageSize, page.TotalRows - page.Index * SnapshotPage.PageSize);
        if (page.Rows.Length != expected || page.Rows.Any(row => row is null
            || !Guid.TryParseExact(row.Token, "N", out _) || string.IsNullOrWhiteSpace(row.ItemId) || row.ItemId.Length > 256
            || row.Name is null || row.Name.Length > 1024 || row.InternalName is null || row.InternalName.Length > 1024
            || row.Quality < 0 || row.Count < 1)) return Reject("invalid-rows");
        if (header is not null && (header.Session != page.Session || header.TotalRows != page.TotalRows
            || header.Pages != page.Pages || header.Chests != page.Chests)) return Reject("conflicting-header");
        header ??= page;
        if (pages.TryGetValue(page.Index, out var previous))
            return previous.SequenceEqual(page.Rows) ? SnapshotResult.Partial : Reject("conflicting-page");
        pages.Add(page.Index, page.Rows.ToArray());
        if (pages.Count < page.Pages) return SnapshotResult.Partial;
        var complete = Enumerable.Range(0, page.Pages).SelectMany(index => pages[index]).ToArray();
        if (complete.Select(row => row.Token).Distinct(StringComparer.Ordinal).Count() != complete.Length) return Reject("duplicate-token");
        Rows = complete; Chests = page.Chests; Pending = false; pages.Clear(); header = null; return SnapshotResult.Completed;
    }
    private SnapshotResult Reject(string error)
    { Pending = false; pages.Clear(); header = null; Error = error; return SnapshotResult.Rejected; }
}
