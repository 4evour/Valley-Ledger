using System.Reflection;
using System.Runtime.Serialization;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Netcode;
using StardewValley;
using StardewValley.BellsAndWhistles;
using StardewValley.GameData.Objects;
using StardewValley.ItemTypeDefinitions;
using StardewValley.Network;

/// <summary>
/// Actual Farmer/NetFarmerRoot constructors and native serializers with four explicitly
/// suppressed initialization/render callbacks. NOT a running game or complete gameplay fixture.
/// No inventory, serialization, NetField, delta, or transfer method is patched.
/// </summary>
internal sealed class HeadlessFarmerFixture : IDisposable
{
    private readonly Harmony patches = new("ValleyLedger.NativeSyncTests.HeadlessFixture");
    public static readonly long Guest = 42;
    public HeadlessFarmerFixture()
    {
        Game1.game1 = (Game1)FormatterServices.GetUninitializedObject(typeof(Game1));
        Game1.otherFarmers = new NetRootDictionary<long, Farmer>();
        Game1.netWorldState = new NetRoot<NetWorldState>(new NetWorldState());
        Game1.objectData = new Dictionary<string, ObjectData>
        {
            ["900001"] = new() { Name = "Synthetic A", DisplayName = "Synthetic A", Description = "Original synthetic fixture", Type = "Basic", Category = -15, Price = 50, SpriteIndex = 0 },
            ["900002"] = new() { Name = "Synthetic B", DisplayName = "Synthetic B", Description = "Original synthetic fixture", Type = "Basic", Category = -15, Price = 10, SpriteIndex = 0 }
        };
        ItemRegistry.AddTypeDefinition(new ObjectDataDefinition());
        HarmonyMethod skip = new(typeof(HeadlessFarmerFixture).GetMethod(nameof(SkipInitialization), BindingFlags.Static | BindingFlags.NonPublic)!);
        patches.Patch(AccessTools.Method(typeof(PlayerStatusList), "AddSpriteDefinition"), prefix: skip);
        patches.Patch(AccessTools.Method(typeof(Farmer), "farmerInit"), prefix: skip);
        patches.Patch(AccessTools.Method(typeof(Farmer), "UpdateClothing"), prefix: skip);
        patches.Patch(AccessTools.Method(typeof(AnimatedSprite), "LoadTexture", new[] { typeof(string), typeof(bool) }), prefix: skip);
        SetPlayer(new Farmer { UniqueMultiplayerID = 1 });
    }
    private static bool SkipInitialization() => false;
    public static void SetPlayer(Farmer farmer) => typeof(Game1).GetField("_player", BindingFlags.Static | BindingFlags.NonPublic)!.SetValue(null, farmer);
    public static StardewValley.Object Item(int count, int quality = 0, string id = "900001") => new(id, count, quality: quality);
    public void Dispose() => patches.UnpatchAll(patches.Id);
}
