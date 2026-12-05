using Netcode;
using StardewValley;
using ValleyLedger.Core;

namespace ValleyLedger.Storage;

/// <summary>Same native backend is used by the SMAPI coordinator and installed-assembly tests.</summary>
internal static class NativePeerTransfer
{
    public static PeerTransferExecution Execute(NetRoot<Farmer> root, PeerTransferMessage request,
        TransferBatch<Item> batch, long now)
    {
        Farmer player = root.Value;
        if (NativeInventorySync.Fingerprint(player) != request.Before) throw new InvalidOperationException("Peer baseline changed before execution.");
        // Host mutex polling is synchronous. Do not retain asynchronous callbacks across a commit.
        batch.Tick(now, int.MaxValue);
        if (!batch.IsFinished) batch.Cancel();
        TransferReceipt receipt = batch.Receipt!;
        if (receipt.End == TransferEnd.Faulted) throw new InvalidOperationException("Native transfer fault; do not replay.", receipt.Error);
        string after = NativeInventorySync.Fingerprint(player);
        if (receipt.Moved == 0 && after == request.Before) return new(after, Array.Empty<byte>(), 0, receipt.End.ToString());
        byte[] delta = NativeInventorySync.WriteDelta(root, player.UniqueMultiplayerID);
        return new(after, delta, receipt.Moved, receipt.End.ToString());
    }
}
