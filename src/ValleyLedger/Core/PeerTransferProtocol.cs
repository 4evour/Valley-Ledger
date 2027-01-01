using System.Security.Cryptography;

namespace ValleyLedger.Core;

// MP-01 / MP-02: messages describe intent, never item factories or replacement inventories.
internal sealed class PeerTransferMessage
{
    public int Protocol { get; set; } = PeerTransferWire.ProtocolVersion;
    public string Session { get; set; } = "";
    public string Nonce { get; set; } = "";
    public long Sequence { get; set; }
    public string Kind { get; set; } = "";
    public string Ticket { get; set; } = "";
    public string Before { get; set; } = "";
    public string After { get; set; } = "";
    public string Direction { get; set; } = "";
    public string Token { get; set; } = "";
    // Empty means the existing cross-box automatic target. A box-directory token
    // restricts the batch to that one live chest; the backend never falls back.
    public string Target { get; set; } = "";
    public int Slot { get; set; } = -1;
    public int Amount { get; set; }
    public int Moved { get; set; }
    public string Detail { get; set; } = "";
    public int Length { get; set; }
    public string Hash { get; set; } = "";
    public int Index { get; set; }
    public int Pages { get; set; }
    public byte[] Data { get; set; } = Array.Empty<byte>();
    public PeerTransferMessage Copy() => (PeerTransferMessage)MemberwiseClone();
}
internal sealed record PeerTransferExecution(string After, byte[] Delta, int Moved, string Detail);
internal static class PeerTransferWire
{
    public const int ProtocolVersion = 2;
    public const int PageSize = 16 * 1024;
    public const int MaximumBytes = 4 * 1024 * 1024;
    public const int MaximumDetail = 512;
    public static bool Id(string value) => value is not null && Guid.TryParseExact(value, "N", out _);
    public static bool Fingerprint(string value) => value is not null && value.Length == 64 && value.All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f');
    public static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    public static bool Operation(PeerTransferMessage value) => CreativeGate.ValidAmount(value.Amount)
        && Fingerprint(value.Before) && (value.Target == "" || Id(value.Target))
        && (value.Direction == "withdraw" && Id(value.Token) && value.Slot == -1
            || value.Direction == "deposit" && value.Token == "" && value.Slot is >= 0 and < 1024);
}

/// <summary>
/// One in-memory slot per registered connection. Never evicts an uncertain/committed result on
/// timeout. Sequence tombstones survive ACK until the actual connection ends. Execute is invoked
/// at most once, including reentrant calls and exceptions after a partial real move.
/// </summary>
internal sealed class PeerTransferHost
{
    private sealed class Peer
    {
        public string Nonce = "";
        public PeerTransferMessage? Request;
        public string Ticket = "", State = "", After = "", Detail = "";
        public long Expires;
        public byte[] Delta = Array.Empty<byte>();
        public int Moved;
    }
    private readonly Dictionary<long, Peer> peers = new();
    private readonly string session;
    private readonly Func<long, string> fingerprint;
    private readonly Func<long, PeerTransferMessage, PeerTransferExecution> execute;
    public PeerTransferHost(string session, Func<long, string> fingerprint, Func<long, PeerTransferMessage, PeerTransferExecution> execute)
    {
        if (!PeerTransferWire.Id(session)) throw new ArgumentException("Invalid host session.");
        this.session = session; this.fingerprint = fingerprint; this.execute = execute;
    }
    public bool Register(long player, string nonce)
    {
        if (player == 0 || !PeerTransferWire.Id(nonce)) return false;
        if (peers.TryGetValue(player, out Peer? old)) return old.Nonce == nonce;
        peers.Add(player, new Peer { Nonce = nonce }); return true;
    }
    public void Disconnect(long player) => peers.Remove(player);
    public IReadOnlyList<PeerTransferMessage> Receive(long player, PeerTransferMessage message, long now)
    {
        if (message.Protocol != PeerTransferWire.ProtocolVersion || message.Session != session || message.Sequence <= 0
            || !peers.TryGetValue(player, out Peer? peer) || message.Nonce != peer.Nonce) return Array.Empty<PeerTransferMessage>();
        if (message.Kind == "prepare")
        {
            if (!PeerTransferWire.Operation(message) || message.Ticket != "") return Array.Empty<PeerTransferMessage>();
            if (peer.Request is not null && message.Sequence == peer.Request.Sequence)
                return SameIntent(peer.Request, message) ? Reply(peer) : Array.Empty<PeerTransferMessage>();
            if (peer.State == "prepared" && now >= peer.Expires) { peer.State = "rejected"; peer.Detail = "prepare-expired"; }
            if (peer.Request is not null && (message.Sequence < peer.Request.Sequence || peer.State is not ("acked" or "rejected")))
                return Array.Empty<PeerTransferMessage>();
            // Record before calling external code. A failed preflight never reserves a commit.
            peer.Request = message.Copy(); peer.Ticket = Guid.NewGuid().ToString("N"); peer.State = "rejected";
            peer.Delta = Array.Empty<byte>(); peer.Moved = 0; peer.After = message.Before; peer.Detail = "baseline-changed";
            try
            {
                if (fingerprint(player) == message.Before)
                { peer.State = "prepared"; peer.Detail = ""; peer.Expires = now + 10000; }
            }
            catch { peer.Detail = "preflight-failed"; }
            return Reply(peer);
        }
        if (peer.Request is null || message.Sequence != peer.Request.Sequence) return Array.Empty<PeerTransferMessage>();
        // An early cancel (before the client saw a ticket) is safe: no commit has been sent.
        if (message.Kind == "cancel" && peer.State == "prepared" && (message.Ticket == "" || message.Ticket == peer.Ticket))
        { peer.State = "rejected"; peer.Detail = "cancelled-before-commit"; return Reply(peer); }
        if (message.Ticket != peer.Ticket) return Array.Empty<PeerTransferMessage>();
        if (message.Kind == "ack" && peer.State is "result" or "acked" && message.After == peer.After)
        { peer.State = "acked"; peer.Delta = Array.Empty<byte>(); return Reply(peer); }
        if (message.Kind is "query" or "cancel")
        {
            if (peer.State == "prepared" && now >= peer.Expires) { peer.State = "rejected"; peer.Detail = "prepare-expired"; }
            return Reply(peer);
        }
        if (message.Kind != "commit") return Array.Empty<PeerTransferMessage>();
        if (peer.State != "prepared") return Reply(peer);
        peer.State = "rejected"; peer.Detail = "prepare-expired";
        if (now >= peer.Expires) return Reply(peer);
        try
        {
            if (fingerprint(player) != peer.Request.Before) { peer.Detail = "baseline-changed"; return Reply(peer); }
        }
        catch { peer.Detail = "preflight-failed"; return Reply(peer); }
        peer.State = "executing"; // MUST precede the backend, which may throw or call back into Receive.
        try
        {
            PeerTransferExecution result = execute(player, peer.Request.Copy());
            if (!PeerTransferWire.Fingerprint(result.After) || result.Delta is null || result.Delta.Length > PeerTransferWire.MaximumBytes
                || result.Moved < 0 || result.Moved > peer.Request.Amount
                || result.Delta.Length == 0 && (result.Moved != 0 || result.After != peer.Request.Before))
                throw new InvalidDataException("Invalid transfer backend result after commit.");
            peer.After = result.After; peer.Delta = result.Delta.ToArray(); peer.Moved = result.Moved;
            peer.Detail = (result.Detail ?? "")[..Math.Min(result.Detail?.Length ?? 0, PeerTransferWire.MaximumDetail)];
            peer.State = peer.Delta.Length == 0 ? "rejected" : "result";
        }
        catch { peer.State = "uncertain"; peer.Detail = "backend-failed-do-not-retry-move"; }
        return Reply(peer);
    }
    private static bool SameIntent(PeerTransferMessage a, PeerTransferMessage b) => a.Before == b.Before
        && a.Direction == b.Direction && a.Token == b.Token && a.Target == b.Target
        && a.Slot == b.Slot && a.Amount == b.Amount;
    private IReadOnlyList<PeerTransferMessage> Reply(Peer peer)
    {
        PeerTransferMessage Base() => new() { Session = session, Nonce = peer.Nonce, Sequence = peer.Request!.Sequence,
            Ticket = peer.Ticket, Kind = peer.State, Before = peer.Request.Before, After = peer.After,
            Direction = peer.Request.Direction, Token = peer.Request.Token, Target = peer.Request.Target,
            Slot = peer.Request.Slot, Amount = peer.Request.Amount, Moved = peer.Moved, Detail = peer.Detail };
        if (peer.State != "result") return new[] { Base() };
        int count = (peer.Delta.Length + PeerTransferWire.PageSize - 1) / PeerTransferWire.PageSize;
        string hash = PeerTransferWire.Hash(peer.Delta);
        List<PeerTransferMessage> pages = new(count);
        for (int i = 0; i < count; i++)
        {
            PeerTransferMessage page = Base(); page.Length = peer.Delta.Length; page.Hash = hash; page.Pages = count; page.Index = i;
            page.Data = peer.Delta.Skip(i * PeerTransferWire.PageSize).Take(PeerTransferWire.PageSize).ToArray(); pages.Add(page);
        }
        return pages;
    }
}
