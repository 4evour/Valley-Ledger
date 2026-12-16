using StardewModdingAPI;
using ValleyLedger.Core;

namespace ValleyLedger.Runtime;

internal sealed partial class LedgerSession
{
    // Saving creative/key preferences does not change an in-flight transfer.
    private ModConfig preferences;
    public SButton OpenKey => config.OpenKey;
    private static ModConfig CopyPreferences(ModConfig source) => new()
    {
        OpenKey = source.OpenKey,
        EnableCreativeMode = source.EnableCreativeMode
    };
    private void ApplySavedPreferences()
    {
        config.OpenKey = preferences.OpenKey;
        config.EnableCreativeMode = preferences.EnableCreativeMode;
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
        if (TransferBusy || !OpenKeyPolicy.IsUsable(key, SButton.None, SButton.Escape)) return false;
        ModConfig next = CopyPreferences(preferences); next.OpenKey = key;
        if (!SavePreferences(next)) return false;
        config.OpenKey = key;
        Status = $"已保存快捷键 {key}，立即生效。"; Revision++; return true;
    }
}
