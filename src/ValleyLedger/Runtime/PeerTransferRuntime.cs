using Netcode;
using StardewModdingAPI;
using StardewValley;
using ValleyLedger.Core;
using ValleyLedger.Storage;

namespace ValleyLedger.Runtime;

/// <summary>MP-01/MP-02 experimental SMAPI transport adapter; no staging inventory/save structure.</summary>
internal sealed class PeerTransferRuntime
{
    public const string MessageType = "native-transfer-v2";
    private readonly IModHelper helper;
    private readonly IMonitor monitor;
    private readonly string modId;
    private readonly Func<long, PeerTransferMessage, PeerTransferExecution> execute;
    private PeerTransferHost? server;
    private PeerTransferClient? client;
    private IDisposable? lease;
    private long host;
    public bool Suspended { get; set; }
    public bool Available => PeerInventoryGuard.Installed && client is not null && !Suspended;
    public bool Busy => client?.Busy == true;
    public string State => client?.State ?? "disabled";
    public string Detail => client?.Detail ?? "";
    public int Moved => client?.Moved ?? 0;
    public string Status => client is null
        ? !PeerInventoryGuard.Installed ? "联机取放组件未能加载，请查看 SMAPI 日志。"
            : "等待房主确认联机取放；请确认双方安装同一版本。"
        : client.State switch
    {
        "preparing" => "联机取放：正在核对背包状态；尚未提交，背包暂时锁定。",
        "committed" => "联机取放已提交：等待房主结果，不可取消或重复搬运。",
        "applying" => "正在等待原版背包更新实际落地；收到消息不代表已经完成。",
        "uncertain" => "联机结果不确定，已保留保护；不会补发或再搬。请从 SMAPI 控制台执行 valleyledger_disconnect 后重新联机。",
        "awaiting-ack" => "原版背包已确认，等待房主接收确认；不会再次搬运。",
        "completed" => client.Detail.Length > 0 ? client.Detail : $"联机取放完成：实际移动 {client.Moved} 件；未装下的仍在原处。",
        "rejected" or "cancelled" => $"取放未执行：{FriendlyDetail(client.Detail)}。可刷新库存后重试。",
        _ => "已连接共享库存，可以远程取出或存入物品。"
    };
    private static string FriendlyDetail(string detail)
    {
        string text = detail.Trim().TrimEnd('。');
        return text switch
        {
            "baseline-changed" => "背包或库存状态已变化，请刷新后重试",
            "prepare-expired" => "预检已过期，未提交任何移动",
            "source-expired-refresh-stock" => "所选物品来源已变化，请刷新库存",
            "source-slot-changed" => "背包物品已变化，请重新选择",
            "backend-failed-do-not-retry-move" => "房主处理异常，已保留保护，请按提示重连",
            "cancelled-before-commit" => "提交前已取消",
            "prepare-cancelled-no-commit" => "预检已取消",
            "" => "未收到房主结果",
            _ => text
        };
    }
    public PeerTransferRuntime(IModHelper helper, IMonitor monitor, string modId,
        Func<long, PeerTransferMessage, PeerTransferExecution> execute)
    { this.helper = helper; this.monitor = monitor; this.modId = modId; this.execute = execute; }
    public void Begin(string epoch)
    {
        Reset();
        if (Context.IsMainPlayer)
            server = new(epoch, player => { EnsureHostReady(); return NativeInventorySync.Fingerprint(Root(player).Value); },
                (player, request) => { EnsureHostReady(); return execute(player, request); });
    }
    public void Reset()
    {
        client?.Abandon(); // Deliberately does NOT release an outstanding committed lease.
        client = null; server = null; host = 0; Suspended = false;
        // A stale lease token is harmless; actual native Disconnect clears the static guard.
        // Never dispose here: ReturnedToTitle can run before native forced Farmer broadcast.
        lease = null;
    }
    public bool Register(long player, string nonce) => PeerInventoryGuard.Installed && server?.Register(player, nonce) == true;
    public void ApplyPolicy(long player, string epoch, string nonce, bool enabled)
    {
        if (Context.IsMainPlayer || !enabled || !PeerInventoryGuard.Installed || client is not null) return;
        host = player;
        client = new(player, epoch, nonce, () => NativeInventorySync.Fingerprint(Game1.player),
            () => Game1.Multiplayer.UpdateLate(forceSync: true),
            () => lease = PeerInventoryGuard.Freeze(Game1.player),
            () => { lease?.Dispose(); lease = null; },
            (bytes, before, after) =>
            {
                var receipt = NativeInventorySync.BeginApply((NetRoot<Farmer>)Game1.player.NetFields.Root,
                    Game1.player.UniqueMultiplayerID, bytes, before, after);
                return receipt.Poll;
            });
    }
    public void Start(string direction, string token, int slot, int amount, string target = "")
    {
        if (!Available || Busy) return;
        try { Send(host, client!.Begin(direction, token, slot, amount, Environment.TickCount64, target)); }
        catch (Exception ex) { monitor.Log($"Peer transfer start/transport failed; protection follows the recorded protocol phase: {ex}", LogLevel.Error); }
    }
    public void Receive(long sender, PeerTransferMessage message)
    {
        if (Context.IsMainPlayer)
        {
            if (!PeerInventoryGuard.Installed || server is null
                || !helper.Multiplayer.GetConnectedPlayers().Any(p => p.PlayerID == sender)) return;
            foreach (var reply in server.Receive(sender, message, Environment.TickCount64))
            {
                monitor.Log($"Native transfer peer={sender} sequence={message.Sequence} {message.Kind}->{reply.Kind} page={reply.Index + 1}/{reply.Pages} moved={reply.Moved} detail={reply.Detail}", LogLevel.Trace);
                Send(sender, reply);
            }
        }
        else if (client is not null)
        {
            PeerTransferMessage? response = client.Receive(sender, message, Environment.TickCount64);
            if (response is not null) Send(host, response);
        }
    }
    public void Tick()
    {
        if (client is null) return;
        try
        {
            PeerTransferMessage? message = client.Tick(Environment.TickCount64);
            if (message is not null) Send(host, message);
        }
        catch (Exception ex) { monitor.Log($"Peer transfer tick/transport failed; never auto-unlocking a commit: {ex.Message}", LogLevel.Warn); }
    }
    public void CancelPrepare()
    {
        PeerTransferMessage? cancel = client?.CancelPrepare();
        if (cancel is not null) try { Send(host, cancel); } catch (Exception ex) { monitor.Log(ex.Message, LogLevel.Warn); }
    }
    public void Disconnected(long player) { server?.Disconnect(player); if (player == host) { client?.Abandon(); client = null; } }
    private void Send(long player, PeerTransferMessage value) => helper.Multiplayer.SendMessage(value, MessageType, new[] { modId }, new[] { player });
    private void EnsureHostReady()
    { if (!Context.IsWorldReady || !Context.IsMainPlayer || Suspended) throw new InvalidOperationException("Host not ready or saving."); }
    public static NetRoot<Farmer> Root(long player)
    {
        if (!Game1.otherFarmers.Roots.TryGetValue(player, out NetRoot<Farmer>? root) || root?.Value?.UniqueMultiplayerID != player)
            throw new InvalidOperationException("Connected Farmer root unavailable.");
        return root;
    }
}
