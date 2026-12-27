using Netcode;
using StardewValley;
using StardewValley.Objects;
using ValleyLedger.Core;
using ValleyLedger.Runtime;
using ValleyLedger.Storage;

internal static class NativePeerProtocolChecks
{
    private const long Host = 1;
    private static readonly string Epoch = new('1', 32), Nonce = new('2', 32), Token = new('3', 32);
    private sealed class Rig : IDisposable
    {
        public FarmerPair Pair;
        public Chest Chest = new();
        public NetRoot<Chest> ChestRoot;
        public PeerTransferHost Server;
        public PeerTransferClient Client;
        private IDisposable? lease;
        public int Executions, Applies;
        public Rig(bool deposit = false, int count = 8, int capacity = 12, int existing = 0, Item? extraBackpack = null)
        {
            Item original = HeadlessFarmerFixture.Item(count, 4); original.modData["ValleyLedger.fixture/native-protocol"] = "kept";
            ((StardewValley.Object)original).preserve.Value = StardewValley.Object.PreserveType.Wine;
            ((StardewValley.Object)original).preservedParentSheetIndex.Value = "900002";
            Item? backpack = deposit ? original : existing > 0 ? original.getOne() : null;
            if (backpack is not null && !deposit) backpack.Stack = existing;
            var initial = new List<Item?>();
            if (backpack is not null) initial.Add(backpack);
            if (extraBackpack is not null) initial.Add(extraBackpack);
            Pair = new FarmerPair(initial.ToArray());
            Pair.Host.Value.MaxItems = capacity; Pair.ResultToGuest(); Pair.Host.MarkClean(); Pair.Guest.MarkClean();
            if (!deposit) Chest.Items.Add(original);
            ChestRoot = new(Chest); Pair.Guest.Clock.InterpolationTicks = 15;
            Server = new(Epoch, _ => NativeInventorySync.Fingerprint(Pair.Host.Value), (_, request) =>
            {
                Executions++;
                var container = new NativeChestContainer(Chest, HeadlessFarmerFixture.Guest, () => true, mutex => mutex.Update(Game1.getOnlineFarmers()));
                TransferBatch<Item> batch = request.Direction == "withdraw"
                    ? TransferBatch<Item>.Withdraw(new[] { new TransferCandidate<Item>(container, Chest.Items.Where(i => i is not null).ToArray()!) },
                        Pair.Host.Value.Items, () => Pair.Host.Value.MaxItems, request.Amount, GameStacks.Instance)
                    : TransferBatch<Item>.Deposit(new[] { container }, Pair.Host.Value.Items, request.Slot,
                        Pair.Host.Value.Items[request.Slot]!, request.Amount, GameStacks.Instance);
                return NativePeerTransfer.Execute(Pair.Host, request, batch, 3);
            });
            Server.Register(HeadlessFarmerFixture.Guest, Nonce);
            Client = new(Host, Epoch, Nonce, () => NativeInventorySync.Fingerprint(Pair.Guest.Value), Pair.BaselineToHost,
                () => lease = PeerInventoryGuard.Freeze(Pair.Guest.Value), () => { lease?.Dispose(); lease = null; },
                (bytes, before, after) =>
                {
                    Applies++; NativeInventoryReceipt receipt = NativeInventorySync.BeginApply(Pair.Guest, HeadlessFarmerFixture.Guest, bytes, before, after);
                    return receipt.Poll;
                });
        }
        public PeerTransferMessage Commit(string direction, int amount)
        {
            var prepare = Client.Begin(direction, direction == "withdraw" ? Token : "", direction == "withdraw" ? -1 : 0, amount, 0);
            return Client.Receive(Host, Server.Receive(HeadlessFarmerFixture.Guest, prepare, 1).Single(), 2)!;
        }
        public PeerTransferMessage? Advance()
        {
            for (int i = 0; i < 80; i++)
            {
                Pair.Guest.TickTree(); var message = Client.Tick(10 + i);
                if (message is not null) return message;
            }
            return null;
        }
        public void Dispose() { lease?.Dispose(); GC.KeepAlive(ChestRoot); }
    }
    public static void Register(Action<string, Action> test, Action<bool, string> check)
    {
        test("shared protocol moves original native chest item and requires a verified receipt before ACK", () =>
        {
            using Rig r = new(); Item original = r.Chest.Items[0]; var commit = r.Commit("withdraw", 8);
            var result = r.Server.Receive(HeadlessFarmerFixture.Guest, commit, 3).Single();
            check(ReferenceEquals(r.Pair.Host.Value.Items[0], original) && r.Chest.Items[0] is null, "backend recreated the real host item");
            r.Client.Receive(Host, result, 4);
            check(PeerInventoryGuard.IsFrozen(r.Pair.Guest.Value) && r.Client.State == "applying", $"native Read state={r.Client.State}, frozen={PeerInventoryGuard.IsFrozen(r.Pair.Guest.Value)}, fingerprintMatches={NativeInventorySync.Fingerprint(r.Pair.Guest.Value) == NativeInventorySync.Fingerprint(r.Pair.Host.Value)}");
            var ack = r.Advance()!; r.Client.Receive(Host, r.Server.Receive(HeadlessFarmerFixture.Guest, ack, 100).Single(), 101);
            var received = (StardewValley.Object)r.Pair.Guest.Value.Items[0];
            check(r.Client.State == "completed" && !PeerInventoryGuard.IsFrozen(r.Pair.Guest.Value) && r.Applies == 1 && r.Executions == 1,
                "same production protocol/backend did not settle once");
            check(received.Stack == 8 && received.Quality == 4 && received.preservedParentSheetIndex.Value == "900002"
                && received.modData["ValleyLedger.fixture/native-protocol"] == "kept", "instance properties lost");
        });
        test("shared protocol retains native guard while an existing stack interpolates", () =>
        {
            using Rig r = new(existing: 2); var commit = r.Commit("withdraw", 5);
            foreach (var page in r.Server.Receive(HeadlessFarmerFixture.Guest, commit, 3)) r.Client.Receive(Host, page, 4);
            var earlyAck = r.Client.Tick(5);
            check(earlyAck is null && r.Client.State == "applying" && PeerInventoryGuard.IsFrozen(r.Pair.Guest.Value)
                && r.Pair.Guest.Value.Items[0]!.Stack == 2, "existing native stack was acknowledged before interpolation");
            var ack = r.Advance();
            check(ack?.Kind == "ack" && r.Pair.Guest.Value.Items[0]!.Stack == 7 && r.Chest.Items[0].Stack == 3
                && !PeerInventoryGuard.IsFrozen(r.Pair.Guest.Value), "interpolated stack did not converge conservatively");
        });
        test("shared protocol native partial capacity records only the moved quantity", () =>
        {
            using Rig r = new(existing: 997, capacity: 1); var commit = r.Commit("withdraw", 8);
            foreach (var page in r.Server.Receive(HeadlessFarmerFixture.Guest, commit, 3)) r.Client.Receive(Host, page, 4);
            r.Advance();
            check(r.Client.Moved == 2 && r.Pair.Guest.Value.Items[0]!.Stack == 999 && r.Chest.Items[0].Stack == 6,
                "partial-capacity native conservation failed");
        });
        test("shared protocol native deposit clears actual guest slot without item factories", () =>
        {
            using Rig r = new(deposit: true); Item original = r.Pair.Host.Value.Items[0]; var commit = r.Commit("deposit", 8);
            foreach (var page in r.Server.Receive(HeadlessFarmerFixture.Guest, commit, 3)) r.Client.Receive(Host, page, 4);
            var ack = r.Advance()!; r.Client.Receive(Host, r.Server.Receive(HeadlessFarmerFixture.Guest, ack, 100).Single(), 101);
            check(r.Pair.Guest.Value.Items[0] is null && ReferenceEquals(r.Chest.Items[0], original) && original.Stack == 8,
                "deposit lost identity or failed to clear client");
            check(r.Client.Moved == 8 && r.Client.State == "completed", "wrong receipt amount");
        });
        test("shared protocol duplicate native commit and result do not duplicate real quantities", () =>
        {
            using Rig r = new(); var commit = r.Commit("withdraw", 5);
            var result = r.Server.Receive(HeadlessFarmerFixture.Guest, commit, 3).Single();
            for (int i = 0; i < 20; i++)
            {
                r.Server.Receive(HeadlessFarmerFixture.Guest, commit, 4 + i); r.Client.Receive(Host, result, 5 + i);
            }
            var ack = r.Advance()!; r.Server.Receive(HeadlessFarmerFixture.Guest, ack, 100);
            check(r.Executions == 1 && r.Applies == 1 && r.Chest.Items[0].Stack == 3 && r.Pair.Guest.Value.Items[0]!.Stack == 5,
                "duplicate changed native conservation");
        });
        test("shared protocol missing native result keeps protection even after long timeout and abandon", () =>
        {
            using Rig r = new(); var commit = r.Commit("withdraw", 8); r.Server.Receive(HeadlessFarmerFixture.Guest, commit, 3);
            var query = r.Client.Tick(100000)!; r.Client.Abandon();
            check(query.Kind == "query" && PeerInventoryGuard.IsFrozen(r.Pair.Guest.Value) && r.Client.Busy,
                "missing result unlocked stale original inventory");
            check(r.Chest.Items[0] is null && r.Pair.Host.Value.Items[0]!.Stack == 8 && r.Pair.Guest.Value.Items.All(i => i is null),
                "fixture did not actually exercise the uncertain commit window");
        });
        test("shared protocol native full backpack reports zero movement with unchanged source", () =>
        {
            using Rig r = new(capacity: 0); Item original = r.Chest.Items[0]; var commit = r.Commit("withdraw", 8);
            var result = r.Server.Receive(HeadlessFarmerFixture.Guest, commit, 3).Single(); r.Client.Receive(Host, result, 4);
            check(result.Kind == "rejected" && r.Client.State == "rejected" && r.Client.Moved == 0
                && !PeerInventoryGuard.IsFrozen(r.Pair.Guest.Value) && ReferenceEquals(original, r.Chest.Items[0]) && original.Stack == 8,
                "full inventory mutated or retained an unnecessary guard");
        });
        test("shared protocol accepts a real tool inventory with client-only swing history", () =>
        {
            using Rig r = new(extraBackpack: new StardewValley.Tools.Axe { UpgradeLevel = 1 });
            var localAxe = (StardewValley.Tools.Axe)r.Pair.Guest.Value.Items[0]!;
            var hostAxe = (StardewValley.Tools.Axe)r.Pair.Host.Value.Items[0]!;
            localAxe.swingTicker = 222; hostAxe.swingTicker = 777;
            r.Pair.BaselineToHost();
            var commit = r.Commit("withdraw", 5);
            check(commit is not null && commit.Kind == "commit", "client with a tool was rejected before commit by baseline-changed");
            foreach (var page in r.Server.Receive(HeadlessFarmerFixture.Guest, commit!, 3)) r.Client.Receive(Host, page, 4);
            var ack = r.Advance()!;
            r.Client.Receive(Host, r.Server.Receive(HeadlessFarmerFixture.Guest, ack, 100).Single(), 101);
            check(r.Client.State == "completed" && r.Client.Moved == 5
                && localAxe.UpgradeLevel == 1 && r.Pair.Guest.Value.Items[1]?.Stack == 5
                && r.Chest.Items[0]?.Stack == 3, "tool inventory transfer did not preserve the tool and move real wood");
        });
    }
}
