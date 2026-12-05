using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using ValleyLedger.Catalog;
using ValleyLedger.Core;
using ValleyLedger.Storage;

namespace ValleyLedger.Runtime;

internal sealed class PolicyRequest
{
    public int Protocol { get; set; } = 1;
    public string Nonce { get; set; } = "";
}
internal sealed class PolicyReply
{
    public int Protocol { get; set; } = 1;
    public string Nonce { get; set; } = "";
    public string Session { get; set; } = "";
    public bool Creative { get; set; }
}

/// <summary>No transit inventories or save-data hooks. Creative actions only affect the local farmer.</summary>
internal sealed class LedgerSession
{
    private readonly IModHelper helper;
    private readonly IMonitor monitor;
    private readonly ModConfig config;
    private readonly string modId;
    private readonly CreativeGate gate = new();
    private readonly Dictionary<long, string> peerNonces = new();
    private string session = "";
    public ItemCatalog Catalog { get; }
    public IReadOnlyList<LedgerItem> Stock { get; private set; } = Array.Empty<LedgerItem>();
    public int ChestCount { get; private set; }
    public bool CreativeEnabled => Context.IsWorldReady && (Context.IsMainPlayer ? config.EnableCreativeMode : gate.Enabled);
    public string Status { get; private set; } = "开发构建：尚未完成游戏内与双人验证。";
    public int Revision { get; private set; }
    public LedgerSession(IModHelper helper, IMonitor monitor, ModConfig config, string modId)
    { this.helper = helper; this.monitor = monitor; this.config = config; this.modId = modId; Catalog = new(monitor); }

    public void Begin()
    {
        Reset(); session = Guid.NewGuid().ToString("N"); Catalog.Load();
        if (!Context.IsMainPlayer) { gate.Begin(Game1.MasterPlayer.UniqueMultiplayerID); RequestPolicy(); }
        Refresh();
    }
    public void Reset()
    { gate.Reset(); peerNonces.Clear(); session = ""; Catalog.Clear(); Stock = Array.Empty<LedgerItem>(); ChestCount = 0; Revision++; }
    public void Refresh()
    {
        if (!Context.IsWorldReady) return;
        if (!Context.IsMainPlayer)
        {
            // Never pretend the farmhand's currently synced maps are the entire world.
            Stock = Array.Empty<LedgerItem>(); ChestCount = 0;
            Status = "全地图客机库存同步与取放尚未接入。可浏览本地有效物品目录。";
            RequestPolicy(); Revision++; return;
        }
        try
        {
            var chests = WorldStorage.GetChests(); ChestCount = chests.Count;
            Stock = WorldStorage.Group(chests).Select(g => new LedgerItem { Key = g.Token,
                ItemId = g.Sample.QualifiedItemId, Name = g.Sample.DisplayName, InternalName = g.Sample.Name,
                Description = g.Sample.getDescription(), Quality = g.Sample.Quality, Count = g.Count, Icon = g.Sample }).ToArray();
            Status = $"已扫描 {ChestCount} 个普通箱子；当前为只读库存，真实取放协调器尚未接入。";
        }
        catch (Exception ex)
        { Stock = Array.Empty<LedgerItem>(); ChestCount = 0; Status = "库存读取失败；未修改任何物品。详见 SMAPI 日志。"; monitor.Log(ex.ToString(), LogLevel.Error); }
        Revision++;
    }
    private void RequestPolicy()
    {
        if (!Context.IsWorldReady || Context.IsMainPlayer || gate.Nonce.Length == 0) return;
        helper.Multiplayer.SendMessage(new PolicyRequest { Nonce = gate.Nonce }, "creative-policy-request", new[] { modId }, new[] { gate.Host });
    }
    public void Receive(ModMessageReceivedEventArgs e)
    {
        if (!Context.IsWorldReady || e.FromModID != modId) return;
        try
        {
            if (e.Type == "creative-policy-request" && Context.IsMainPlayer)
            {
                PolicyRequest request = e.ReadAs<PolicyRequest>();
                if (request.Protocol != 1 || request.Nonce.Length is not 32 || !Guid.TryParseExact(request.Nonce, "N", out _)
                    || !helper.Multiplayer.GetConnectedPlayers().Any(p => p.PlayerID == e.FromPlayerID)) return;
                peerNonces[e.FromPlayerID] = request.Nonce; SendPolicy(e.FromPlayerID, request.Nonce);
            }
            else if (e.Type == "creative-policy" && !Context.IsMainPlayer)
            {
                PolicyReply reply = e.ReadAs<PolicyReply>();
                if (reply.Protocol == 1 && gate.Apply(e.FromPlayerID, reply.Nonce, reply.Session, reply.Creative)) Revision++;
            }
        }
        catch (Exception ex) { monitor.Log($"Rejected malformed policy message: {ex.Message}", LogLevel.Warn); }
    }
    public void Connected(long peer)
    { if (!Context.IsMainPlayer && Context.IsWorldReady && peer == Game1.MasterPlayer.UniqueMultiplayerID) RequestPolicy(); }
    public void Disconnected(long peer)
    { peerNonces.Remove(peer); if (peer == gate.Host) { gate.Reset(); Revision++; } }
    private void SendPolicy(long peer, string nonce) => helper.Multiplayer.SendMessage(
        new PolicyReply { Nonce = nonce, Session = session, Creative = config.EnableCreativeMode }, "creative-policy", new[] { modId }, new[] { peer });
    public void SetCreative(bool enabled)
    {
        if (!Context.IsWorldReady || !Context.IsMainPlayer) return;
        config.EnableCreativeMode = enabled; helper.WriteConfig(config);
        foreach (var pair in peerNonces) SendPolicy(pair.Key, pair.Value);
        Status = enabled ? "房主已开启独立生成模式；生成不会扣除箱子库存。" : "房主已关闭独立生成模式。"; Revision++;
    }
    public void Generate(LedgerItem? selected, int amount, int quality)
    {
        if (!CreativeEnabled) { Status = "生成模式未启用：由房主明确开启，默认关闭。"; return; }
        if (selected is null || !CreativeGate.ValidAmount(amount) || !CreativeGate.ValidQuality(quality))
        { Status = "请选择有效物品、1—9999 的数量和适用品质。"; return; }
        try
        {
            if (!ItemRegistry.Exists(selected.ItemId) || ItemRegistry.GetData(selected.ItemId)?.IsErrorItem != false)
            { Status = "物品定义已失效，未生成。"; return; }
            Item? item = ItemRegistry.Create(selected.ItemId, 1, 0, allowNull: true);
            if (item is null) { Status = "当前物品无法通过注册目录创建。"; return; }
            bool supportsQuality = item is StardewValley.Object obj && !obj.bigCraftable.Value;
            if (quality != 0 && !supportsQuality) { Status = "此物品不提供品质选项，未生成。"; return; }
            item.Quality = quality;
            // Artificial sources exist only in this explicit creative action, never for withdrawals.
            int moved = 0;
            while (moved < amount)
            {
                int chunk = Math.Min(amount - moved, Math.Max(1, item.maximumStackSize()));
                item.Quality = quality; item.Stack = chunk;
                List<Item?> source = new() { item };
                int added = Transfer.Move(source, 0, Game1.player.Items, Game1.player.MaxItems, chunk, GameStacks.Instance);
                moved += added;
                if (added < chunk || moved == amount) break;
                item = ItemRegistry.Create(selected.ItemId, 1, quality, allowNull: true);
                if (item is null) break;
            }
            Status = moved > 0 ? $"已生成到本人背包 {moved}/{amount} 件（不扣箱子库存）；未装下的不会丢到地上。" : "背包容量不足，未生成到背包。";
            if (moved > 0) Game1.playSound("coin"); Revision++;
        }
        catch (Exception ex)
        { Status = "生成操作异常；请停止重试并保留 SMAPI 日志。"; monitor.Log(ex.ToString(), LogLevel.Error); }
    }
}
