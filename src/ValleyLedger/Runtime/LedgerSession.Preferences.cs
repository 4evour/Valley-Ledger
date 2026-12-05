using StardewModdingAPI;

namespace ValleyLedger.Runtime;

internal sealed partial class LedgerSession
{
    // Saved preferences and active transport configuration are intentionally
    // separate. Saving an opt-in must not revoke an in-flight peer receipt.
    private ModConfig preferences;
    public SButton OpenKey => config.OpenKey;
    public bool ExperimentalTransfersNextSession => preferences.EnableExperimentalMultiplayerTransfers;
    public bool ExperimentalTransfersActive => config.EnableExperimentalMultiplayerTransfers && PeerInventoryGuard.Installed;
    public bool ExperimentalTransfersSupported => PeerInventoryGuard.Installed;
    private static ModConfig CopyPreferences(ModConfig source) => new()
    {
        OpenKey = source.OpenKey,
        EnableCreativeMode = source.EnableCreativeMode,
        EnableExperimentalMultiplayerTransfers = source.EnableExperimentalMultiplayerTransfers
    };
    private void ApplySavedPreferences()
    {
        config.OpenKey = preferences.OpenKey;
        config.EnableCreativeMode = preferences.EnableCreativeMode;
        config.EnableExperimentalMultiplayerTransfers = preferences.EnableExperimentalMultiplayerTransfers && PeerInventoryGuard.Installed;
    }
    private bool SavePreferences(ModConfig next)
    {
        try { helper.WriteConfig(next); preferences = next; return true; }
        catch (Exception ex)
        {
            Status = "设置未能保存，原设置仍然有效。请检查 Mod 文件夹的写入权限。";
            monitor.Log($"Unable to save Valley Ledger settings: {ex}", LogLevel.Error); Revision++; return false;
        }
    }
    public bool SetOpenKey(SButton key)
    {
        if (TransferBusy || !Enum.IsDefined(typeof(SButton), key) || key is SButton.None or SButton.Escape) return false;
        ModConfig next = CopyPreferences(preferences); next.OpenKey = key;
        if (!SavePreferences(next)) return false;
        config.OpenKey = key;
        Status = $"已保存快捷键 {key}，立即生效。"; Revision++; return true;
    }
    public bool SetExperimentalTransfersNextSession(bool enabled)
    {
        if (TransferBusy) { Status = "取放尚未结束，请完成后再修改设置。"; Revision++; return false; }
        if (enabled && !PeerInventoryGuard.Installed)
        { Status = "联机取放组件未能启用，请查看 SMAPI 日志。百科和房主库存仍可使用。"; Revision++; return false; }
        ModConfig next = CopyPreferences(preferences); next.EnableExperimentalMultiplayerTransfers = enabled;
        if (!SavePreferences(next)) return false;
        Status = "联机取放设置已保存；房主和使用者都需设置，并退出到标题重新进入农场后生效。";
        Revision++; return true;
    }
}
