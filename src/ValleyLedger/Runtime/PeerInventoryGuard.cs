using System.Reflection;
using HarmonyLib;
using StardewValley;

namespace ValleyLedger.Runtime;

/// <summary>
/// A narrow vanilla guard for an outstanding host-authoritative inventory commit. Does not
/// claim to sandbox arbitrary mods writing directly to Items or Item.Stack. Never releases on
/// a mere timeout/closed menu. The coordinator must keep its menu modal until confirmation.
/// </summary>
internal static class PeerInventoryGuard
{
    private static Farmer? farmer;
    private static object? token;
    public static bool Installed { get; private set; }
    public static bool IsFrozen(Farmer? target) => target is not null && ReferenceEquals(farmer, target) && token is not null;
    public static IDisposable Freeze(Farmer target)
    {
        if (!Installed) throw new InvalidOperationException("Native peer guards are not installed.");
        if (token is not null) throw new InvalidOperationException("An inventory commit is already guarded.");
        farmer = target; object owner = new(); token = owner; return new Lease(owner);
    }
    public static void Install(Harmony harmony)
    {
        if (Installed) return;
        HarmonyMethod Method(string name) => new(typeof(PeerInventoryGuard).GetMethod(name, BindingFlags.Static | BindingFlags.NonPublic)!);
        harmony.Patch(AccessTools.Method(typeof(Multiplayer), nameof(Multiplayer.broadcastFarmerDeltas)), prefix: Method(nameof(BeforeFarmerBroadcast)));
        harmony.Patch(AccessTools.Method(typeof(Multiplayer), nameof(Multiplayer.Disconnect)), postfix: Method(nameof(AfterDisconnect)));
        foreach (MethodInfo method in typeof(Farmer).GetMethods(BindingFlags.Instance | BindingFlags.Public))
        {
            if (method.Name == "addItemToInventory" && method.ReturnType == typeof(Item)) harmony.Patch(method, prefix: Method(nameof(BeforeAddItem)));
            if (method.Name is "addItemToInventoryBool" or "couldInventoryAcceptThisItem" && method.ReturnType == typeof(bool)) harmony.Patch(method, prefix: Method(nameof(BeforeAcceptItem)));
        }
        Installed = true;
    }
    private static bool BeforeFarmerBroadcast() => !IsFrozen(Game1.player);
    private static bool BeforeAddItem(Farmer __instance, Item? item, ref Item? __result)
    {
        if (!IsFrozen(__instance)) return true;
        __result = item; return false;
    }
    private static bool BeforeAcceptItem(Farmer __instance, ref bool __result)
    {
        if (!IsFrozen(__instance)) return true;
        __result = false; return false;
    }
    private static void AfterDisconnect()
    {
        // Disconnect force-broadcasts a reassigned (full) Farmer. Keep the guard through that
        // call so stale client inventory cannot overwrite a committed host mirror on exit.
        if (Game1.client is null) { token = null; farmer = null; }
    }
    private sealed class Lease : IDisposable
    {
        private readonly object owner;
        public Lease(object owner) => this.owner = owner;
        public void Dispose()
        {
            if (!ReferenceEquals(token, owner)) return;
            token = null; farmer = null;
        }
    }
}
