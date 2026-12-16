namespace ValleyLedger.Core;

/// <summary>A fully computed host scan. It stays private to its producer until StockView publishes it.</summary>
internal sealed record StockScan<TGroup, TRow>(int ChestCount, IReadOnlyList<TGroup> Groups, IReadOnlyList<TRow> Rows) where TGroup : class;

/// <summary>
/// The inventory view shown by the menu. Host scans are built off to the side and all
/// fields (groups, rows, chest count) change together only after the complete scan has
/// succeeded; the owner's revision is bumped through the publication callback. A failed
/// host scan leaves the previous view untouched and never bumps the revision.
/// </summary>
internal sealed class StockView<TGroup, TRow> where TGroup : class
{
    private readonly Func<TGroup, string> tokenOf;
    private readonly Action published;
    public int ChestCount { get; private set; }
    public IReadOnlyList<TRow> Rows { get; private set; } = Array.Empty<TRow>();
    public IReadOnlyDictionary<string, TGroup> Groups { get; private set; } = new Dictionary<string, TGroup>(StringComparer.Ordinal);
    public StockView(Func<TGroup, string> tokenOf, Action published)
    { this.tokenOf = tokenOf; this.published = published; }

    /// <summary>Normal host refresh path. It has no snapshot page limit.</summary>
    public StockScan<TGroup, TRow> Publish(Func<StockScan<TGroup, TRow>> stage)
    {
        StockScan<TGroup, TRow> scan = stage();
        Commit(scan);
        return scan;
    }

    /// <summary>
    /// Snapshot path. The scan and its response rows are fully prepared before the view is
    /// committed; a throwing delegate or an oversized scan leaves every field untouched and
    /// never invokes the publication callback.
    /// </summary>
    public bool TryPublish<TResult>(Func<StockScan<TGroup, TRow>> stage, int maximumRows,
        Func<StockScan<TGroup, TRow>, TResult> prepare, out TResult result)
    {
        StockScan<TGroup, TRow> scan = stage();
        if (scan.Rows.Count > maximumRows) { result = default!; return false; }
        TResult prepared = prepare(scan);
        Commit(scan);
        result = prepared;
        return true;
    }

    private void Commit(StockScan<TGroup, TRow> scan)
    {
        // Building the token index can itself throw (duplicate token); do it before any visible assignment.
        var indexed = new Dictionary<string, TGroup>(StringComparer.Ordinal);
        foreach (TGroup group in scan.Groups) indexed.Add(tokenOf(group), group);
        ChestCount = scan.ChestCount;
        Groups = indexed;
        Rows = scan.Rows;
        published();
    }

    /// <summary>Adopt a complete, already validated client snapshot.</summary>
    public void ShowSnapshot(IReadOnlyList<TRow> rows, int chestCount)
    { Rows = rows; ChestCount = chestCount; }

    /// <summary>Clear the displayed stock (and host groups on reset) without publishing.</summary>
    public void ClearAll() { Groups = new Dictionary<string, TGroup>(StringComparer.Ordinal); ClearStock(); }
    public void ClearStock() { Rows = Array.Empty<TRow>(); ChestCount = 0; }
}
