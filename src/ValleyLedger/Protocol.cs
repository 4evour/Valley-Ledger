namespace ValleyLedger;

internal sealed class Envelope
{
    public int Protocol { get; set; } = 1;
    public string Session { get; set; } = "";
    public long Sequence { get; set; }
    public string Action { get; set; } = "snapshot";
    public string Token { get; set; } = "";
    public int Amount { get; set; }
}
internal sealed class StockRow
{
    public string Token { get; set; } = "";
    public string ItemId { get; set; } = "";
    public string Name { get; set; } = "";
    public string EnglishName { get; set; } = "";
    public int Quality { get; set; }
    public int Count { get; set; }
}
internal sealed class Reply
{
    public int Protocol { get; set; } = 1;
    public string Session { get; set; } = "";
    public long Sequence { get; set; }
    public string Message { get; set; } = "";
    public List<StockRow> Stock { get; set; } = new();
    public int ChestCount { get; set; }
    public int Inbox { get; set; }
    public int Outbox { get; set; }
    public bool Transaction { get; set; }
}
internal sealed class ModConfig
{
    public StardewModdingAPI.SButton OpenKey { get; set; } = StardewModdingAPI.SButton.B;
    public bool EnableCreativeMode { get; set; } = false;
    // Legacy config key retained for upgrades; new installs enable shared transfers.
    public bool EnableExperimentalMultiplayerTransfers { get; set; } = true;
}
