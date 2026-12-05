using System.Diagnostics;
using System.Reflection;
using System.Runtime.Serialization;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Xna.Framework;
using Netcode;
using StardewValley;
using StardewValley.GameData.Objects;
using StardewValley.Inventories;
using StardewValley.ItemTypeDefinitions;
using StardewValley.Network;
using StardewValley.Objects;
using ValleyLedger.Core;
using ValleyLedger.Storage;
using SObject = StardewValley.Object;

internal static class AdapterChecks
{
    private const long Identity = 12345;
    public static int Run(string game, string reportPath)
    {
        InitializeSyntheticContentAndIdentity();
        List<object> checks = new(); int failures = 0; Stopwatch elapsed = Stopwatch.StartNew();
        void Check(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
        void Test(string name, Action run)
        {
            try { run(); checks.Add(new { name, passed = true, error = (string?)null }); Console.WriteLine("PASS " + name); }
            catch (Exception ex) { failures++; checks.Add(new { name, passed = false, error = ex.ToString() }); Console.WriteLine("FAIL " + name + ": " + ex); }
        }
        SObject Item(int count = 10, int quality = 0, string tag = "a")
        { var item = new SObject("900001", count) { Quality = quality }; item.modData["ValleyLedger.Test/fixture"] = tag; return item; }
        int Move(Inventory from, Inventory to, int capacity, int amount) => Transfer.Move(from, 0, to, capacity, amount, GameStacks.Instance);
        NativeChestContainer Container(Chest chest, Func<bool>? available = null, bool deferred = false)
            => new(chest, Identity, available ?? (() => true), deferred ? null : mutex => mutex.Update(Game1.getOnlineFarmers()));
        void Complete(TransferBatch<Item> batch)
        { for (int i = 0; i < 10 && !batch.IsFinished; i++) batch.Tick(i); Check(batch.IsFinished, "batch did not finish"); }

        Test("real Inventory whole stack keeps CLR identity and changes native root parent", () =>
        {
            var item = Item(); var from = new Inventory { item }; var to = new Inventory(); var rootA = new NetRoot<Inventory>(from); var rootB = new NetRoot<Inventory>(to);
            Check(Move(from, to, 72, 10) == 10 && from[0] is null && ReferenceEquals(to[0], item), "whole item not moved");
            Check(ReferenceEquals(item.NetFields.Root, rootB), "item still parented to the old network root"); GC.KeepAlive(rootA);
        });
        Test("real getOne split retains quality modData and independent object ownership", () =>
        {
            var item = Item(10, 4); var from = new Inventory { item }; var to = new Inventory();
            Check(Move(from, to, 36, 4) == 4 && item.Stack == 6 && to[0]!.Stack == 4, "wrong split quantities");
            Check(!ReferenceEquals(item, to[0]) && to[0]!.Quality == 4 && to[0]!.modData["ValleyLedger.Test/fixture"] == "a", "split metadata lost");
        });
        Test("real item qualities cannot merge", () =>
        {
            var source = new Inventory { Item(10, 2) }; var target = new Inventory { Item(10, 1) };
            Check(Move(source, target, 1, 5) == 0 && source[0]!.Stack == 10 && target[0]!.Stack == 10, "qualities merged");
        });
        Test("real item modData variants cannot merge", () =>
        {
            var source = new Inventory { Item(10, tag: "a") }; var target = new Inventory { Item(10, tag: "b") };
            Check(Move(source, target, 1, 5) == 0, "different modData merged");
        });
        Test("real matching stacks merge and clear the source without reordering slots", () =>
        {
            var source = new Inventory { Item(8), null }; var target = new Inventory { Item(990), null };
            Check(Move(source, target, 2, 8) == 8 && source[0] is null && source.Count == 2 && target[0]!.Stack == 998, "merge changed slots or totals");
        });
        Test("real inventory capacity beyond 36 is honored while the excluded range stays untouched", () =>
        {
            var source = new Inventory { Item(7) }; var target = new Inventory();
            for (int i = 0; i < 72; i++) target.Add(i < 36 ? Item(999) : null);
            Check(Move(source, target, 36, 7) == 0 && source[0]!.Stack == 7 && target[36] is null, "excluded slot changed");
            Check(Move(source, target, 72, 7) == 7 && target[36]!.Stack == 7 && source[0] is null, "expanded capacity ignored");
        });
        Test("real preserve-base metadata survives getOne split", () =>
        {
            var item = Item(); item.preserve.Value = SObject.PreserveType.Wine; item.preservedParentSheetIndex.Value = "900002";
            var from = new Inventory { item }; var to = new Inventory(); Check(Move(from, to, 36, 3) == 3, "did not split");
            Check(to[0] is SObject copy && copy.preserve.Value == SObject.PreserveType.Wine && copy.preservedParentSheetIndex.Value == "900002", "preserve base lost");
        });
        Test("real differently colored objects do not merge", () =>
        {
            var a = new ColoredObject("900001", 10, Color.Red); var b = new ColoredObject("900001", 10, Color.Blue);
            Check(!GameStacks.Instance.Compatible(a, b), "color variants were considered compatible");
        });
        Test("in-memory native root pair mirrors whole transfer and all tested instance attributes", () =>
        {
            var item = Item(20, 4); item.preserve.Value = SObject.PreserveType.Wine; item.preservedParentSheetIndex.Value = "900002";
            var pair = new RootPair(new Inventory { item }, new Inventory());
            Check(Move(pair.ClientSource.Value, pair.ClientTarget.Value, 36, 20) == 20, "client move failed"); pair.Deliver();
            Check(pair.Source.Value[0] is null && pair.Target.Value[0] is SObject received && received.Stack == 20 && received.Quality == 4
                && received.modData["ValleyLedger.Test/fixture"] == "a" && received.preservedParentSheetIndex.Value == "900002", "native paired deltas lost state");
        });
        Test("in-memory native root pair mirrors partial merge and preserves total quantity", () =>
        {
            var pair = new RootPair(new Inventory { Item(20) }, new Inventory { Item(990) });
            Check(Move(pair.ClientSource.Value, pair.ClientTarget.Value, 1, 20) == 9, "partial capacity wrong"); pair.Deliver();
            Check(pair.Source.Value[0]!.Stack == 11 && pair.Target.Value[0]!.Stack == 999, "paired root totals wrong");
        });
        Test("in-memory native roots mirror reverse deposit without item-ID reconstruction", () =>
        {
            var pair = new RootPair(new Inventory { Item(8, 2) }, new Inventory());
            Check(Move(pair.ClientSource.Value, pair.ClientTarget.Value, 36, 8) == 8, "first direction failed"); pair.Deliver();
            Check(Move(pair.ClientTarget.Value, pair.ClientSource.Value, 36, 5) == 5, "reverse direction failed"); pair.Deliver();
            Check(pair.Source.Value[0]!.Stack == 5 && pair.Target.Value[0]!.Stack == 3, "reverse deltas wrong");
        });
        Test("native mutex can acquire using all online identities without a current-map filter", () =>
        {
            var mutex = new NetMutex(); var root = new NetRoot<NetMutex>(mutex); int calls = 0;
            mutex.RequestLock(() => calls++); mutex.Update(Game1.getOnlineFarmers());
            Check(calls == 1 && mutex.IsLockHeld(), "native lock not acquired/kept"); mutex.ReleaseLock(); Check(!mutex.IsLocked(), "native release failed"); GC.KeepAlive(root);
        });
        Test("native mutex map-filtered update drops an owner absent from that map", () =>
        {
            var mutex = new NetMutex(); var root = new NetRoot<NetMutex>(mutex); var emptyMap = new GameLocation();
            mutex.RequestLock(); mutex.Update(Game1.getOnlineFarmers()); Check(mutex.IsLockHeld(), "precondition failed");
            mutex.Update(emptyMap); Check(!mutex.IsLocked(), "map-filtered lock unexpectedly retained an absent owner"); GC.KeepAlive(root);
        });
        Test("native chest lease and batch move an original stack and release the real mutex", () =>
        {
            var item = Item(8); var chest = new Chest(); chest.Items.Add(item); var root = new NetRoot<Chest>(chest); var bag = new Inventory();
            var batch = TransferBatch<Item>.Withdraw(new[] { new TransferCandidate<Item>(Container(chest), new Item[] { item }) }, bag, () => 72, 8, GameStacks.Instance); Complete(batch);
            Check(batch.Receipt!.Moved == 8 && chest.Items[0] is null && ReferenceEquals(bag[0], item) && !chest.GetMutex().IsLocked(), "native chest move or release failed"); GC.KeepAlive(root);
        });
        Test("native chest deposit only moves the selected actual backpack object", () =>
        {
            var item = Item(8); var chest = new Chest(); var root = new NetRoot<Chest>(chest); var bag = new Inventory { item };
            var batch = TransferBatch<Item>.Deposit(new[] { Container(chest) }, bag, 0, item, 5, GameStacks.Instance); Complete(batch);
            Check(batch.Receipt!.Moved == 5 && item.Stack == 3 && chest.Items[0]!.Stack == 5 && !chest.GetMutex().IsLocked(), "native deposit wrong"); GC.KeepAlive(root);
        });
        Test("native busy chest lock is not borrowed or released by a batch", () =>
        {
            var item = Item(8); var chest = new Chest(); chest.Items.Add(item); var root = new NetRoot<Chest>(chest);
            chest.GetMutex().RequestLock(); chest.GetMutex().Update(Game1.getOnlineFarmers()); Check(chest.GetMutex().IsLockHeld(), "precondition failed");
            var batch = TransferBatch<Item>.Withdraw(new[] { new TransferCandidate<Item>(Container(chest), new Item[] { item }) }, new Inventory(), () => 36, 5, GameStacks.Instance); Complete(batch);
            Check(batch.Receipt!.Moved == 0 && batch.Receipt.BusyContainers == 1 && item.Stack == 8 && chest.GetMutex().IsLockHeld(), "pre-existing lock released");
            chest.GetMutex().ReleaseLock(); GC.KeepAlive(root);
        });
        Test("native late acquisition after batch cancellation cannot mutate inventories", () =>
        {
            var item = Item(8); var chest = new Chest(); chest.Items.Add(item); var root = new NetRoot<Chest>(chest); var bag = new Inventory();
            var batch = TransferBatch<Item>.Withdraw(new[] { new TransferCandidate<Item>(Container(chest, deferred: true), new Item[] { item }) }, bag, () => 36, 5, GameStacks.Instance);
            batch.Tick(0); batch.Cancel(); chest.GetMutex().Update(Game1.getOnlineFarmers());
            Check(batch.Receipt?.End == TransferEnd.Cancelled && item.Stack == 8 && bag.Count == 0 && !chest.GetMutex().IsLocked(), "late native callback mutated or retained a lock"); GC.KeepAlive(root);
        });
        Test("native acquisition revalidates an unavailable chest and releases without moving", () =>
        {
            var item = Item(8); var chest = new Chest(); chest.Items.Add(item); var root = new NetRoot<Chest>(chest); var bag = new Inventory(); bool available = true;
            var batch = TransferBatch<Item>.Withdraw(new[] { new TransferCandidate<Item>(Container(chest, () => available, deferred: true), new Item[] { item }) }, bag, () => 36, 5, GameStacks.Instance);
            batch.Tick(0); available = false; chest.GetMutex().Update(Game1.getOnlineFarmers()); Complete(batch);
            Check(batch.Receipt!.Moved == 0 && item.Stack == 8 && bag.Count == 0 && !chest.GetMutex().IsLocked(), "stale native callback mutated"); GC.KeepAlive(root);
        });
        string dll = Path.Combine(game, "Stardew Valley.dll");
        using var file = File.OpenRead(dll);
        using var hasher = SHA256.Create();
        var report = new
        {
            suite = "ValleyLedger.GameAdapterTests",
            evidenceScope = "Installed game assemblies + synthetic content and minimal identity fixture only; no graphics, disk saves, SMAPI events, network transport or two-computer test.",
            gameAssemblyVersion = FileVersionInfo.GetVersionInfo(dll).FileVersion,
            gameAssemblySha256 = Convert.ToHexString(hasher.ComputeHash(file)).ToLowerInvariant(),
            total = checks.Count, failures, durationMilliseconds = elapsed.ElapsedMilliseconds, checks
        };
        Directory.CreateDirectory(Path.GetDirectoryName(reportPath)!);
        File.WriteAllText(reportPath, JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine($"{checks.Count - failures}/{checks.Count} installed-assembly checks passed; no game process or real save opened.");
        return failures == 0 ? 0 : 1;
    }
    private static void InitializeSyntheticContentAndIdentity()
    {
        Game1.objectData = new Dictionary<string, ObjectData>
        {
            ["900001"] = new() { Name = "Synthetic A", DisplayName = "Synthetic A", Description = "Original test fixture", Type = "Basic", Category = -15, Price = 50, SpriteIndex = 0 },
            ["900002"] = new() { Name = "Synthetic B", DisplayName = "Synthetic B", Description = "Original test fixture", Type = "Basic", Category = -15, Price = 10, SpriteIndex = 0 }
        };
        ItemRegistry.AddTypeDefinition(new ObjectDataDefinition());
        // Farmer's normal constructor loads sprite definitions via FarmerTeam. This fixture
        // intentionally sets ONLY identity and the null current-location getter used by NetMutex.
        // It is not a simulated running game and must not be described as one.
        Game1.game1 = (Game1)FormatterServices.GetUninitializedObject(typeof(Game1));
        var farmer = (Farmer)FormatterServices.GetUninitializedObject(typeof(Farmer));
        typeof(Farmer).GetField("uniqueMultiplayerID", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!.SetValue(farmer, new NetLong(Identity));
        typeof(Farmer).GetField("locationBeforeForcedEvent", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!.SetValue(farmer, new NetString());
        typeof(Character).GetField("currentLocationRef", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(farmer, new NetLocationRef());
        typeof(Game1).GetField("_player", BindingFlags.Static | BindingFlags.NonPublic)!.SetValue(null, farmer);
        Game1.otherFarmers = new NetRootDictionary<long, Farmer>();
    }
    private sealed class RootPair
    {
        public NetRoot<Inventory> Source { get; }
        public NetRoot<Inventory> Target { get; }
        public NetRoot<Inventory> ClientSource { get; }
        public NetRoot<Inventory> ClientTarget { get; }
        public RootPair(Inventory source, Inventory target)
        {
            Source = new(source); Target = new(target); ClientSource = Connect(Source); ClientTarget = Connect(Target);
            Source.MarkClean(); Target.MarkClean();
        }
        private static NetRoot<Inventory> Connect(NetRoot<Inventory> host)
        {
            using var stream = new MemoryStream(); using var writer = new BinaryWriter(stream);
            host.CreateConnectionPacket(writer, 42); writer.Flush(); stream.Position = 0;
            using var reader = new BinaryReader(stream); var client = NetRoot<Inventory>.Connect(reader); client.Clock.InterpolationTicks = 0; return client;
        }
        public void Deliver() { Apply(Source, Delta(ClientSource)); Apply(Target, Delta(ClientTarget)); }
        private static byte[] Delta(NetRoot<Inventory> root)
        { using var stream = new MemoryStream(); using var writer = new BinaryWriter(stream); root.Write(writer); return stream.ToArray(); }
        private static void Apply(NetRoot<Inventory> root, byte[] bytes)
        { using var reader = new BinaryReader(new MemoryStream(bytes)); root.Read(reader); root.TickTree(); }
    }
}
