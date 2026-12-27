using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Xna.Framework;
using Netcode;
using StardewValley;
using StardewValley.Inventories;
using StardewValley.Objects;
using ValleyLedger.Core;
using ValleyLedger.Storage;
using SObject = StardewValley.Object;

internal static class NativeSyncChecks
{
    public static int Run(string game, string reportPath)
    {
        using HeadlessFarmerFixture fixture = new();
        List<object> checks = new(); int failures = 0; Stopwatch timer = Stopwatch.StartNew();
        void Check(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
        void Test(string name, Action run)
        {
            try { run(); checks.Add(new { name, passed = true, error = (string?)null }); Console.WriteLine($"PASS {name}"); }
            catch (Exception ex) { failures++; checks.Add(new { name, passed = false, error = ex.ToString() }); Console.WriteLine($"FAIL {name}: {ex}"); }
        }
        int Move(Inventory from, int slot, Inventory to, int capacity, int count) => Transfer.Move(from, slot, to, capacity, count, GameStacks.Instance);
        var id = HeadlessFarmerFixture.Guest;
        SObject Item(int count, int quality = 0) => HeadlessFarmerFixture.Item(count, quality);

        Test("actual Farmer connection packet preserves inventory fingerprint without a running game", () =>
        {
            var item = Item(8, 4); item.modData["ValleyLedger.fixture"] = "original";
            var pair = new FarmerPair(item, null, Item(3, 1));
            Check(NativeInventorySync.Fingerprint(pair.Host.Value) == NativeInventorySync.Fingerprint(pair.Guest.Value), "full packet fingerprint mismatch");
            Check(pair.Guest.Value.Items[0]!.Quality == 4 && pair.Guest.Value.Items[0]!.modData["ValleyLedger.fixture"] == "original", "native serialization lost metadata");
        });
        Test("inventory fingerprint ignores local-only fields but still tracks synchronized tool state", () =>
        {
            var axe = new StardewValley.Tools.Axe { UpgradeLevel = 2 }; axe.swingTicker = 17;
            var scaled = Item(3); scaled.scale = new Vector2(1f, 1f);
            var pair = new FarmerPair(axe, scaled);
            var localAxe = (StardewValley.Tools.Axe)pair.Guest.Value.Items[0]!;
            var hostAxe = (StardewValley.Tools.Axe)pair.Host.Value.Items[0]!;
            var localObject = (SObject)pair.Guest.Value.Items[1]!;
            var hostObject = (SObject)pair.Host.Value.Items[1]!;
            localAxe.swingTicker = 101; hostAxe.swingTicker = 909;
            localObject.scale = new Vector2(4f, 0f); hostObject.scale = new Vector2(1f, 1f);
            Check(NativeInventorySync.Fingerprint(pair.Host.Value) == NativeInventorySync.Fingerprint(pair.Guest.Value),
                "client-local animation fields caused a false baseline mismatch for a tool or scaled object");
            string baseline = NativeInventorySync.Fingerprint(pair.Guest.Value);
            localAxe.UpgradeLevel = 4;
            Check(NativeInventorySync.Fingerprint(pair.Guest.Value) != baseline, "fingerprint ignored a synchronized tool upgrade");
            pair.BaselineToHost();
            Check(NativeInventorySync.Fingerprint(pair.Host.Value) == NativeInventorySync.Fingerprint(pair.Guest.Value),
                "updated tool state did not establish a matching host baseline");
        });
        Test("inventory fingerprint ignores backing-list capacity after guest inventory growth", () =>
        {
            Item?[] initial = Enumerable.Range(0, 12).Select(_ => (Item?)null).ToArray(); initial[0] = Item(5);
            var pair = new FarmerPair(initial);
            pair.Guest.Value.MaxItems = 36;
            pair.Guest.Value.Items.Clear();
            while (pair.Guest.Value.Items.Count < 36) pair.Guest.Value.Items.Add(null);
            pair.Guest.Value.Items[0] = Item(5);
            pair.BaselineToHost();
            Check(pair.Host.Value.Items.Count == 36 && pair.Guest.Value.Items.Count == 36, "fixture list count mismatch");
            Check(NativeInventorySync.Fingerprint(pair.Host.Value) == NativeInventorySync.Fingerprint(pair.Guest.Value),
                "backing capacity caused a false baseline mismatch after guest inventory growth");
        });
        Test("incoming guest Farmer delta establishes a clean matching host baseline", () =>
        {
            var pair = new FarmerPair(Item(8)); pair.Guest.Value.Items[0]!.Stack = 6; pair.BaselineToHost();
            Check(pair.Host.Value.Items[0]!.Stack == 6 && !pair.Host.Dirty, "host baseline not received or remained locally dirty");
            Check(NativeInventorySync.Fingerprint(pair.Host.Value) == NativeInventorySync.Fingerprint(pair.Guest.Value), "baseline fingerprints differ");
        });
        Test("host chest withdrawal into a real remote Farmer mirror reaches the original guest root", () =>
        {
            var pair = new FarmerPair(); var item = Item(8, 4); item.modData["ValleyLedger.fixture"] = "real";
            item.preserve.Value = SObject.PreserveType.Wine; item.preservedParentSheetIndex.Value = "900002";
            var chest = new Chest(); chest.Items.Add(item); var chestRoot = new NetRoot<Chest>(chest);
            Check(Move(chest.Items, 0, pair.Host.Value.Items, 12, 8) == 8, "withdrawal failed");
            Check(ReferenceEquals(pair.Host.Value.Items[0], item) && chest.Items[0] is null, "host whole-stack identity lost");
            var originalFarmer = pair.Guest.Value; pair.ResultToGuest();
            Check(ReferenceEquals(pair.Guest.Value, originalFarmer) && pair.Guest.Value.Items[0] is SObject received && received.Stack == 8
                && received.Quality == 4 && received.modData["ValleyLedger.fixture"] == "real" && received.preservedParentSheetIndex.Value == "900002", "recipient root/metadata mismatch");
            GC.KeepAlive(chestRoot);
        });
        Test("host partial merge into a remote Farmer preserves total and source remainder", () =>
        {
            var pair = new FarmerPair(Item(990)); var item = Item(20); var chest = new Chest(); chest.Items.Add(item); var root = new NetRoot<Chest>(chest);
            Check(Move(chest.Items, 0, pair.Host.Value.Items, 1, 20) == 9, "wrong partial merge"); pair.ResultToGuest();
            Check(item.Stack == 11 && pair.Guest.Value.Items[0]!.Stack == 999 && pair.Host.Value.Items[0]!.Stack == 999, "partial total mismatch"); GC.KeepAlive(root);
        });
        Test("host deposit moves the remote mirror's actual object into a real chest and clears the guest slot", () =>
        {
            var pair = new FarmerPair(Item(8, 2)); var original = pair.Host.Value.Items[0]; var chest = new Chest(); var root = new NetRoot<Chest>(chest);
            Check(Move(pair.Host.Value.Items, 0, chest.Items, 36, 8) == 8 && ReferenceEquals(chest.Items[0], original), "deposit identity lost");
            pair.ResultToGuest(); Check(pair.Guest.Value.Items[0] is null && chest.Items[0]!.Stack == 8, "guest source was not cleared"); GC.KeepAlive(root);
        });
        Test("native Farmer result replay is idempotent and later normal guest updates still synchronize", () =>
        {
            var pair = new FarmerPair(Item(8)); pair.Host.Value.Items[0]!.Stack = 14; byte[] result = pair.ResultToGuest();
            for (int i = 0; i < 3; i++) NativeInventorySync.ReadDelta(pair.Guest, id, result);
            Check(pair.Guest.Value.Items[0]!.Stack == 14, "replayed result changed count");
            pair.Guest.Value.Items[0]!.Stack = 13; pair.BaselineToHost();
            Check(pair.Host.Value.Items[0]!.Stack == 13, "normal client authority failed after receiving a host delta");
        });
        Test("remote Farmer transfer can reverse direction across several versioned round trips", () =>
        {
            var pair = new FarmerPair(Item(8)); var chest = new Chest(); var root = new NetRoot<Chest>(chest);
            for (int i = 0; i < 20; i++)
            {
                pair.Host.TickTree(); pair.Guest.TickTree();
                Check(Move(pair.Host.Value.Items, 0, chest.Items, 36, 3) == 3, "deposit failed"); pair.ResultToGuest();
                Check(pair.Guest.Value.Items[0]!.Stack == 5, "guest did not receive deposit");
                Check(Move(chest.Items, 0, pair.Host.Value.Items, 12, 3) == 3, "withdraw failed"); pair.ResultToGuest();
                Check(pair.Guest.Value.Items[0]!.Stack == 8 && NativeInventorySync.Fingerprint(pair.Host.Value) == NativeInventorySync.Fingerprint(pair.Guest.Value), "round-trip diverged");
            }
            GC.KeepAlive(root);
        });
        Test("inventory fingerprint includes quantity quality modData and preserve base", () =>
        {
            var item = Item(8); var pair = new FarmerPair(item); var values = new HashSet<string> { NativeInventorySync.Fingerprint(pair.Host.Value) };
            item.Stack++; values.Add(NativeInventorySync.Fingerprint(pair.Host.Value)); item.Quality = 2; values.Add(NativeInventorySync.Fingerprint(pair.Host.Value));
            item.modData["ValleyLedger.fixture"] = "one"; values.Add(NativeInventorySync.Fingerprint(pair.Host.Value));
            item.preserve.Value = SObject.PreserveType.Wine; item.preservedParentSheetIndex.Value = "900002"; values.Add(NativeInventorySync.Fingerprint(pair.Host.Value));
            Check(values.Count == 5, "fingerprint ignored a tested inventory attribute");
        });
        Test("inventory fingerprint distinguishes slot ordering empty slots and actual capacity", () =>
        {
            var pair = new FarmerPair(Item(8), null, Item(2, 1)); var f = pair.Host.Value; string initial = NativeInventorySync.Fingerprint(f);
            f.MaxItems = 72; string expanded = NativeInventorySync.Fingerprint(f);
            var item = f.Items[0]; f.Items[0] = null; f.Items[1] = item; string reordered = NativeInventorySync.Fingerprint(f);
            f.Items.Add(null); string extraNull = NativeInventorySync.Fingerprint(f);
            Check(new[] { initial, expanded, reordered, extraNull }.Distinct().Count() == 4, "fingerprint ignored layout or capacity");
        });
        Test("native Farmer delta respects a 72-slot inventory and preserves colored object attributes", () =>
        {
            var pair = new FarmerPair(); var host = pair.Host.Value; host.MaxItems = 72;
            for (int i = 0; i < 72; i++) host.Items.Add(null);
            host.Items[70] = new ColoredObject("900001", 5, Color.Blue) { Quality = 2 }; pair.ResultToGuest();
            Check(pair.Guest.Value.MaxItems == 72 && pair.Guest.Value.Items.Count == 72 && pair.Guest.Value.Items[70] is ColoredObject item && item.color.Value == Color.Blue && item.Stack == 5,
                "expanded/color fields lost");
        });
        Test("native serialization refuses wrong identities and invalid packet lengths before reading", () =>
        {
            var pair = new FarmerPair(Item(8)); string before = NativeInventorySync.Fingerprint(pair.Guest.Value); int refused = 0;
            foreach (var input in new[] { (player: 999L, bytes: new byte[] { 1 }), (player: id, bytes: Array.Empty<byte>()), (player: id, bytes: new byte[NativeInventorySync.MaximumDeltaBytes + 1]) })
            {
                try { NativeInventorySync.ReadDelta(pair.Guest, input.player, input.bytes); }
                catch (Exception ex) when (ex is InvalidOperationException or ArgumentException) { refused++; }
            }
            Check(refused == 3 && before == NativeInventorySync.Fingerprint(pair.Guest.Value), "wrong target or bad length reached native reader");
        });
        Test("native result receipt waits for normal interpolation instead of trusting packet arrival", () =>
        {
            var pair = new FarmerPair(Item(8)); pair.Guest.Clock.InterpolationTicks = 15;
            string before = NativeInventorySync.Fingerprint(pair.Guest.Value); pair.Host.Value.Items[0]!.Stack = 6;
            string after = NativeInventorySync.Fingerprint(pair.Host.Value); byte[] delta = NativeInventorySync.WriteDelta(pair.Host, id);
            var receipt = NativeInventorySync.BeginApply(pair.Guest, id, delta, before, after);
            Check(!receipt.IsComplete && pair.Guest.Value.Items[0]!.Stack == 8, "receipt completed before native interpolation");
            for (int i = 0; i < 30 && !receipt.IsComplete; i++) { pair.Guest.TickTree(); receipt.Poll(); }
            Check(receipt.IsComplete && pair.Guest.Value.Items[0]!.Stack == 6 && pair.Guest.Clock.InterpolationTicks == 15, "receipt never observed native result or changed interpolation settings");
        });
        Test("native receipt precondition rejects an unexpectedly changed backpack before reading", () =>
        {
            var pair = new FarmerPair(Item(8)); string before = NativeInventorySync.Fingerprint(pair.Guest.Value);
            pair.Host.Value.Items[0]!.Stack = 6; string after = NativeInventorySync.Fingerprint(pair.Host.Value);
            byte[] delta = NativeInventorySync.WriteDelta(pair.Host, id); pair.Guest.Value.Items[0]!.Stack = 9;
            bool refused = false; try { NativeInventorySync.BeginApply(pair.Guest, id, delta, before, after); } catch (InvalidOperationException) { refused = true; }
            Check(refused && pair.Guest.Value.Items[0]!.Stack == 9, "changed bag was overwritten");
        });
        Test("native result receipt cannot report completion for a different Farmer identity", () =>
        {
            var pair = new FarmerPair(Item(8)); string before = NativeInventorySync.Fingerprint(pair.Guest.Value); pair.Host.Value.Items[0]!.Stack = 6;
            var receipt = NativeInventorySync.BeginApply(pair.Guest, id, NativeInventorySync.WriteDelta(pair.Host, id), before, NativeInventorySync.Fingerprint(pair.Host.Value));
            pair.Guest.Value.UniqueMultiplayerID = 777; bool refused = false;
            try { receipt.Poll(); } catch (InvalidOperationException) { refused = true; }
            Check(refused, "cross-Farmer receipt accepted");
        });
        Test("native receipt rejects malformed expected fingerprints without touching inventory", () =>
        {
            var pair = new FarmerPair(Item(8)); string before = NativeInventorySync.Fingerprint(pair.Guest.Value); int refused = 0;
            foreach (string invalid in new[] { "", new string('z', 64), new string('a', 63) })
                try { NativeInventorySync.BeginApply(pair.Guest, id, new byte[] { 0 }, invalid, before); } catch (ArgumentException) { refused++; }
            Check(refused == 3 && before == NativeInventorySync.Fingerprint(pair.Guest.Value), "invalid fingerprint reached native parser");
        });
        Test("host real chest lease and batch can target a native remote Farmer inventory", () =>
        {
            var pair = new FarmerPair(); var item = Item(8, 2); item.modData["ValleyLedger.fixture"] = "original";
            var chest = new Chest(); chest.Items.Add(item); var root = new NetRoot<Chest>(chest);
            var container = new NativeChestContainer(chest, id, () => true, mutex => mutex.Update(Game1.getOnlineFarmers()));
            var batch = TransferBatch<Item>.Withdraw(new[] { new TransferCandidate<Item>(container, new Item[] { item }) }, pair.Host.Value.Items, () => pair.Host.Value.MaxItems, 5, GameStacks.Instance);
            for (int tick = 0; tick < 10 && !batch.IsFinished; tick++) batch.Tick(tick);
            Check(batch.Receipt?.Moved == 5 && item.Stack == 3 && !chest.GetMutex().IsLocked(), "native host batch failed or leaked its lock");
            pair.ResultToGuest(); Check(pair.Guest.Value.Items[0]!.Stack == 5 && pair.Guest.Value.Items[0]!.Quality == 2
                && pair.Guest.Value.Items[0]!.modData["ValleyLedger.fixture"] == "original", "batch result did not reach the real guest root"); GC.KeepAlive(root);
        });
        Test("native Farmer fingerprints remain consistent across several modData keys and serialization round trips", () =>
        {
            for (int seed = 0; seed < 20; seed++)
            {
                var item = Item(seed + 1, seed % 2 == 0 ? 4 : 2);
                foreach (int key in Enumerable.Range(0, 7).OrderBy(i => (i * 3 + seed) % 7)) item.modData["ValleyLedger.fixture/" + key] = "value:" + key;
                var pair = new FarmerPair(item, null);
                Check(NativeInventorySync.Fingerprint(pair.Host.Value) == NativeInventorySync.Fingerprint(pair.Guest.Value), "full packet produced a false fingerprint mismatch");
                pair.Guest.Value.Items[0]!.modData["ValleyLedger.fixture/new"] = "guest"; pair.BaselineToHost();
                Check(NativeInventorySync.Fingerprint(pair.Host.Value) == NativeInventorySync.Fingerprint(pair.Guest.Value), "guest delta produced a false fingerprint mismatch");
                pair.Host.Value.Items[0]!.modData["ValleyLedger.fixture/another"] = "host"; pair.ResultToGuest();
                Check(NativeInventorySync.Fingerprint(pair.Host.Value) == NativeInventorySync.Fingerprint(pair.Guest.Value), "host delta produced a false fingerprint mismatch");
            }
        });
        GuardChecks.Register(Test, Check);
        NativePeerProtocolChecks.Register(Test, Check);
        using FileStream dll = File.OpenRead(Path.Combine(game, "Stardew Valley.dll")); using SHA256 sha = SHA256.Create();
        var report = new { suite = "ValleyLedger.NativeSyncTests", evidenceScope = "Installed native Farmer/NetFarmerRoot and Chest serializers in memory with four test-only content/render/default initialization suppressions. No graphics, save file, Steam, SMAPI transport, disconnect or two-computer test.",
            suppressedFixtureMethods = new[] { "PlayerStatusList.AddSpriteDefinition", "Farmer.farmerInit", "Farmer.UpdateClothing", "AnimatedSprite.LoadTexture" },
            gameAssemblyVersion = FileVersionInfo.GetVersionInfo(dll.Name).FileVersion, gameAssemblySha256 = Convert.ToHexString(sha.ComputeHash(dll)).ToLowerInvariant(),
            total = checks.Count, failures, durationMilliseconds = timer.ElapsedMilliseconds, checks };
        Directory.CreateDirectory(Path.GetDirectoryName(reportPath)!); File.WriteAllText(reportPath, JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine($"{checks.Count - failures}/{checks.Count} native Farmer-root checks passed; no real transport or game process."); return failures == 0 ? 0 : 1;
    }
}
