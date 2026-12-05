using StardewValley;
using StardewValley.Objects;
namespace ValleyLedger.Storage;

internal sealed class StockGroup
{
    public string Token { get; set; } = Guid.NewGuid().ToString("N");
    public Item Sample { get; init; } = null!;
    public int Count { get; set; }
    public List<StockSource> Sources { get; } = new();
}
internal sealed record StockSource(Chest Chest, Item Item);
internal static class WorldStorage
{
    private static readonly HashSet<string> ChestIds = new(StringComparer.Ordinal) { "130", "232", "BigChest", "BigStoneChest" };
    public static bool Supported(Chest c) => c.GetType() == typeof(Chest) && c.playerChest.Value && !c.fridge.Value
        && ChestIds.Contains(c.ItemId) && string.IsNullOrEmpty(c.GlobalInventoryId)
        && c.SpecialChestType is Chest.SpecialChestTypes.None or Chest.SpecialChestTypes.BigChest;

    public static List<Chest> GetChests()
    {
        List<Chest> result = new();
        HashSet<object> seen = new(ReferenceEqualityComparer.Instance);
        Utility.ForEachLocation(location =>
        {
            foreach (var obj in location.Objects.Values)
                if (obj is Chest chest && Supported(chest) && seen.Add(chest.GetItemsForPlayer(Game1.MasterPlayer.UniqueMultiplayerID))) result.Add(chest);
            return true;
        }, includeInteriors: true, includeGenerated: false);
        return result;
    }
    public static List<StockGroup> Group(IEnumerable<Chest> chests)
    {
        List<StockGroup> groups = new();
        foreach (Chest chest in chests)
        foreach (Item? item in chest.GetItemsForPlayer(Game1.MasterPlayer.UniqueMultiplayerID))
        {
            if (item is null || item.Stack <= 0) continue;
            StockGroup? group = groups.FirstOrDefault(g => GameStacks.Instance.Compatible(g.Sample, item));
            if (group is null) { group = new() { Sample = item.getOne(), Count = item.Stack }; groups.Add(group); }
            else group.Count = (int)Math.Min(int.MaxValue, (long)group.Count + item.Stack);
            group.Sources.Add(new(chest, item));
        }
        return groups;
    }
}
