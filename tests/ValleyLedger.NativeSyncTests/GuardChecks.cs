using HarmonyLib;
using StardewValley;
using ValleyLedger.Runtime;
using ValleyLedger.Storage;

internal static class GuardChecks
{
    public static void Register(Action<string, Action> test, Action<bool, string> check)
    {
        var harmony = new Harmony("ValleyLedger.NativeSyncTests.Guard");
        PeerInventoryGuard.Install(harmony);
        // The process exits after this suite. Do not remove guard patches mid-suite while
        // Installed remains true; four separate fixture-only patches are disposed separately.
        test("peer guard prevents every vanilla add overload and both capacity prechecks", () =>
        {
            var pair = new FarmerPair(null, null); var target = pair.Guest.Value; var item = HeadlessFarmerFixture.Item(8);
            using (PeerInventoryGuard.Freeze(target))
            {
                check(ReferenceEquals(target.addItemToInventory(item), item), "single-argument add ran");
                check(ReferenceEquals(target.addItemToInventory(item, new List<Item>()), item), "affected-list add ran");
                check(ReferenceEquals(target.addItemToInventory(item, 0), item), "slot add ran");
                check(!target.addItemToInventoryBool(item), "boolean add accepted pickup");
                check(!target.couldInventoryAcceptThisItem(item) && !target.couldInventoryAcceptThisItem(item.QualifiedItemId, 8), "capacity precheck allowed pickup");
                check(item.Stack == 8 && target.Items.All(i => i is null), "guard consumed or inserted an item");
            }
            check(target.couldInventoryAcceptThisItem(item), "capacity precheck did not recover after release");
        });
        test("peer guard is identity-scoped and does not block an unrelated Farmer", () =>
        {
            var pair = new FarmerPair((Item?)null); var other = new FarmerPair((Item?)null).Guest.Value; var item = HeadlessFarmerFixture.Item(1);
            using var lease = PeerInventoryGuard.Freeze(pair.Guest.Value);
            check(PeerInventoryGuard.IsFrozen(pair.Guest.Value) && !PeerInventoryGuard.IsFrozen(other) && other.couldInventoryAcceptThisItem(item), "guard leaked to other Farmer");
        });
        test("peer guard rejects nested acquisition without losing the original owner", () =>
        {
            var pair = new FarmerPair((Item?)null); using var lease = PeerInventoryGuard.Freeze(pair.Guest.Value); bool refused = false;
            try { PeerInventoryGuard.Freeze(pair.Guest.Value); } catch (InvalidOperationException) { refused = true; }
            check(refused && PeerInventoryGuard.IsFrozen(pair.Guest.Value), "nested acquisition replaced the owner");
        });
        test("peer guard lease disposal is idempotent and an old lease cannot release a new operation", () =>
        {
            var pair = new FarmerPair((Item?)null); var first = PeerInventoryGuard.Freeze(pair.Guest.Value); first.Dispose(); first.Dispose();
            using var second = PeerInventoryGuard.Freeze(pair.Guest.Value); first.Dispose();
            check(PeerInventoryGuard.IsFrozen(pair.Guest.Value), "old lease released a new commit guard");
        });
        test("peer guard suppresses a native full-Farmer exit broadcast without clearing dirty state", () =>
        {
            var pair = new FarmerPair(HeadlessFarmerFixture.Item(8)); var previous = Game1.player; var previousHost = Game1.serverHost;
            var multiplayer = new RecordingMultiplayer(); HeadlessFarmerFixture.SetPlayer(pair.Guest.Value); Game1.serverHost = pair.Guest;
            try
            {
                using (PeerInventoryGuard.Freeze(pair.Guest.Value))
                {
                    multiplayer.sendFarmhand(); multiplayer.broadcastFarmerDeltas();
                    check(pair.Guest.Dirty && multiplayer.FarmerPackets == 0, "stale full Farmer was serialized while guarded");
                }
                multiplayer.broadcastFarmerDeltas();
                check(!pair.Guest.Dirty && multiplayer.FarmerPackets == 1, "normal native serialization did not resume after a confirmed release");
            }
            finally { Game1.serverHost = previousHost; HeadlessFarmerFixture.SetPlayer(previous); }
        });
        test("peer guard permits authenticated native result reading but waits for the separate receipt", () =>
        {
            var pair = new FarmerPair(HeadlessFarmerFixture.Item(8)); var target = pair.Guest.Value; pair.Guest.Clock.InterpolationTicks = 15;
            string before = NativeInventorySync.Fingerprint(target); pair.Host.Value.Items[0]!.Stack = 6;
            using var lease = PeerInventoryGuard.Freeze(target);
            var receipt = NativeInventorySync.BeginApply(pair.Guest, HeadlessFarmerFixture.Guest, NativeInventorySync.WriteDelta(pair.Host, HeadlessFarmerFixture.Guest), before, NativeInventorySync.Fingerprint(pair.Host.Value));
            check(!receipt.IsComplete && PeerInventoryGuard.IsFrozen(target), "reading prematurely completed/released a guarded operation");
            for (int i = 0; i < 30 && !receipt.IsComplete; i++) { pair.Guest.TickTree(); receipt.Poll(); }
            check(receipt.IsComplete && target.Items[0]!.Stack == 6 && PeerInventoryGuard.IsFrozen(target), "receipt bypassed native update or released someone else's lease");
        });
    }
    private sealed class RecordingMultiplayer : Multiplayer
    {
        public int FarmerPackets { get; private set; }
        protected override void broadcastFarmerDelta(Farmer farmer, byte[] delta) => FarmerPackets++;
        protected override void broadcastTeamDelta(byte[] delta) { }
    }
}
