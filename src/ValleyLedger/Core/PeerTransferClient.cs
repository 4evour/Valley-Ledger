namespace ValleyLedger.Core;

/// <summary>
/// Transport-independent client used by the SMAPI adapter and fault tests. Flush/freeze/application
/// are injected native operations. No timeout releases a guard after a commit may have been sent.
/// </summary>
internal sealed class PeerTransferClient
{
    private readonly long host;
    private readonly string session, nonce;
    private readonly Func<string> fingerprint;
    private readonly Action flush, freeze, release;
    private readonly Func<byte[], string, string, Func<bool>> apply;
    private PeerTransferMessage? request, header;
    private readonly Dictionary<int, byte[]> pages = new();
    private Func<bool>? poll;
    private long sequence, lastSend;
    public string State { get; private set; } = "idle";
    public string Detail { get; private set; } = "";
    public int Moved { get; private set; }
    public bool Busy => State is not ("idle" or "completed" or "rejected" or "cancelled");
    public bool GuardRequired => State is "preparing" or "committed" or "applying" or "uncertain";
    public PeerTransferClient(long host, string session, string nonce, Func<string> fingerprint,
        Action flush, Action freeze, Action release, Func<byte[], string, string, Func<bool>> apply)
    {
        if (host == 0 || !PeerTransferWire.Id(session) || !PeerTransferWire.Id(nonce)) throw new ArgumentException("Invalid peer session.");
        this.host = host; this.session = session; this.nonce = nonce; this.fingerprint = fingerprint;
        this.flush = flush; this.freeze = freeze; this.release = release; this.apply = apply;
    }
    public PeerTransferMessage Begin(string direction, string token, int slot, int amount, long now, string target = "")
    {
        if (Busy || sequence == long.MaxValue) throw new InvalidOperationException("Previous transfer is not settled.");
        flush(); string before = fingerprint();
        PeerTransferMessage next = new() { Session = session, Nonce = nonce, Sequence = ++sequence,
            Kind = "prepare", Before = before, Direction = direction, Token = token, Target = target, Slot = slot, Amount = amount };
        if (!PeerTransferWire.Operation(next)) throw new ArgumentException("Invalid transfer intent.");
        freeze();
        try { if (fingerprint() != before) throw new InvalidOperationException("Inventory changed during preflight."); }
        catch { release(); throw; }
        request = next; header = null; pages.Clear(); poll = null; Moved = 0; Detail = "waiting-for-host-prepare";
        State = "preparing"; lastSend = now; return next.Copy();
    }
    public PeerTransferMessage? Receive(long sender, PeerTransferMessage message, long now)
    {
        if (sender != host || request is null || message.Protocol != PeerTransferWire.ProtocolVersion || message.Session != session
            || message.Nonce != nonce || message.Sequence != request.Sequence || message.Before != request.Before
            || message.Amount != request.Amount || message.Target != request.Target) return null;
        if (State == "preparing")
        {
            if (message.Kind == "rejected") { Finish("rejected", message.Detail); return null; }
            if (message.Kind != "prepared" || !PeerTransferWire.Id(message.Ticket)) return null;
            request.Ticket = message.Ticket;
            if (fingerprint() != request.Before)
            { PeerTransferMessage cancel = Out("cancel"); Finish("cancelled", "local-baseline-changed"); return cancel; }
            State = "committed"; Detail = "awaiting-real-transfer-result"; lastSend = now;
            return Out("commit"); // Mark committed BEFORE handing this to the transport.
        }
        if (message.Ticket != request.Ticket || request.Ticket == "") return null;
        if (State == "awaiting-ack")
        {
            if (message.Kind == "acked" && message.After == header?.After) { State = "completed"; Detail = header.Detail; return null; }
            if (message.Kind == "result" && message.After == header?.After) return Out("ack");
            return null;
        }
        if (State is not ("committed" or "applying" or "uncertain")) return null;
        if (message.Kind == "rejected" && State == "committed" && header is null)
        { Finish("rejected", message.Detail); return null; }
        if (message.Kind == "uncertain") { Uncertain(message.Detail); return null; }
        if (message.Kind != "result" || State is "applying" or "uncertain") return null;
        if (!ValidPage(message)) { Uncertain("invalid-result-page"); return null; }
        if (header is null) header = message.Copy();
        else if (message.After != header.After || message.Length != header.Length || message.Pages != header.Pages
            || message.Hash != header.Hash || message.Moved != header.Moved || message.Detail != header.Detail)
        { Uncertain("conflicting-result-metadata"); return null; }
        if (pages.TryGetValue(message.Index, out byte[]? old))
        { if (!old.SequenceEqual(message.Data)) Uncertain("conflicting-result-page"); return null; }
        pages.Add(message.Index, message.Data.ToArray());
        if (pages.Count != header.Pages) return null;
        byte[] bytes = Enumerable.Range(0, header.Pages).SelectMany(i => pages[i]).ToArray();
        if (PeerTransferWire.Hash(bytes) != header.Hash) { Uncertain("result-checksum-mismatch"); return null; }
        try { State = "applying"; poll = apply(bytes, request.Before, header.After); lastSend = now; Detail = "waiting-for-native-inventory-receipt"; }
        catch { Uncertain("native-application-failed-reconnect-required"); }
        return null;
    }
    public PeerTransferMessage? Tick(long now)
    {
        // Uncertainty is terminal until an explicit disconnect/reset; never auto-poll the host for it.
        if (State == "uncertain") return null;
        if (State == "preparing" && now - lastSend >= 10000) return CancelPrepare();
        if (State == "applying")
        {
            try
            {
                if (poll!())
                {
                    // The game, not packet delivery, confirmed the actual inventory fingerprint.
                    Moved = header!.Moved; State = "awaiting-ack"; Detail = "native-receipt-confirmed-awaiting-host-ack";
                    release(); lastSend = now; return Out("ack");
                }
                if (now - lastSend >= 15000)
                { Uncertain("native-receipt-timeout-reconnect-required"); return null; }
            }
            catch { Uncertain("native-receipt-failed-reconnect-required"); return null; }
        }
        if (now - lastSend < 3000) return null;
        lastSend = now;
        if (State == "awaiting-ack") return Out("ack");
        if (State == "committed") return Out("query");
        return null;
    }
    public PeerTransferMessage? CancelPrepare()
    {
        if (State != "preparing") return null;
        PeerTransferMessage cancel = Out("cancel"); Finish("cancelled", "prepare-cancelled-no-commit"); return cancel;
    }
    // On title/save callbacks never release a possibly committed guard. Native Disconnect owns that boundary.
    public void Abandon() { if (State == "preparing") Finish("cancelled", "prepare-abandoned"); }
    private void Finish(string state, string detail) { State = state; Detail = detail; release(); }
    private void Uncertain(string detail)
    {
        if (State == "uncertain") return; // Keep the first diagnosis; later peer failures cannot replace it.
        State = "uncertain"; Detail = detail; poll = null;
    }
    private PeerTransferMessage Out(string kind)
    { PeerTransferMessage value = request!.Copy(); value.Kind = kind; value.After = header?.After ?? ""; return value; }
    private static bool ValidPage(PeerTransferMessage page) => PeerTransferWire.Fingerprint(page.After) && PeerTransferWire.Fingerprint(page.Hash)
        && page.Moved >= 0 && page.Moved <= page.Amount && page.Detail is not null
        && page.Detail.Length <= PeerTransferWire.MaximumDetail
        && page.Length is > 0 and <= PeerTransferWire.MaximumBytes
        && page.Pages == (page.Length + PeerTransferWire.PageSize - 1) / PeerTransferWire.PageSize
        && page.Index >= 0 && page.Index < page.Pages && page.Data is not null
        && page.Data.Length == Math.Min(PeerTransferWire.PageSize, page.Length - page.Index * PeerTransferWire.PageSize);
}
