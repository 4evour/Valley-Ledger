using System.Security.Cryptography;
using System.Text;
using Netcode;
using StardewValley;

namespace ValleyLedger.Storage;

/// <summary>
/// Serialization of actual native Farmer roots, not display IDs. This is a building block,
/// not a transaction protocol: callers must fence sessions, stop competing inventory writes,
/// authenticate the sender and retain an uncertain operation until its outcome is known.
/// No disk, inventory creation, hidden container, or save hook is used here.
/// </summary>
internal static class NativeInventorySync
{
    public const int MaximumDeltaBytes = 4 * 1024 * 1024;
    /// <summary>
    /// Fingerprint the inventory state that vanilla actually synchronizes. Do not hash the save
    /// serializer XML here: it also contains local-only fields such as Tool.swingTicker and
    /// Object.scale, which legitimately differ between the client's inventory and the host's mirror.
    /// </summary>
    public static string Fingerprint(Farmer farmer)
    {
        using MemoryStream stream = new();
        using (BinaryWriter writer = new(stream, Encoding.UTF8, leaveOpen: true))
        {
            writer.Write("ValleyLedger.Inventory.Network.v1");
            writer.Write(farmer.MaxItems);
            writer.Write(farmer.Items.Count);
            foreach (Item? item in farmer.Items)
            {
                writer.Write(item is not null);
                if (item is null) continue;
                writer.Write(item.GetType().AssemblyQualifiedName ?? item.GetType().FullName ?? "");
                item.NetFields.WriteFull(writer);
            }
        }
        using SHA256 hash = SHA256.Create();
        return Convert.ToHexString(hash.ComputeHash(stream.ToArray())).ToLowerInvariant();
    }
    /// <summary>Like the game's native Write: consumes dirty fields. Do not call merely to preview a packet.</summary>
    public static byte[] WriteDelta(NetRoot<Farmer> root, long expectedPlayer)
    {
        ValidateTarget(root, expectedPlayer);
        using MemoryStream stream = new();
        using (BinaryWriter writer = new(stream, Encoding.UTF8, leaveOpen: true)) root.Write(writer);
        return stream.ToArray();
    }
    /// <summary>
    /// Only accept an authenticated host's complete, checksummed packet. Native Read is not a
    /// transactional parser: malformed input may already have modified fields when it throws.
    /// Wrong targets and empty/oversized packets are rejected before invoking it.
    /// </summary>
    public static void ReadDelta(NetRoot<Farmer> root, long expectedPlayer, byte[] bytes)
    {
        ValidateTarget(root, expectedPlayer);
        if (bytes is null || bytes.Length is < 1 or > MaximumDeltaBytes) throw new ArgumentException("Invalid native delta length.", nameof(bytes));
        Farmer original = root.Value;
        using MemoryStream stream = new(bytes, writable: false);
        using BinaryReader reader = new(stream, Encoding.UTF8, leaveOpen: false);
        root.Read(reader);
        if (stream.Position != stream.Length) throw new InvalidDataException("Trailing native delta bytes.");
        if (!ReferenceEquals(root.Value, original)) throw new InvalidDataException("Unexpected full Farmer replacement; stop and resynchronize.");
    }
    /// <summary>Reading only schedules native fields. Release no inventory guard until this receipt completes.</summary>
    public static NativeInventoryReceipt BeginApply(NetRoot<Farmer> root, long expectedPlayer, byte[] bytes, string before, string after)
    {
        if (!ValidFingerprint(before) || !ValidFingerprint(after)) throw new ArgumentException("Invalid inventory fingerprint.");
        ValidateTarget(root, expectedPlayer);
        string current = Fingerprint(root.Value);
        if (current != before && current != after) throw new InvalidOperationException("Inventory changed before native result application.");
        NativeInventoryReceipt receipt = new(root, expectedPlayer, after);
        ReadDelta(root, expectedPlayer, bytes);
        receipt.Poll(); return receipt;
    }
    private static bool ValidFingerprint(string value) => value is not null && value.Length == 64 && value.All(Uri.IsHexDigit);
    private static void ValidateTarget(NetRoot<Farmer> root, long expectedPlayer)
    {
        if (root?.Value is null || expectedPlayer == 0 || root.Value.UniqueMultiplayerID != expectedPlayer)
            throw new InvalidOperationException("Native Farmer root identity mismatch.");
    }
}

/// <summary>
/// Wait for the game's normal root updates/interpolation, not an arbitrary delay or packet arrival.
/// This does not retry Read or Tick the native root. A timeout must NOT silently release the caller's guard.
/// </summary>
internal sealed class NativeInventoryReceipt
{
    private readonly NetRoot<Farmer> root;
    private readonly Farmer original;
    private readonly long player;
    private readonly string expected;
    public bool IsComplete { get; private set; }
    internal NativeInventoryReceipt(NetRoot<Farmer> root, long player, string expected)
    { this.root = root; original = root.Value; this.player = player; this.expected = expected; }
    public bool Poll()
    {
        if (!ReferenceEquals(root.Value, original) || root.Value.UniqueMultiplayerID != player)
            throw new InvalidOperationException("Native Farmer identity changed while awaiting inventory confirmation.");
        if (!IsComplete) IsComplete = NativeInventorySync.Fingerprint(root.Value) == expected;
        return IsComplete;
    }
}
