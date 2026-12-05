using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewModdingAPI;
using StardewValley;

namespace ValleyLedger.UI;

internal sealed partial class LedgerMenu
{
    private Rectangle optionsButton, optionsPanel, settingsTab, helpTab, optionsBack;
    private Rectangle creativeToggle, experimentalToggle, bindingButton, optionsContent;
    private bool optionsOpen, helpPage, bindingKey;
    private int helpLine;

    private void LayoutOptions()
    {
        optionsButton = new(xPositionOnScreen + width - 222, yPositionOnScreen + 17, 160, 38);
        int panelWidth = Math.Min(860, width - 64), panelHeight = Math.Min(690, height - 48);
        optionsPanel = new(xPositionOnScreen + (width - panelWidth) / 2, yPositionOnScreen + (height - panelHeight) / 2, panelWidth, panelHeight);
        int x = optionsPanel.X + 24, y = optionsPanel.Y;
        settingsTab = new(x, y + 66, 148, 40); helpTab = new(x + 160, y + 66, 148, 40);
        creativeToggle = new(x, y + 126, 254, 42);
        experimentalToggle = new(x, y + 214, 254, 42);
        bindingButton = new(x, y + 302, 254, 42);
        optionsBack = new(optionsPanel.Right - 178, optionsPanel.Bottom - 58, 148, 40);
        optionsContent = new(x, y + 122, panelWidth - 48, panelHeight - 196);
    }
    private void OpenOptions()
    {
        search.Selected = false; quantity.Selected = false;
        optionsOpen = true; bindingKey = false;
    }
    private bool HandleOptionsClick(int x, int y)
    {
        if (optionsButton.Contains(x, y) && !optionsOpen) { OpenOptions(); return true; }
        if (!optionsOpen) return false;
        if (optionsBack.Contains(x, y)) { optionsOpen = false; bindingKey = false; return true; }
        if (settingsTab.Contains(x, y)) { helpPage = false; bindingKey = false; return true; }
        if (helpTab.Contains(x, y)) { helpPage = true; bindingKey = false; return true; }
        if (helpPage) return true;
        if (creativeToggle.Contains(x, y) && Context.IsMainPlayer)
        { session.SetCreative(!session.CreativeEnabled); bindingKey = false; return true; }
        if (experimentalToggle.Contains(x, y))
        { session.SetExperimentalTransfersNextSession(!session.ExperimentalTransfersNextSession); bindingKey = false; return true; }
        if (bindingButton.Contains(x, y)) { bindingKey = true; return true; }
        return true;
    }
    private bool HandleOptionsKey(Keys key)
    {
        if (!optionsOpen) return false;
        if (key == Keys.Escape)
        {
            if (bindingKey) bindingKey = false;
            else optionsOpen = false;
            return true;
        }
        if (bindingKey)
        {
            // Capture a single ordinary keyboard key, not a modifier, mouse,
            // menu close key or a half-typed IME sequence.
            bool allowed = key is >= Keys.A and <= Keys.Z or >= Keys.D0 and <= Keys.D9 or >= Keys.F1 and <= Keys.F12;
            if (allowed && Enum.TryParse(key.ToString(), out SButton button) && session.SetOpenKey(button)) bindingKey = false;
            return true;
        }
        if (helpPage && key is Keys.Down or Keys.PageDown) ScrollOptions(key == Keys.PageDown ? 6 : 1);
        if (helpPage && key is Keys.Up or Keys.PageUp) ScrollOptions(key == Keys.PageUp ? -6 : -1);
        return true;
    }
    private string HelpText => $"如何使用星谷万物簿\n\n按 {session.OpenKey} 打开菜单。点击“箱子库存 / 全部目录”切换列表，按名称或 ID 搜索；点击左侧物品查看百科。\n\n真实取放\n选择箱内物品，输入数量后点“取出到背包”；点击本人背包格后点“存入箱子”。品质可筛选，数量与实例属性保留。空间不足只移动能装下的部分。\n\n独立生成\n房主在“设置”开启生成模式后，选择物品、数量及适用品质，再点“生成到背包”。生成不扣箱内库存，也不会自动补偿取放失败。\n\n联机使用\n房主和使用功能的队友安装同一版本。新安装默认开启联机真实取放，无需额外配置。若旧配置已关闭，可在设置中开启并退出到标题重新进入农场。房主本人的取放不依赖这个开关。\n\n离线百科\n本机随包资料已收录 {session.Knowledge.ItemCount:N0} 个物品条目。概览、获取、用途、加工、送礼、关联需求、专属、来源八栏均保留；“尚未覆盖”不等于没有用途。不会判断当前任务或献祭进度。鼠标移到正文上滚动，点“展开阅读”放大；背包也可滚轮翻页。\n\n更新与故障\n更新前退出游戏并保留 config.json，整体替换 ValleyLedger 文件夹。B 与其他 Mod 冲突时可在设置中换快捷键。操作结果不确定时先停止重试，退出到标题后重连核对，不用生成物品补偿。\n\n这是开发预览版；双人并发和断线保存/重连尚未实测。请先在测试农场体验。百科来源、版本与许可在物品“来源”栏目及包内说明中保留。";
    private string[] HelpLines() => Game1.parseText(HelpText, Game1.smallFont, optionsContent.Width - 12).Replace("\r", "").Split('\n');
    private int HelpVisibleLines => Math.Max(1, optionsContent.Height / Game1.smallFont.LineSpacing);
    private void ScrollOptions(int direction)
    {
        if (helpPage) helpLine = Math.Clamp(helpLine + direction * 2, 0, Math.Max(0, HelpLines().Length - HelpVisibleLines));
    }
    private void OptionsText(SpriteBatch b, string text, int x, int y, int maxWidth, float scale = .75f)
    { Label(b, Fit(text, maxWidth, scale), x, y, Muted, scale); }
    private void DrawOptions(SpriteBatch b)
    {
        drawTextureBox(b, optionsPanel.X, optionsPanel.Y, optionsPanel.Width, optionsPanel.Height, Color.White);
        int x = optionsPanel.X + 24, y = optionsPanel.Y;
        Label(b, "设置与帮助", x, y + 22);
        Button(b, settingsTab, "设置", !helpPage); Button(b, helpTab, "使用说明", helpPage);
        Button(b, optionsBack, "返回万物簿");
        if (helpPage)
        {
            string[] lines = HelpLines(); helpLine = Math.Clamp(helpLine, 0, Math.Max(0, lines.Length - HelpVisibleLines));
            for (int i = 0; i < HelpVisibleLines && helpLine + i < lines.Length; i++)
                Label(b, lines[helpLine + i], optionsContent.X, optionsContent.Y + i * Game1.smallFont.LineSpacing);
            OptionsText(b, "滚轮 / 上下方向键阅读", x, optionsBack.Y + 12, optionsPanel.Width - 240);
            return;
        }
        Button(b, creativeToggle, session.CreativeEnabled ? "生成模式：已开启" : "生成模式：已关闭", session.CreativeEnabled, Context.IsMainPlayer);
        OptionsText(b, Context.IsMainPlayer ? "房主统一控制，立即生效并保存。" : "由房主开启，队友可查看状态。", creativeToggle.Right + 20, creativeToggle.Y + 12, optionsPanel.Width - 330);
        OptionsText(b, "允许独立生成物品到背包，不扣箱子库存。", x, creativeToggle.Bottom + 10, optionsPanel.Width - 48);
        Button(b, experimentalToggle, session.ExperimentalTransfersNextSession ? "联机真实取放：下次开启" : "联机真实取放：下次关闭", session.ExperimentalTransfersNextSession, session.ExperimentalTransfersSupported);
        string active = session.ExperimentalTransfersActive ? "本次农场已开启联机取放。" : "本次农场未开启联机取放。";
        OptionsText(b, active, experimentalToggle.Right + 20, experimentalToggle.Y + 12, optionsPanel.Width - 330);
        OptionsText(b, "新安装默认开启；修改后退出到标题重新进入农场生效。", x, experimentalToggle.Bottom + 10, optionsPanel.Width - 48);
        Button(b, bindingButton, bindingKey ? "请按字母 / 数字 / F1–F12" : $"打开快捷键：{session.OpenKey}", bindingKey);
        OptionsText(b, bindingKey ? "Esc 取消；单按键，保存后立即生效。" : "点击后按一个新键，无需编辑配置文件。", bindingButton.Right + 20, bindingButton.Y + 12, optionsPanel.Width - 330);
        OptionsText(b, $"本地离线百科：{session.Knowledge.ItemCount:N0} 条物品资料", x, bindingButton.Bottom + 18, optionsPanel.Width - 48);
        string[] status = Game1.parseText(session.Status, Game1.smallFont, optionsPanel.Width - 60).Replace("\r", "").Split('\n');
        int statusY = bindingButton.Bottom + 54;
        int count = Math.Max(0, (optionsBack.Y - statusY - 12) / Game1.smallFont.LineSpacing);
        for (int i = 0; i < Math.Min(status.Length, count); i++) Label(b, status[i], x, statusY + i * Game1.smallFont.LineSpacing, Muted);
    }
}
