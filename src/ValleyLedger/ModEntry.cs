using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using ValleyLedger.Runtime;
using ValleyLedger.UI;

namespace ValleyLedger;

public sealed class ModEntry : Mod
{
    private ModConfig config = null!;
    private LedgerSession session = null!;
    public override void Entry(IModHelper helper)
    {
        config = helper.ReadConfig<ModConfig>();
        try { PeerInventoryGuard.Install(new HarmonyLib.Harmony(ModManifest.UniqueID)); }
        catch (Exception ex)
        {
            config.EnableExperimentalMultiplayerTransfers = false;
            Monitor.Log($"Native peer guard unavailable; experimental transfers disabled: {ex}", LogLevel.Error);
        }
        session = new LedgerSession(helper, Monitor, config, ModManifest.UniqueID);
        helper.Events.GameLoop.UpdateTicked += (_, _) => session.Tick();
        helper.Events.GameLoop.SaveLoaded += (_, _) => session.Begin();
        helper.Events.GameLoop.ReturnedToTitle += (_, _) => session.Reset();
        helper.Events.GameLoop.Saving += (_, _) => { session.SetSaving(true); if (!session.BlockMenuExit && Game1.activeClickableMenu is LedgerMenu menu) menu.exitThisMenuNoSound(); };
        helper.Events.GameLoop.Saved += (_, _) => session.SetSaving(false);
        helper.Events.Input.ButtonPressed += OnButton;
        helper.Events.Multiplayer.ModMessageReceived += (_, e) => session.Receive(e);
        helper.Events.Multiplayer.PeerConnected += (_, e) => session.Connected(e.Peer.PlayerID);
        helper.Events.Multiplayer.PeerDisconnected += (_, e) => session.Disconnected(e.Peer.PlayerID);
        helper.ConsoleCommands.Add("valleyledger_open", "Open the native development menu after loading a test save.", (_, _) => Open());
        helper.ConsoleCommands.Add("valleyledger_creative", "Host only: valleyledger_creative on|off. Explicitly enables item generation.", (_, args) =>
        {
            if (!Context.IsWorldReady || !Context.IsMainPlayer) { Monitor.Log("Only the loaded host can change creative mode.", LogLevel.Warn); return; }
            if (args.Length != 1 || args[0] is not ("on" or "off")) { Monitor.Log("Usage: valleyledger_creative on|off", LogLevel.Info); return; }
            session.SetCreative(args[0] == "on"); Monitor.Log(session.Status, LogLevel.Info);
        });
        helper.ConsoleCommands.Add("valleyledger_disconnect", "Client only: leave an uncertain experimental transfer and reconnect. Does not generate or compensate items.", (_, _) =>
        {
            if (!Context.IsMainPlayer && Game1.client is not null) Game1.ExitToTitle();
        });
        Monitor.Log("Development build: native catalog/creative path is unverified in game; peer transfers are experimental/default off; real transport, disconnect/save and full Wiki knowledge are not verified.", LogLevel.Warn);
    }
    private void OnButton(object? sender, ButtonPressedEventArgs e)
    {
        if (e.Button != config.OpenKey || !Context.IsPlayerFree) return;
        Helper.Input.Suppress(e.Button); Open();
    }
    private void Open()
    {
        if (!Context.IsWorldReady || !Context.IsPlayerFree) return;
        session.Refresh(); Game1.activeClickableMenu = new LedgerMenu(session);
    }
}
