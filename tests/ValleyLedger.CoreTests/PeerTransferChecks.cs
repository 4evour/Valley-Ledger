using ValleyLedger.Core;

internal static class PeerTransferChecks
{
    private const long Player = 22, Host = 11;
    private static readonly string Epoch = new('1', 32), Nonce = new('2', 32), Token = new('3', 32);
    private static readonly string Before = new('a', 64), After = new('b', 64);
    private sealed class Rig
    {
        public string Local = Before, Mirror = Before;
        public bool Frozen, NativeReady;
        public int Executions, Applies, Flushes, Releases;
        public byte[] Bytes = { 4, 8, 15, 16, 23, 42 };
        public bool ThrowAfterMove;
        public PeerTransferHost Server;
        public PeerTransferClient Client;
        public Rig()
        {
            Server = new(Epoch, _ => Mirror, (_, _) =>
            {
                Executions++; Mirror = After;
                if (ThrowAfterMove) throw new InvalidOperationException("injected after mutation");
                return new(After, Bytes, 2, "moved");
            });
            Server.Register(Player, Nonce);
            Client = new(Host, Epoch, Nonce, () => Local, () => Flushes++, () => Frozen = true,
                () => { Frozen = false; Releases++; }, (_, before, after) =>
                {
                    Applies++;
                    if (Local != before && Local != after) throw new InvalidOperationException("changed");
                    return () => { if (!NativeReady) return false; Local = after; return true; };
                });
        }
        public PeerTransferMessage Begin(long now = 0) => Client.Begin("withdraw", Token, -1, 2, now);
        public PeerTransferMessage Commit()
        {
            PeerTransferMessage prepared = Server.Receive(Player, Begin(), 1).Single();
            return Client.Receive(Host, prepared, 2)!;
        }
    }
    public static void Register(Action<string, Action> test, Action<bool, string> check)
    {
        void Check(bool value, string message) => check(value, message);
        test("peer transfer complete handshake waits for native receipt and ACK", () =>
        {
            Rig r = new(); var commit = r.Commit(); var result = r.Server.Receive(Player, commit, 3).Single();
            r.Client.Receive(Host, result, 4); r.Client.Tick(5);
            Check(r.Frozen && r.Client.State == "applying" && r.Client.Moved == 0, "packet arrival unlocked inventory");
            r.NativeReady = true; var ack = r.Client.Tick(6)!;
            Check(!r.Frozen && r.Client.Busy && r.Client.Moved == 2, "receipt/ACK phase wrong");
            r.Client.Receive(Host, r.Server.Receive(Player, ack, 7).Single(), 8);
            Check(!r.Client.Busy && r.Executions == 1 && r.Applies == 1 && r.Flushes == 1, "did not settle once");
        });
        test("peer duplicate commits and queries never repeat backend", () =>
        {
            Rig r = new(); var commit = r.Commit();
            var first = r.Server.Receive(Player, commit, 3).Single();
            for (int i = 0; i < 100; i++)
            {
                var duplicate = r.Server.Receive(Player, commit, 4 + i).Single();
                Check(first.Data.SequenceEqual(duplicate.Data), "cached payload changed");
                var query = commit.Copy(); query.Kind = "query"; r.Server.Receive(Player, query, 5 + i);
            }
            Check(r.Executions == 1, "replayed real movement");
        });
        test("peer backend failure after mutation stays uncertain without replay", () =>
        {
            Rig r = new() { ThrowAfterMove = true }; var commit = r.Commit();
            var result = r.Server.Receive(Player, commit, 3).Single(); r.Client.Receive(Host, result, 4);
            var query = r.Client.Tick(100000);
            Check(query is null && r.Frozen, "uncertain commit auto-queried or unlocked");
            r.Server.Receive(Player, commit, 100002);
            Check(r.Mirror == After && r.Frozen && r.Executions == 1 && r.Client.State == "uncertain", "uncertain commit retried/unlocked");
        });
        test("peer dropped commit can only query not blindly recommit", () =>
        {
            Rig r = new(); var commit = r.Commit(); var query = r.Client.Tick(5000)!;
            Check(query.Kind == "query" && r.Frozen && r.Executions == 0, "commit timeout unlocked/retried");
            var prepared = r.Server.Receive(Player, query, 5001).Single(); r.Client.Receive(Host, prepared, 5002);
            Check(r.Frozen && r.Client.State == "committed", "unknown commit status treated as rejection");
            var expired = r.Server.Receive(Player, commit, 20000).Single(); r.Client.Receive(Host, expired, 20001);
            Check(!r.Frozen && r.Executions == 0 && !r.Client.Busy, "definitive pre-execution rejection not handled");
        });
        test("peer prepare timeout releases only before commit and ignores late ticket", () =>
        {
            Rig r = new(); var prepare = r.Begin(); var late = r.Server.Receive(Player, prepare, 1).Single();
            var cancel = r.Client.Tick(10000)!; r.Client.Receive(Host, late, 10001);
            Check(!r.Frozen && cancel.Kind == "cancel" && r.Executions == 0 && !r.Client.Busy, "late ticket committed");
        });
        test("peer preflight local change cancels without a commit", () =>
        {
            Rig r = new(); var prepare = r.Begin(); var reply = r.Server.Receive(Player, prepare, 1).Single(); r.Local = After;
            var cancel = r.Client.Receive(Host, reply, 2)!; r.Server.Receive(Player, cancel, 3);
            Check(cancel.Kind == "cancel" && !r.Frozen && r.Executions == 0, "changed local baseline committed");
        });
        test("peer host baseline changes before commit reject without movement", () =>
        {
            Rig r = new(); var commit = r.Commit(); r.Mirror = new('c', 64);
            r.Client.Receive(Host, r.Server.Receive(Player, commit, 3).Single(), 4);
            Check(r.Executions == 0 && !r.Frozen && r.Client.State == "rejected", "stale mirror moved items");
        });
        test("peer wrong sender session nonce sequence and ticket cannot write", () =>
        {
            Rig r = new(); var commit = r.Commit();
            Check(r.Server.Receive(999, commit, 3).Count == 0, "unknown sender accepted");
            foreach (string field in new[] { "session", "nonce", "sequence", "ticket" })
            {
                var bad = commit.Copy();
                if (field == "session") bad.Session = new('4', 32);
                if (field == "nonce") bad.Nonce = new('4', 32);
                if (field == "sequence") bad.Sequence++;
                if (field == "ticket") bad.Ticket = new('4', 32);
                Check(r.Server.Receive(Player, bad, 3).Count == 0, field + " accepted");
            }
            Check(r.Executions == 0 && r.Frozen, "untrusted commit moved/unlocked");
        });
        test("peer untrusted result cannot unlock or parse native packet", () =>
        {
            Rig r = new(); var result = r.Server.Receive(Player, r.Commit(), 3).Single();
            r.Client.Receive(999, result, 4); var bad = result.Copy(); bad.Nonce = new('4', 32); r.Client.Receive(Host, bad, 5);
            Check(r.Frozen && r.Applies == 0 && r.Client.State == "committed", "untrusted result parsed");
        });
        test("peer out of order pages and identical duplicate pages apply once", () =>
        {
            Rig r = new() { Bytes = Enumerable.Range(0, 40000).Select(i => (byte)i).ToArray() };
            var result = r.Server.Receive(Player, r.Commit(), 3).Reverse().ToArray();
            r.Client.Receive(Host, result[0], 4); r.Client.Receive(Host, result[0], 5);
            Check(r.Applies == 0 && r.Frozen, "partial result parsed");
            foreach (var page in result.Skip(1)) r.Client.Receive(Host, page, 6);
            foreach (var page in result) r.Client.Receive(Host, page, 7);
            Check(r.Applies == 1 && r.Frozen, "duplicate parsed or unlocked");
        });
        test("peer conflicting page freezes and never parses partial native data", () =>
        {
            Rig r = new() { Bytes = new byte[20000] }; var result = r.Server.Receive(Player, r.Commit(), 3).ToArray();
            r.Client.Receive(Host, result[0], 4); var bad = result[0].Copy(); bad.Data = bad.Data.ToArray(); bad.Data[0] = 99;
            r.Client.Receive(Host, bad, 5); r.Client.Receive(Host, result[1], 6);
            Check(r.Applies == 0 && r.Frozen && r.Client.State == "uncertain", "conflicting bytes parsed");
        });
        test("peer checksum failure never calls native reader", () =>
        {
            Rig r = new(); var result = r.Server.Receive(Player, r.Commit(), 3).Single(); result.Data[0] ^= 1;
            r.Client.Receive(Host, result, 4);
            Check(r.Frozen && r.Applies == 0 && r.Client.State == "uncertain", "bad checksum applied");
        });
        test("peer page bounds reject oversized and inconsistent metadata", () =>
        {
            foreach (int value in new[] { -1, 0, PeerTransferWire.MaximumBytes + 1, int.MaxValue })
            {
                Rig r = new(); var result = r.Server.Receive(Player, r.Commit(), 3).Single(); result.Length = value;
                r.Client.Receive(Host, result, 4);
                Check(r.Frozen && r.Applies == 0 && r.Client.State == "uncertain", "invalid length parsed");
            }
        });
        test("peer ACK loss resends ACK without repeating native application", () =>
        {
            Rig r = new(); var commit = r.Commit(); var result = r.Server.Receive(Player, commit, 3).Single();
            r.Client.Receive(Host, result, 4); r.NativeReady = true; r.Client.Tick(5); var ack = r.Client.Tick(4000)!;
            var confirmed = r.Server.Receive(Player, ack, 4001).Single();
            Check(confirmed.Kind == "acked" && confirmed.Data.Length == 0 && r.Applies == 1, "ACK replay failed");
            r.Client.Receive(Host, confirmed, 4002); r.Server.Receive(Player, commit, 4003);
            Check(r.Executions == 1 && !r.Client.Busy, "ACK tombstone did not prevent replay");
        });
        test("peer unacknowledged result blocks a new sequence and nonce rotation", () =>
        {
            Rig r = new(); var commit = r.Commit(); r.Server.Receive(Player, commit, 3);
            var next = commit.Copy(); next.Kind = "prepare"; next.Ticket = ""; next.Before = After; next.Sequence++;
            Check(r.Server.Receive(Player, next, 4).Count == 0 && !r.Server.Register(Player, new('9', 32)), "unresolved result evicted");
            Check(r.Server.Register(Player, Nonce) && r.Executions == 1, "same connection nonce not idempotent");
        });
        test("peer backend reentrancy cannot enter a second real transfer", () =>
        {
            PeerTransferHost? server = null; PeerTransferMessage? commit = null; int executions = 0;
            server = new(Epoch, _ => Before, (_, _) => { executions++; server!.Receive(Player, commit!, 4); return new(After, new byte[] { 1 }, 2, ""); });
            server.Register(Player, Nonce); Rig r = new(); var prepare = r.Begin();
            commit = r.Client.Receive(Host, server.Receive(Player, prepare, 1).Single(), 2)!; server.Receive(Player, commit, 3);
            Check(executions == 1, "reentrant backend executed twice");
        });
        test("peer abandon after commit never disposes inventory protection", () =>
        {
            Rig r = new(); r.Commit(); r.Client.Abandon(); r.Client.CancelPrepare(); r.Client.Tick(long.MaxValue / 2);
            Check(r.Frozen && r.Client.Busy && r.Releases == 0, "exit or timeout silently released uncertain commit");
        });
        test("peer lost commit query eventually proves an expired ticket never executed", () =>
        {
            Rig r = new(); r.Commit(); var query = r.Client.Tick(20000)!;
            var reply = r.Server.Receive(Player, query, 20001).Single(); r.Client.Receive(Host, reply, 20002);
            Check(reply.Kind == "rejected" && !r.Frozen && !r.Client.Busy && r.Executions == 0, "lost commit cannot settle safely");
        });
        test("peer native apply exception retains protection and does not retry the parser", () =>
        {
            Rig r = new(); var result = r.Server.Receive(Player, r.Commit(), 3).Single(); r.Local = new('c', 64);
            r.Client.Receive(Host, result, 4); r.Client.Receive(Host, result, 5); r.Client.Abandon();
            Check(r.Applies == 1 && r.Frozen && r.Client.State == "uncertain", "failed native reader retried or unlocked");
        });
        test("peer can begin a higher sequence after confirmed ACK but old commit stays dead", () =>
        {
            Rig r = new(); var commit = r.Commit(); var result = r.Server.Receive(Player, commit, 3).Single();
            r.Client.Receive(Host, result, 4); r.NativeReady = true; var ack = r.Client.Tick(5)!;
            r.Client.Receive(Host, r.Server.Receive(Player, ack, 6).Single(), 7);
            var next = r.Begin(8); var prepared = r.Server.Receive(Player, next, 9).Single();
            Check(prepared.Kind == "prepared" && next.Sequence > commit.Sequence && r.Server.Receive(Player, commit, 10).Count == 0,
                "old operation replayed across new request");
        });
        test("peer cached result bytes are isolated from returned transport arrays", () =>
        {
            Rig r = new(); var commit = r.Commit(); var result = r.Server.Receive(Player, commit, 3).Single(); result.Data[0] = 99;
            var again = r.Server.Receive(Player, commit, 4).Single();
            Check(again.Data[0] == 4 && r.Executions == 1, "transport array corrupted cached result");
        });
        test("peer native receipt timeout reports uncertainty without unlocking or rereading", () =>
        {
            Rig r = new(); var result = r.Server.Receive(Player, r.Commit(), 3).Single(); r.Client.Receive(Host, result, 4);
            r.Client.Tick(20000); r.Client.Receive(Host, result, 20001);
            Check(r.Frozen && r.Client.State == "uncertain" && r.Applies == 1 && r.Releases == 0,
                "native receipt timeout unlocked or reread the packet");
        });
        test("peer expired unused prepare permits a higher sequence", () =>
        {
            Rig r = new(); var first = r.Begin(); r.Server.Receive(Player, first, 1); r.Client.Tick(10000);
            var second = r.Begin(20000); var result = r.Server.Receive(Player, second, 20001);
            Check(result.Count == 1 && result[0].Kind == "prepared" && second.Sequence > first.Sequence, "expired ticket blocks forever");
        });
        test("peer native receipt timeout never emits a query on the transition tick or later", () =>
        {
            Rig r = new(); var result = r.Server.Receive(Player, r.Commit(), 3).Single();
            r.Client.Receive(Host, result, 4);
            var timeout = r.Client.Tick(20000);
            Check(r.Client.State == "uncertain" && r.Client.Detail == "native-receipt-timeout-reconnect-required", "timeout did not become uncertain");
            Check(timeout is null, "uncertain transition tick emitted a query");
            var outbox = new List<PeerTransferMessage>();
            for (long now = 23000; now <= 44000; now += 3000)
            {
                var sent = r.Client.Tick(now);
                if (sent is not null) outbox.Add(sent);
            }
            Check(outbox.Count == 0, "uncertain tick emitted " + outbox.Count + " automatic queries");
            Check(r.Frozen && r.Applies == 1 && r.Releases == 0
                && r.Client.Detail == "native-receipt-timeout-reconnect-required", "uncertain timeout released protection or changed detail");
        });
        test("peer uncertain stops querying a cached multi-page host result", () =>
        {
            Rig r = new() { Bytes = Enumerable.Range(0, 40000).Select(i => (byte)i).ToArray() };
            var commit = r.Commit(); var result = r.Server.Receive(Player, commit, 3).ToArray();
            result[0].Data = result[0].Data.ToArray(); result[0].Data[0] ^= 1;
            r.Client.Receive(Host, result[0], 4);
            foreach (var page in result.Skip(1)) r.Client.Receive(Host, page, 5);
            Check(r.Client.State == "uncertain" && r.Client.Detail == "result-checksum-mismatch" && r.Frozen, "corrupt multipage result did not become uncertain");
            int queries = 0, cachedPages = 0;
            for (long now = 6000; now <= 36000; now += 3000)
            {
                var sent = r.Client.Tick(now);
                if (sent is null) continue;
                queries++; cachedPages += r.Server.Receive(Player, sent, now + 1).Count;
            }
            Check(queries == 0 && cachedPages == 0, "uncertain emitted " + queries + " queries and host re-sent " + cachedPages + " cached pages");
            Check(r.Frozen && r.Executions == 1 && r.Applies == 0 && r.Releases == 0
                && r.Client.Detail == "result-checksum-mismatch", "uncertain queries changed guard or diagnosis");
        });
        test("peer later uncertain or rejection cannot overwrite the first uncertain detail", () =>
        {
            Rig r = new(); var commit = r.Commit(); var result = r.Server.Receive(Player, commit, 3).Single();
            result.Data = result.Data.ToArray(); result.Data[0] ^= 1;
            r.Client.Receive(Host, result, 4);
            Check(r.Client.State == "uncertain" && r.Client.Detail == "result-checksum-mismatch", "checksum failure did not set initial detail");
            var later = result.Copy(); later.Kind = "uncertain"; later.Detail = "later-uncertain-detail";
            r.Client.Receive(Host, later, 5);
            Check(r.Client.State == "uncertain" && r.Client.Detail == "result-checksum-mismatch", "later uncertain overwrote the first detail");
            var rejection = result.Copy(); rejection.Kind = "rejected"; rejection.Detail = "later-rejection-detail";
            r.Client.Receive(Host, rejection, 6);
            Check(r.Client.State == "uncertain" && r.Client.Detail == "result-checksum-mismatch", "later rejection overwrote the first detail");
            var cached = r.Server.Receive(Player, commit, 7).Single();
            r.Client.Receive(Host, cached, 8);
            Check(r.Client.State == "uncertain" && r.Client.Detail == "result-checksum-mismatch"
                && r.Applies == 0 && r.Client.Moved == 0 && r.Frozen && r.Releases == 0, "later cached result changed uncertain state or guard");
        });
    }
}
