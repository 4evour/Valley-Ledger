namespace ValleyLedger.Catalog;

/// <summary>Player-facing topics mapped from vanilla item types and category constants.
/// Category 0 needs explicit vanilla identities; it is not evidence of a missing item.</summary>
internal static class ItemCategories
{
    public const string Crops = "作物与花卉", Seeds = "种子与树苗", Forage = "采集品", Animal = "动物产物";
    public const string Fish = "鱼类与水产", Artisan = "工艺制品", Food = "料理与食材", Resources = "资源";
    public const string MonsterLoot = "怪物战利品", Minerals = "矿物与晶球", Artifacts = "古物与化石";
    public const string Farming = "肥料与农用品", Fishing = "鱼饵与渔具", Machines = "机器与设施", Supplies = "打造与消耗品";
    public const string Tools = "工具", Weapons = "武器", Accessories = "戒指与饰品", Clothing = "服装与鞋帽";
    public const string Furniture = "家具与装饰", Books = "书籍与笔记", Special = "特殊物品", Trash = "垃圾";
    public const string Environment = "环境物件", Other = "其他物品";
    public static readonly string[] Names = { "全部物品", Crops, Seeds, Forage, Animal, Fish, Artisan, Food,
        Resources, MonsterLoot, Minerals, Artifacts, Farming, Fishing, Machines, Supplies, Tools, Weapons,
        Accessories, Clothing, Furniture, Books, Special, Trash, Environment, Other };

    public static string For(string itemId, int category, string? objectType = null)
    {
        string type = itemId.Split(')')[0];
        switch (type)
        {
            case "(W": return Weapons;
            case "(T": return Tools;
            case "(R": case "(TR": return Accessories;
            case "(H": case "(S": case "(P": case "(B": return Clothing;
            case "(F": case "(FL": case "(WP": case "(M": return Furniture;
            case "(BC": return Machines;
        }
        // Only vanilla object IDs get these reviewed exceptions; mod IDs retain their own metadata.
        if (type == "(O")
        {
            string? known = itemId switch
            {
                "(O)417" => Crops, // Sweet gem berry: the game's -17 is a shop-selling group.
                "(O)430" or "(O)803" => Animal, // Truffle and legacy iridium milk definition.
                "(O)92" or "(O)852" => Resources, // Sap and dragon tooth.
                "(O)535" or "(O)536" or "(O)537" or "(O)749" or "(O)791" => Minerals,
                "(O)275" or "(O)820" or "(O)821" or "(O)822" or "(O)823" or "(O)824"
                    or "(O)825" or "(O)826" or "(O)827" or "(O)828" => Artifacts,
                "(O)178" or "(O)297" or "(O)BlueGrassStarter" or "(O)GoldenAnimalCracker"
                    or "(O)913" or "(O)915" => Farming,
                "(O)245" or "(O)246" or "(O)247" or "(O)349" or "(O)351" or "(O)395"
                    or "(O)403" or "(O)419" or "(O)423" or "(O)874" or "(O)917" => Food,
                "(O)710" => Fishing,
                "(O)79" or "(O)102" or "(O)842" => Books,
                "(O)449" or "(O)590" or "(O)SeedSpot" => Environment,
                "(O)461" or "(O)463" or "(O)464" => Furniture,
                "(O)30" or "(O)166" or "(O)277" or "(O)373" or "(O)413" or "(O)434" or "(O)437"
                    or "(O)439" or "(O)458" or "(O)460" or "(O)680" or "(O)797" or "(O)808" or "(O)809"
                    or "(O)73" or "(O)857" or "(O)858" or "(O)896" or "(O)911" or "(O)930"
                    or "(O)FarAwayStone" or "(O)CalicoEgg" or "(O)MysteryBox" or "(O)TroutDerbyTag"
                    or "(O)StardropTea" or "(O)PrizeTicket" or "(O)GoldCoin" or "(O)GoldenMysteryBox" or "(O)PetLicense" => Special,
                "(O)441" or "(O)872" or "(O)ButterflyPowder" => Supplies,
                _ => null
            };
            if (known is not null) return known;
        }
        return category switch
        {
            -75 or -79 or -80 => Crops,
            -74 => Seeds,
            -81 => Forage,
            -5 or -6 or -18 => Animal,
            -4 or -23 => Fish,
            -26 or -27 => Artisan,
            -7 or -14 or -25 => Food,
            -15 or -16 => Resources,
            -28 => MonsterLoot,
            -2 or -12 => Minerals,
            -19 => Farming,
            -21 or -22 => Fishing,
            -9 => Machines,
            -8 => Supplies,
            -99 => Tools,
            -98 => Weapons,
            -96 or -101 => Accessories,
            -94 or -95 or -97 or -100 => Clothing,
            -24 => Furniture,
            -102 or -103 => Books,
            -20 => Trash,
            -999 => Environment,
            _ => objectType switch
            {
                "Arch" => Artifacts,
                "Quest" => Special,
                "Minerals" => Minerals,
                "Ring" => Accessories,
                "Fish" => Fish,
                "Crafting" => Supplies,
                _ => Other
            }
        };
    }
}
