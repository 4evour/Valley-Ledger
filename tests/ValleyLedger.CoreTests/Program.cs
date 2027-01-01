using System.Diagnostics;
using System.Text.Json;
using ValleyLedger.Core;

if (args.Length == 2 && args[0] == "--validate-book")
{
    try
    {
        KnowledgeBook book = KnowledgeBook.Load(args[1]);
        Console.WriteLine(JsonSerializer.Serialize(new { valid = true, book.ItemCount, book.Version,
            scope = "schema/provenance metadata validation only; not source truth, legal or game-runtime proof" }));
        return 0;
    }
    catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException)
    { Console.WriteLine(JsonSerializer.Serialize(new { valid = false, reason = ex.Message })); return 2; }
}

// No game, SMAPI, save files, network access, or third-party test packages are used here.
var checks = new List<object>();
int failures = 0;
long randomMoves = 0;
var started = Stopwatch.StartNew();
void Check(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
void Test(string name, Action action)
{
    try { action(); checks.Add(new { name, passed = true, error = (string?)null }); Console.WriteLine($"PASS {name}"); }
    catch (Exception ex) { failures++; checks.Add(new { name, passed = false, error = ex.Message }); Console.WriteLine($"FAIL {name}: {ex.Message}"); }
}
if (args.Length == 1 && args[0] == "--categories-only")
{
    CategoryChecks.Register(Test, Check);
    Console.WriteLine(JsonSerializer.Serialize(new { checks = checks.Count, failures, scope = "item category rules only; no game or truth-of-metadata claim" }));
    return failures == 0 ? 0 : 1;
}
if (args.Length == 1 && args[0] == "--knowledge-only")
{
    KnowledgeChecks.Register(Test, Check);
    Console.WriteLine(JsonSerializer.Serialize(new { checks = checks.Count, failures, scope = "knowledge reader and rendering only" }));
    return failures == 0 ? 0 : 1;
}
if (args.Length == 1 && args[0] == "--layout-only")
{
    LayoutChecks.Register(Test, Check);
    SelectionChecks.Register(Test, Check);
    Console.WriteLine(JsonSerializer.Serialize(new { checks = checks.Count, failures, scope = "compact menu geometry, filtered selection decisions and repository-source wiring checks only; not native rendering or input validation" }));
    return failures == 0 ? 0 : 1;
}
if (args.Length == 1 && args[0] == "--openkey-only")
{
    OpenKeyChecks.Register(Test, Check);
    Console.WriteLine(JsonSerializer.Serialize(new { checks = checks.Count, failures, scope = "open-key normalization and validation rules plus repository-source wiring checks only; not game or SMAPI runtime validation" }));
    return failures == 0 ? 0 : 1;
}
if (args.Length == 1 && args[0] == "--calendar-only")
{
    CalendarChecks.Register(Test, Check);
    Console.WriteLine(JsonSerializer.Serialize(new { checks = checks.Count, failures, scope = "vanilla calendar wrapper and repository-source wiring checks only; not game runtime validation" }));
    return failures == 0 ? 0 : 1;
}
var stacks = new TestStacks();
List<TestItem?> Items(params TestItem?[] values) => values.ToList();
int Move(IList<TestItem?> from, int slot, IList<TestItem?> to, int capacity, int amount) => Transfer.Move(from, slot, to, capacity, amount, stacks);

Test("empty source and null slot are no-ops", () =>
{
    Check(Move(Items(), 0, Items(), 10, 1) == 0, "empty source moved");
    Check(Move(Items((TestItem?)null), 0, Items(), 10, 1) == 0, "null source moved");
});
Test("invalid slot quantity and capacity are no-ops", () =>
{
    var from = Items(new TestItem("iron", 20)); var to = Items();
    foreach (int amount in new[] { 0, -1, int.MinValue }) Check(Move(from, 0, to, 10, amount) == 0, "invalid quantity accepted");
    Check(Move(from, -1, to, 10, 1) == 0 && Move(from, 1, to, 10, 1) == 0, "invalid slot accepted");
    Check(Move(from, 0, to, 0, 1) == 0 && Move(from, 0, to, -1, 1) == 0, "invalid capacity accepted");
    Check(from[0]!.Count == 20 && to.Count == 0, "invalid request mutated inventories");
});
Test("same inventory rejected without mutation", () =>
{
    var list = Items(new TestItem("iron", 20), null); Check(Move(list, 0, list, 2, 8) == 0 && list[0]!.Count == 20, "self move changed source");
});
Test("whole stack preserves original object", () =>
{
    TestItem item = new TestItem("iron", 20); var from = Items(item); var to = Items();
    Check(Move(from, 0, to, 10, 20) == 20 && from[0] is null && ReferenceEquals(to[0], item), "whole stack was not transferred by identity");
});
Test("split preserves metadata but not object identity", () =>
{
    TestItem item = new TestItem("wine", 20, variant: "starfruit", quality: 4); item.Data["custom"] = "retained";
    var from = Items(item); var to = Items(); Check(Move(from, 0, to, 1, 7) == 7, "wrong count");
    Check(item.Count == 13 && to[0]!.Count == 7 && !ReferenceEquals(item, to[0]), "bad split");
    Check(to[0]!.Key == item.Key && to[0]!.Data["custom"] == "retained" && !ReferenceEquals(item.Data, to[0]!.Data), "metadata lost or aliased");
});
Test("merges and then uses an empty slot", () =>
{
    var from = Items(new TestItem("iron", 20, limit: 99)); var to = Items(new TestItem("iron", 94, limit: 99), null);
    Check(Move(from, 0, to, 2, 20) == 20 && to[0]!.Count == 99 && to[1]!.Count == 15 && from[0] is null, "merge/split total wrong");
});
Test("partial space returns only actual movement", () =>
{
    var from = Items(new TestItem("iron", 20, limit: 99)); var to = Items(new TestItem("iron", 94, limit: 99));
    Check(Move(from, 0, to, 1, 20) == 5 && from[0]!.Count == 15 && to[0]!.Count == 99, "did not retain remainder");
});
Test("full destination changes nothing", () =>
{
    var from = Items(new TestItem("iron", 20)); var to = Items(new TestItem("stone", 99));
    Check(Move(from, 0, to, 1, 20) == 0 && from[0]!.Count == 20 && to[0]!.Id == "stone", "full destination lost items");
});
Test("requested quantity cannot exceed source", () =>
{
    var from = Items(new TestItem("iron", 20)); var to = Items(); Check(Move(from, 0, to, 1, int.MaxValue) == 20 && to[0]!.Count == 20 && from[0] is null, "source overdrawn");
});
Test("capacity excludes later slots without reordering", () =>
{
    var from = Items(new TestItem("iron", 20)); TestItem after = new TestItem("iron", 5); var to = Items(new TestItem("stone", 99), null, after);
    Check(Move(from, 0, to, 1, 20) == 0 && ReferenceEquals(to[2], after) && to[1] is null, "out-of-capacity slot used");
});
Test("different qualities never merge", () =>
{
    var from = Items(new TestItem("potato", 20, quality: 4)); var to = Items(new TestItem("potato", 50, quality: 0));
    Check(Move(from, 0, to, 1, 20) == 0 && from[0]!.Count == 20 && to[0]!.Count == 50, "quality merge");
});
Test("different bases and modData never merge", () =>
{
    TestItem source = new TestItem("wine", 20, variant: "starfruit"); source.Data["x"] = "one";
    TestItem target = new TestItem("wine", 10, variant: "starfruit"); target.Data["x"] = "two";
    var from = Items(source); var to = Items(target); Check(Move(from, 0, to, 1, 20) == 0, "custom data merged");
    to[0] = new TestItem("wine", 10, variant: "ancient"); Check(Move(from, 0, to, 1, 20) == 0, "different base merged");
});
Test("non-stackable objects occupy separate slots", () =>
{
    TestItem first = new TestItem("ring", 1, limit: 1); TestItem second = new TestItem("ring", 1, limit: 1);
    var from = Items(first); var to = Items(second); Check(Move(from, 0, to, 2, 1) == 1 && ReferenceEquals(to[0], second) && ReferenceEquals(to[1], first), "nonstackable identity lost");
});
Test("fully merged source becomes null without removing slot", () =>
{
    var from = Items(new TestItem("iron", 4), new TestItem("stone", 7)); var to = Items(new TestItem("iron", 8));
    Check(Move(from, 0, to, 1, 4) == 4 && from.Count == 2 && from[0] is null && from[1]!.Id == "stone" && to[0]!.Count == 12, "slot changed or stale zero source retained");
});
Test("request fence rejects zero negative duplicate and stale sequences", () =>
{
    var fence = new RequestFence(); Check(!fence.Accept(10, 0) && !fence.Accept(10, -1), "invalid sequence accepted");
    Check(fence.Accept(10, 1) && !fence.Accept(10, 1) && fence.Accept(10, 3) && !fence.Accept(10, 2) && !fence.Accept(10, 1), "replay accepted");
});
Test("request fence isolates players and has explicit session reset", () =>
{
    var fence = new RequestFence(); Check(fence.Accept(10, long.MaxValue) && fence.Accept(11, 1) && !fence.Accept(10, 1), "player histories mixed");
    fence.Clear(); Check(fence.Accept(10, 1), "explicit reset did not clear fence");
});
Test("640000 seeded legal moves conserve every variant and preserve unique ownership", () =>
{
    for (int seed = 0; seed < 64; seed++)
    {
        var random = new Random(seed); var inventories = new List<TestItem?>[4];
        for (int v = 0; v < inventories.Length; v++)
        {
            inventories[v] = new();
            for (int i = 0; i < 12; i++)
            {
                if (random.Next(4) == 0) { inventories[v].Add(null); continue; }
                int limit = random.Next(5) == 0 ? 1 : 99;
                TestItem item = new TestItem("item" + random.Next(5), random.Next(1, limit + 1), limit, "base" + random.Next(3), random.Next(3));
                item.Data["tag"] = random.Next(3).ToString(); inventories[v].Add(item);
            }
        }
        Dictionary<string, int> Totals() => inventories.SelectMany(x => x).Where(x => x is not null).GroupBy(x => x!.Key).ToDictionary(g => g.Key, g => g.Sum(x => x!.Count));
        var baseline = Totals();
        for (int step = 0; step < 10000; step++)
        {
            int a = random.Next(4), b = random.Next(4), slot = random.Next(inventories[a].Count + 1), requested = random.Next(1, 180);
            int before = inventories[a].Sum(x => x?.Count ?? 0), beforeTarget = inventories[b].Sum(x => x?.Count ?? 0);
            int moved = Move(inventories[a], slot, inventories[b], 12, requested); randomMoves++;
            Check(moved >= 0 && moved <= requested, $"bad actual movement seed={seed} step={step}");
            if (a != b) Check(before - inventories[a].Sum(x => x?.Count ?? 0) == moved && inventories[b].Sum(x => x?.Count ?? 0) - beforeTarget == moved, $"delta mismatch seed={seed} step={step}");
            var current = Totals(); Check(current.Count == baseline.Count && baseline.All(pair => current.TryGetValue(pair.Key, out int count) && count == pair.Value), $"variant conservation failed seed={seed} step={step}");
            var seen = new HashSet<TestItem>(ReferenceEqualityComparer.Instance);
            foreach (TestItem? item in inventories.SelectMany(x => x))
                if (item is not null) Check(item.Count > 0 && item.Count <= item.Limit && seen.Add(item), $"invalid stack or duplicate reference seed={seed} step={step}");
        }
    }
});
Test("creative gate defaults disabled and requires a begun join", () =>
{
    var gate = new CreativeGate();
    Check(!gate.Enabled && !gate.Apply(1, "", "session", true), "uninitialized policy enabled creative");
});
Test("creative gate accepts current host and current join nonce", () =>
{
    var gate = new CreativeGate(); gate.Begin(12);
    Check(gate.Apply(12, gate.Nonce, "session-one", true) && gate.Enabled, "valid host policy rejected");
});
Test("creative gate rejects policy forged by another peer", () =>
{
    var gate = new CreativeGate(); gate.Begin(12);
    Check(!gate.Apply(13, gate.Nonce, "session-one", true) && !gate.Enabled, "other peer enabled creative");
});
Test("creative gate rejects stale join nonce and empty session", () =>
{
    var gate = new CreativeGate(); gate.Begin(12); string old = gate.Nonce; gate.Begin(12);
    Check(old != gate.Nonce && !gate.Apply(12, old, "session-one", true), "old join accepted");
    Check(!gate.Apply(12, gate.Nonce, " ", true) && !gate.Enabled, "empty host session accepted");
});
Test("creative gate pins host session until a new join", () =>
{
    var gate = new CreativeGate(); gate.Begin(12); gate.Apply(12, gate.Nonce, "one", true);
    Check(!gate.Apply(12, gate.Nonce, "two", false) && gate.Enabled, "different session changed current policy");
    gate.Begin(12); Check(!gate.Enabled && gate.Apply(12, gate.Nonce, "two", true), "new join did not reset host session");
});
Test("creative gate host can disable and reset invalidates all old messages", () =>
{
    var gate = new CreativeGate(); gate.Begin(12); string nonce = gate.Nonce; gate.Apply(12, nonce, "one", true);
    Check(gate.Apply(12, nonce, "one", false) && !gate.Enabled, "disable not applied");
    gate.Reset(); Check(!gate.Apply(12, nonce, "one", true) && !gate.Enabled, "reset gate accepted old message");
});
Test("creative amount bounds reject zero negative overflow-sized requests", () =>
{
    Check(CreativeGate.ValidAmount(1) && CreativeGate.ValidAmount(9999), "valid amount rejected");
    foreach (int value in new[] { int.MinValue, -1, 0, 10000, int.MaxValue }) Check(!CreativeGate.ValidAmount(value), "invalid amount accepted");
});
Test("creative quality enum rejects unsupported values", () =>
{
    foreach (int value in new[] { 0, 1, 2, 4 }) Check(CreativeGate.ValidQuality(value), "valid quality rejected");
    foreach (int value in new[] { -1, 3, 5, int.MaxValue }) Check(!CreativeGate.ValidQuality(value), "invalid quality accepted");
});
BatchChecks.Register(Test, Check);
SnapshotChecks.Register(Test, Check);
BoxWorkspaceChecks.Register(Test, Check);
PeerTransferChecks.Register(Test, Check);
KnowledgeChecks.Register(Test, Check);
LayoutChecks.Register(Test, Check);
OpenKeyChecks.Register(Test, Check);
SelectionChecks.Register(Test, Check);
CalendarChecks.Register(Test, Check);
var report = new { suite = "ValleyLedger.CoreTests", evidenceScope = "game-independent core only; not game adapter or multiplayer validation", total = checks.Count, failures, randomMoves, durationMilliseconds = started.ElapsedMilliseconds, checks };
string reportJson = JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true });
if (args.Length == 2 && args[0] == "--report")
{
    string file = Path.GetFullPath(args[1]); Directory.CreateDirectory(Path.GetDirectoryName(file)!); File.WriteAllText(file, reportJson);
}
Console.WriteLine($"{checks.Count - failures}/{checks.Count} checks passed; {randomMoves} seeded moves; {started.ElapsedMilliseconds}ms.");
return failures == 0 ? 0 : 1;

sealed class TestItem
{
    public string Id { get; }
    public int Count { get; set; }
    public int Limit { get; }
    public string Variant { get; }
    public int Quality { get; }
    public Dictionary<string, string> Data { get; } = new();
    public string Key => $"{Id}|{Limit}|{Variant}|{Quality}|{string.Join(';', Data.OrderBy(p => p.Key).Select(p => p.Key + '=' + p.Value))}";
    public TestItem(string id, int count, int limit = 99, string variant = "", int quality = 0)
    { Id = id; Count = count; Limit = limit; Variant = variant; Quality = quality; }
}
sealed class TestStacks : IStacks<TestItem>
{
    public int Count(TestItem item) => item.Count;
    public int Limit(TestItem item) => item.Limit;
    public void SetCount(TestItem item, int count) => item.Count = count;
    public bool Compatible(TestItem a, TestItem b) => a.Limit > 1 && a.Key == b.Key;
    public TestItem SplitCopy(TestItem item, int count)
    {
        var result = new TestItem(item.Id, count, item.Limit, item.Variant, item.Quality);
        foreach (var pair in item.Data) result.Data.Add(pair.Key, pair.Value); return result;
    }
}
