using StardewValley;
using ValleyLedger.Core;
namespace ValleyLedger.Storage;

internal sealed class GameStacks : IStacks<Item>
{
    public static readonly GameStacks Instance = new();
    public int Count(Item item) => item.Stack;
    public int Limit(Item item) => item.maximumStackSize();
    public void SetCount(Item item, int count) => item.Stack = count;
    public Item SplitCopy(Item item, int count) { Item copy = item.getOne(); copy.Stack = count; return copy; }
    public bool Compatible(Item a, Item b) => a.QualifiedItemId == b.QualifiedItemId && a.Quality == b.Quality
        && a.canStackWith(b) && b.canStackWith(a)
        && a.modData.Count() == b.modData.Count()
        && a.modData.Pairs.All(pair => b.modData.TryGetValue(pair.Key, out string? value) && value == pair.Value);
}
