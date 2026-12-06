using ValleyLedger.Catalog;

internal static class CategoryChecks
{
    public static void Register(Action<string, Action> test, Action<bool, string> check)
    {
        test("official product resource mineral and farming categories stay distinct", () =>
        {
            foreach (int code in new[] { -26, -27 }) check(ItemCategories.For("(O)synthetic", code) == ItemCategories.Artisan, "artisan and syrup categories");
            check(ItemCategories.For("(O)388", -16) == ItemCategories.Resources && ItemCategories.For("(O)378", -15) == ItemCategories.Resources, "wood and ore");
            check(ItemCategories.For("(O)72", -2) == ItemCategories.Minerals && ItemCategories.For("(O)80", -12) == ItemCategories.Minerals, "gem and mineral");
            check(ItemCategories.For("(O)368", -19) == ItemCategories.Farming, "fertilizer misclassified as resources");
            check(ItemCategories.For("(O)767", -28) == ItemCategories.MonsterLoot, "monster loot");
        });
        test("books animals forage bait and trash retain independent topics", () =>
        {
            foreach (int code in new[] { -102, -103 }) check(ItemCategories.For("(O)book", code) == ItemCategories.Books, "skill book misclassified as accessory");
            foreach (int code in new[] { -5, -6, -18 }) check(ItemCategories.For("(O)animal", code) == ItemCategories.Animal, "animal product");
            check(ItemCategories.For("(O)16", -81) == ItemCategories.Forage, "forage");
            check(ItemCategories.For("(O)685", -21) == ItemCategories.Fishing && ItemCategories.For("(O)686", -22) == ItemCategories.Fishing, "bait/tackle");
            check(ItemCategories.For("(O)168", -20, "Fish") == ItemCategories.Trash, "trash categorized as fish by type");
        });
        test("category zero vanilla cases and shop groups are reviewed by identity", () =>
        {
            check(ItemCategories.For("(O)535", 0, "Basic") == ItemCategories.Minerals, "geode");
            check(ItemCategories.For("(O)430", -17, "Basic") == ItemCategories.Animal, "truffle");
            check(ItemCategories.For("(O)417", -17, "Basic") == ItemCategories.Crops, "sweet gem berry");
            check(ItemCategories.For("(O)820", 0, "Basic") == ItemCategories.Artifacts, "island fossil");
            check(ItemCategories.For("(O)79", 0, "asdf") == ItemCategories.Books, "secret note");
            check(ItemCategories.For("(O)synthetic", 0, "Arch") == ItemCategories.Artifacts, "artifact type");
            check(ItemCategories.For("(O)synthetic", 0, "Quest") == ItemCategories.Special, "quest item is not necessarily a museum collectible");
            check(ItemCategories.For("(O)mod.Geode", 0, "Basic") == ItemCategories.Other, "unknown custom item inferred from name");
        });
        test("registry types take priority and unrecognized metadata is retained", () =>
        {
            check(ItemCategories.For("(BC)12", -8) == ItemCategories.Machines, "big craftable priority");
            check(ItemCategories.For("(W)4", 0) == ItemCategories.Weapons && ItemCategories.For("(T)Axe", 0) == ItemCategories.Tools, "tool/weapon split");
            check(ItemCategories.For("(TR)FrogEgg", -101) == ItemCategories.Accessories, "trinket");
            check(ItemCategories.For("(M)Mannequin", 0) == ItemCategories.Furniture, "mannequin");
            foreach (int category in new[] { int.MinValue, -1, 0, int.MaxValue })
                check(ItemCategories.For("(CUSTOM)new", category) == ItemCategories.Other, "unknown dropped");
            check(ItemCategories.Names.Distinct().Count() == ItemCategories.Names.Length, "duplicate category labels");
        });
    }
}
