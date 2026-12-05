using System.Text;
using Netcode;
using StardewValley;
using StardewValley.Network;
using ValleyLedger.Storage;

internal sealed class FarmerPair
{
    public NetFarmerRoot Host { get; }
    public NetFarmerRoot Guest { get; }
    public FarmerPair(params Item?[] items)
    {
        Farmer farmer = new() { UniqueMultiplayerID = HeadlessFarmerFixture.Guest };
        foreach (Item? item in items) farmer.Items.Add(item);
        Host = new NetFarmerRoot(farmer);
        using MemoryStream stream = new();
        using (BinaryWriter writer = new(stream, Encoding.UTF8, leaveOpen: true)) Host.CreateConnectionPacket(writer, HeadlessFarmerFixture.Guest);
        stream.Position = 0;
        Guest = new NetFarmerRoot();
        using (BinaryReader reader = new(stream, Encoding.UTF8, leaveOpen: true)) Guest.ReadConnectionPacket(reader);
        Host.Clock.InterpolationTicks = 0; Guest.Clock.InterpolationTicks = 0;
        Host.MarkClean(); Guest.MarkClean();
    }
    public void BaselineToHost()
    { NativeInventorySync.ReadDelta(Host, HeadlessFarmerFixture.Guest, NativeInventorySync.WriteDelta(Guest, HeadlessFarmerFixture.Guest)); Host.TickTree(); }
    public byte[] ResultToGuest()
    {
        byte[] bytes = NativeInventorySync.WriteDelta(Host, HeadlessFarmerFixture.Guest);
        NativeInventorySync.ReadDelta(Guest, HeadlessFarmerFixture.Guest, bytes); Guest.TickTree(); return bytes;
    }
}
