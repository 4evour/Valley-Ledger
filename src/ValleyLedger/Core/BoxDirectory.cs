namespace ValleyLedger.Core;

// Display-only metadata. These DTOs are never accepted as inventory, a spawn request,
// or proof that an item instance is the one a transfer will touch.
internal sealed record BoxItemRow(
    string GroupToken, string ItemId, string Name, string InternalName, int Quality, int Count);

internal sealed record BoxRow(
    string Token, string Location, string LocationKey, string Kind, string Color,
    int X, int Y, int Capacity, int Used, BoxItemRow[] Items);

internal static class BoxNaming
{
    public static string Descriptor(string kind, string color)
    {
        bool stone = kind.Contains("石", StringComparison.Ordinal);
        if (string.IsNullOrWhiteSpace(color) || color == "原木色")
            return stone ? kind : "原木色" + kind;
        return color + kind;
    }

    public static string Label(string location, string kind, string color)
        => location + " · " + Descriptor(kind, color);
}

internal sealed class BoxDirectoryRequest
{
    public int Protocol { get; set; } = 1;
    public string Nonce { get; set; } = "";
    public long Sequence { get; set; }
}

internal sealed class BoxDirectoryPage
{
    public const int PageSize = 16, MaximumPages = 32, MaximumBoxes = PageSize * MaximumPages;
    public const int MaximumItemsPerBox = 1024;
    public int Protocol { get; set; } = 1;
    public string Nonce { get; set; } = "";
    public long Sequence { get; set; }
    public string Session { get; set; } = "";
    public int Index { get; set; }
    public int Pages { get; set; }
    public int TotalBoxes { get; set; }
    public string Error { get; set; } = "";
    public BoxRow[] Boxes { get; set; } = Array.Empty<BoxRow>();
}

internal enum BoxDirectoryResult { Ignored, Partial, Completed, Rejected }

/// <summary>
/// Connection-bound, paged, all-or-nothing read-only box directory. It mirrors SnapshotInbox:
/// no game references, no item factories, and tokens are only opaque handles.
/// </summary>
internal sealed class BoxDirectoryInbox
{
    private readonly Dictionary<int, BoxRow[]> pages = new();
    private BoxDirectoryPage? header;
    private long sequence, started;
    public string Nonce { get; private set; } = "";
    public long Host { get; private set; }
    public bool Pending { get; private set; }
    public IReadOnlyList<BoxRow> Boxes { get; private set; } = Array.Empty<BoxRow>();
    public string Error { get; private set; } = "";
    public void Begin(long host)
    {
        Reset();
        Host = host;
        Nonce = Guid.NewGuid().ToString("N");
    }
    public void Reset()
    {
        Pending = false; pages.Clear(); header = null; sequence = 0; started = 0;
        Host = 0; Nonce = ""; Boxes = Array.Empty<BoxRow>(); Error = "";
    }
    public BoxDirectoryRequest Request(long monotonicMilliseconds)
    {
        if (Nonce.Length == 0) throw new InvalidOperationException("Begin a connection before requesting a box directory.");
        pages.Clear(); header = null; Pending = true; started = monotonicMilliseconds; Error = "";
        return new() { Nonce = Nonce, Sequence = checked(++sequence) };
    }
    public bool Tick(long monotonicMilliseconds)
    {
        if (!Pending || monotonicMilliseconds - started < 10000) return false;
        Reject("timeout");
        return true;
    }
    public BoxDirectoryResult Accept(long sender, BoxDirectoryPage page, long monotonicMilliseconds)
    {
        if (!Pending || sender != Host || page.Nonce != Nonce || page.Sequence != sequence) return BoxDirectoryResult.Ignored;
        if (Tick(monotonicMilliseconds)) return BoxDirectoryResult.Rejected;
        if (page.Protocol != 1 || !Guid.TryParseExact(page.Session, "N", out _)
            || page.Pages is < 1 or > BoxDirectoryPage.MaximumPages || page.Index < 0 || page.Index >= page.Pages
            || page.TotalBoxes < 0 || page.TotalBoxes > BoxDirectoryPage.MaximumBoxes
            || page.Pages != Math.Max(1, (page.TotalBoxes + BoxDirectoryPage.PageSize - 1) / BoxDirectoryPage.PageSize)
            || page.Error is null || page.Error.Length > 128 || page.Boxes is null)
            return Reject("invalid-header");
        if (page.Error.Length > 0) return Reject(page.Error);
        int expected = Math.Min(BoxDirectoryPage.PageSize, page.TotalBoxes - page.Index * BoxDirectoryPage.PageSize);
        if (page.Boxes.Length != expected || page.Boxes.Any(box => !Valid(box))) return Reject("invalid-boxes");
        if (header is not null && (header.Session != page.Session || header.TotalBoxes != page.TotalBoxes
            || header.Pages != page.Pages)) return Reject("conflicting-header");
        header ??= page;
        if (pages.TryGetValue(page.Index, out BoxRow[]? previous))
            return SameRows(previous, page.Boxes) ? BoxDirectoryResult.Partial : Reject("conflicting-page");
        pages.Add(page.Index, page.Boxes.ToArray());
        if (pages.Count < page.Pages) return BoxDirectoryResult.Partial;
        BoxRow[] complete = Enumerable.Range(0, page.Pages).SelectMany(index => pages[index]).ToArray();
        if (complete.Select(box => box.Token).Distinct(StringComparer.Ordinal).Count() != complete.Length)
            return Reject("duplicate-token");
        Boxes = complete; Pending = false; pages.Clear(); header = null; return BoxDirectoryResult.Completed;
    }
    private static bool Valid(BoxRow? box)
    {
        if (box is null || !Guid.TryParseExact(box.Token, "N", out _)
            || string.IsNullOrWhiteSpace(box.Location) || box.Location.Length > 256
            || box.LocationKey is null || box.LocationKey.Length > 256
            || string.IsNullOrWhiteSpace(box.Kind) || box.Kind.Length > 32
            || box.Color is null || box.Color.Length > 32
            || box.Capacity is < 1 or > BoxDirectoryPage.MaximumItemsPerBox
            || box.Used < 0 || box.Used > box.Capacity
            || box.Items is null || box.Items.Length != box.Used) return false;
        foreach (BoxItemRow? item in box.Items)
        {
            if (item is null || !Guid.TryParseExact(item.GroupToken, "N", out _)
                || string.IsNullOrWhiteSpace(item.ItemId) || item.ItemId.Length > 256
                || item.Name is null || item.Name.Length > 1024
                || item.InternalName is null || item.InternalName.Length > 1024
                || item.Quality < 0 || item.Count < 1) return false;
        }
        return true;
    }
    private static bool SameRows(BoxRow[] left, BoxRow[] right)
    {
        if (left.Length != right.Length) return false;
        for (int i = 0; i < left.Length; i++)
        {
            if (left[i] != right[i]) return false;
            if (left[i].Items.Length != right[i].Items.Length) return false;
            for (int j = 0; j < left[i].Items.Length; j++)
                if (left[i].Items[j] != right[i].Items[j]) return false;
        }
        return true;
    }
    private BoxDirectoryResult Reject(string error)
    {
        Pending = false; pages.Clear(); header = null; Error = error; return BoxDirectoryResult.Rejected;
    }
}
