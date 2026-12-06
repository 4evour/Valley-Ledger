using StardewModdingAPI;
using StardewValley;
using StardewValley.ItemTypeDefinitions;

namespace ValleyLedger.Catalog;

internal sealed class LedgerItem
{
    private Item? icon;
    private bool triedIcon;
    public string Key { get; init; } = "";
    public string ItemId { get; init; } = "";
    public string Name { get; init; } = "";
    public string InternalName { get; init; } = "";
    public string Description { get; init; } = "";
    public string Category { get; init; } = ItemCategories.Other;
    public int Quality { get; init; }
    public int Count { get; init; }
    public Item? Icon
    {
        get
        {
            if (triedIcon || icon is not null) return icon;
            triedIcon = true;
            try { icon = ItemRegistry.Create(ItemId, 1, Quality, allowNull: true); }
            catch { return null; }
            return icon;
        }
        init => icon = value;
    }
    public bool Matches(string text) => Name.Contains(text, StringComparison.CurrentCultureIgnoreCase)
        || InternalName.Contains(text, StringComparison.OrdinalIgnoreCase)
        || ItemId.Contains(text, StringComparison.OrdinalIgnoreCase);
}

internal sealed class ItemCatalog
{
    private readonly IMonitor monitor;
    public IReadOnlyList<LedgerItem> Items { get; private set; } = Array.Empty<LedgerItem>();
    public int Errors { get; private set; }
    public ItemCatalog(IMonitor monitor) => this.monitor = monitor;
    public void Clear() { Items = Array.Empty<LedgerItem>(); Errors = 0; }
    public void Load(Func<string, string?>? encyclopediaName = null)
    {
        List<LedgerItem> items = new(); HashSet<string> seen = new(StringComparer.Ordinal); Errors = 0;
        foreach (IItemDataDefinition type in ItemRegistry.ItemTypes)
        {
            string[] ids;
            try { ids = type.GetAllIds().ToArray(); }
            catch (Exception ex) { Errors++; monitor.Log($"Catalog type {type.Identifier}: {ex.Message}", LogLevel.Warn); continue; }
            foreach (string id in ids)
            {
                try
                {
                    ParsedItemData? data = type.GetData(id);
                    if (data is null || data.IsErrorItem || !seen.Add(data.QualifiedItemId)) continue;
                    items.Add(new LedgerItem { Key = data.QualifiedItemId, ItemId = data.QualifiedItemId,
                        Name = data.QualifiedItemId is "(O)DriedFruit" or "(O)DriedMushrooms" or "(O)SpecificBait"
                            ? encyclopediaName?.Invoke(data.QualifiedItemId) ?? data.DisplayName : data.DisplayName, InternalName = data.InternalName, Description = data.Description,
                        Category = ItemCategories.For(data.QualifiedItemId, data.Category, data.ObjectType) });
                }
                catch (Exception ex) { Errors++; monitor.Log($"Catalog {type.Identifier}{id}: {ex.Message}", LogLevel.Trace); }
            }
        }
        Items = items.OrderBy(x => x.Name, StringComparer.CurrentCulture).ThenBy(x => x.ItemId, StringComparer.Ordinal).ToArray();
        if (Errors > 0) monitor.Log($"Catalog loaded {Items.Count} items; {Errors} definitions failed (see trace).", LogLevel.Warn);
    }
}
