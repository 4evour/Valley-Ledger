using StardewValley;
using StardewValley.Network;
using StardewValley.Objects;
using ValleyLedger.Core;

namespace ValleyLedger.Storage;

/// <summary>A view of the original chest inventory. No staging chest, item creation, or save-data hook.</summary>
internal sealed class NativeChestContainer : ITransferContainer<Item>
{
    private readonly Chest chest;
    private readonly Func<bool> available;
    private readonly Action<NetMutex>? poll;
    private readonly long playerId;
    public object Key => chest;
    public bool IsAvailable => available();
    public IList<Item?> Items => chest.GetItemsForPlayer(playerId);
    public int Capacity => chest.GetActualCapacity();
    public NativeChestContainer(Chest chest, long playerId, Func<bool> available, Action<NetMutex>? poll)
    { this.chest = chest; this.playerId = playerId; this.available = available; this.poll = poll; }

    public void RequestLease(Action<IInventoryLease> acquired, Action failed)
    {
        NetMutex mutex = chest.GetMutex();
        // Do not borrow/release a lock already held by this farmer through another menu/mod.
        if (!IsAvailable || mutex.IsLocked()) { failed(); return; }
        ChestLease lease = new(mutex, available);
        mutex.RequestLock(() => acquired(lease), failed);
        // On the host the request can be polled immediately. Remote ownership must not be
        // judged using only farmers standing in the chest's map during this synchronous move.
        poll?.Invoke(mutex);
    }
    private sealed class ChestLease : IInventoryLease
    {
        private readonly NetMutex mutex;
        private readonly Func<bool> available;
        private readonly long ownerId;
        private bool disposed;
        public ChestLease(NetMutex mutex, Func<bool> available) { this.mutex = mutex; this.available = available; ownerId = Game1.player.UniqueMultiplayerID; }
        public bool IsHeld => !disposed && available() && Game1.player is not null && Game1.player.UniqueMultiplayerID == ownerId && mutex.IsLockHeld();
        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            if (Game1.player is not null && Game1.player.UniqueMultiplayerID == ownerId && mutex.IsLockHeld()) mutex.ReleaseLock();
        }
    }
}
