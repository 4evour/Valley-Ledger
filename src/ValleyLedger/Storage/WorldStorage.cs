using StardewValley;
using StardewValley.Objects;
using Microsoft.Xna.Framework;
using ValleyLedger.Core;
namespace ValleyLedger.Storage;

internal sealed class StockGroup
{
    public string Token { get; set; } = Guid.NewGuid().ToString("N");
    public Item Sample { get; init; } = null!;
    public int Count { get; set; }
    public List<StockSource> Sources { get; } = new();
}
internal sealed record StockSource(Chest Chest, Item Item);
internal sealed record WorldChest(Chest Chest, GameLocation Location);
internal static class WorldStorage
{
    private static readonly HashSet<string> ChestIds = new(StringComparer.Ordinal) { "130", "232", "BigChest", "BigStoneChest" };
    private static readonly (int R, int G, int B, string Name)[] Palette =
    {
        (85, 85, 255, "蓝色"), (119, 191, 255, "天蓝"), (0, 170, 170, "青色"), (0, 234, 175, "蓝绿"),
        (0, 170, 0, "绿色"), (159, 236, 0, "黄绿"), (255, 234, 18, "黄色"), (255, 167, 18, "橙色"),
        (255, 105, 18, "橙红"), (255, 0, 0, "红色"), (135, 0, 35, "深红"), (255, 173, 199, "粉色"),
        (255, 117, 195, "玫红"), (172, 0, 198, "紫红"), (143, 0, 255, "紫色"), (89, 11, 142, "深紫"),
        (64, 64, 64, "炭灰"), (100, 100, 100, "灰色"), (200, 200, 200, "浅灰"), (254, 254, 254, "白色")
    };
    public static bool Supported(Chest c) => c.GetType() == typeof(Chest) && c.playerChest.Value && !c.fridge.Value
        && ChestIds.Contains(c.ItemId) && string.IsNullOrEmpty(c.GlobalInventoryId)
        && c.SpecialChestType is Chest.SpecialChestTypes.None or Chest.SpecialChestTypes.BigChest;

    public static List<WorldChest> GetChestEntries()
    {
        List<WorldChest> result = new();
        HashSet<object> seen = new(ReferenceEqualityComparer.Instance);
        Utility.ForEachLocation(location =>
        {
            foreach (var obj in location.Objects.Values)
                if (obj is Chest chest && Supported(chest) && seen.Add(chest.GetItemsForPlayer(Game1.MasterPlayer.UniqueMultiplayerID)))
                    result.Add(new WorldChest(chest, location));
            return true;
        }, includeInteriors: true, includeGenerated: false);
        return result;
    }
    public static List<Chest> GetChests() => GetChestEntries().Select(entry => entry.Chest).ToList();
    public static string Kind(Chest chest) => chest.ItemId switch
    {
        "130" => "木箱", "232" => "石箱", "BigChest" => "大木箱", "BigStoneChest" => "大石箱", _ => "箱子"
    };
    public static string ColorName(Chest chest)
    {
        // Chest.playerChoiceColor defaults to black; black and fully transparent are the
        // native/uncoloured state rather than one of the twenty dye choices.
        Color color = chest.playerChoiceColor.Value;
        if (color.A == 0 || color.R == 0 && color.G == 0 && color.B == 0) return "";
        foreach (var option in Palette)
            if (Math.Abs(color.R - option.R) <= 3 && Math.Abs(color.G - option.G) <= 3 && Math.Abs(color.B - option.B) <= 3)
                return option.Name;
        return "染色";
    }
    public static string Descriptor(Chest chest) => BoxNaming.Descriptor(Kind(chest), ColorName(chest));
    public static string LocationName(GameLocation location)
        => string.IsNullOrWhiteSpace(location.DisplayName) ? location.Name : location.DisplayName;
    public static string Label(WorldChest entry) => BoxNaming.Label(LocationName(entry.Location), Kind(entry.Chest), ColorName(entry.Chest));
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
