using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewModdingAPI;
using StardewValley;

namespace ValleyLedger.UI;

internal sealed partial class LedgerMenu
{
    private Rectangle optionsButton, optionsPanel, settingsTab, helpTab, optionsBack;
    private Rectangle creativeToggle, bindingButton, optionsContent;
    private bool optionsOpen, helpPage, bindingKey;
    private int helpLine;

    private void LayoutOptions()
    {
        if (!compact) optionsButton = new(xPositionOnScreen + width - 246, yPositionOnScreen + 17, 184, 48);
        int panelWidth = Math.Min(860, width - 64), panelHeight = Math.Min(690, height - 48);
        optionsPanel = new(xPositionOnScreen + (width - panelWidth) / 2, yPositionOnScreen + (height - panelHeight) / 2, panelWidth, panelHeight);
        int x = optionsPanel.X + 32, y = optionsPanel.Y;
        settingsTab = new(x, y + 66, 168, 48); helpTab = new(x + 184, y + 66, 168, 48);
        creativeToggle = new(x, y + 126, 280, 52);
        bindingButton = new(x, y + 234, 280, 52);
        optionsBack = new(optionsPanel.Right - 200, optionsPanel.Bottom - 68, 168, 48);
        optionsContent = new(x, y + 138, panelWidth - 64, panelHeight - 224);
    }
    private void OpenOptions()
    {
        search.Selected = false; quantity.Selected = false; categoryOpen = false;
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
    private string HelpText => $"如何使用星谷万物簿\n\n按 {session.OpenKey} 打开菜单。顶部“跨箱汇总 / 逐个箱子 / 物品百科”切换页面；可用分类、品质按钮和名称或 ID 搜索筛选，点击物品查看详情。小窗口自动切为列表／详情两页，点“返回列表”继续选择。\n\n跨箱汇总（默认）\n全部受支持箱子默认共享。选中物品后，右侧会列出“所在箱子”逐箱数量；点来源可直接打开该箱。输入数量后点“跨箱取出”或“跨箱存入”，系统会按顺序在箱子间自动取放，并在结果中写明实际经过的箱子和件数。“全部”可快速填入当前物品数量。\n\n逐个箱子（可多开）\n切到“逐个箱子”，点“打开箱子”后按地点、坐标、颜色、外观和箱内物品认箱；确认只打开标签，不移动物品。可同时打开多个箱子，标签可切换、关闭或继续添加；每次重开菜单都会回到跨箱汇总。此页只操作当前箱子：取出不足时不会从其他箱子补，存入放不下时其余留在背包、不会转存其他箱子。结果会显示实际数量。\n\n游戏日历\n点击右上角“日历”，直接打开游戏原版日历，不用再去商店。显示当前年份和季节的生日、节日与活动；点击右上角关闭或按 Esc 即可回到万物簿。\n\n独立生成\n房主在“设置”开启生成模式后，选择物品、数量及适用品质，再点“生成到背包”。生成不扣箱内库存，也不会自动补偿取放失败。\n\n联机使用\n房主和使用功能的队友安装同一版本。真实取放固定启用，无需设置开关。两人都要更新到同一版本，逐箱目标和跨箱自动操作才可用；若提示需要刷新，按刷新后再试。\n\n离线百科\n本机随包资料已收录 {session.Knowledge.ItemCount:N0} 个物品条目。可查看概览、获取、用途、加工、送礼、关联需求、专属和来源。鼠标移到正文上滚动，点“展开阅读”放大；背包也可滚轮翻页。\n\n更新与故障\n更新前退出游戏并保留 config.json，整体替换 ValleyLedger 文件夹。B 与其他 Mod 冲突时可在设置中换快捷键。操作结果不确定时先停止重试，退出到标题后重连核对，不用生成物品补偿。\n\n百科来源、版本与许可可在物品“来源”栏目查看。";
    private string[] HelpLines() => WrapText(HelpText, optionsContent.Width);
    private int HelpVisibleLines => Math.Max(1, optionsContent.Height / TextLineHeight);
    private void ScrollOptions(int direction)
    {
        if (helpPage) helpLine = Math.Clamp(helpLine + direction * 2, 0, Math.Max(0, HelpLines().Length - HelpVisibleLines));
    }
    private void OptionsText(SpriteBatch b, string text, int x, int y, int maxWidth, float scale = .75f)
    { Label(b, Fit(text, maxWidth, scale), x, y, Muted, scale); }
    private void DrawOptions(SpriteBatch b)
    {
        drawTextureBox(b, optionsPanel.X, optionsPanel.Y, optionsPanel.Width, optionsPanel.Height, Color.White);
        int x = optionsPanel.X + 32, y = optionsPanel.Y;
        Label(b, "设置与帮助", x, y + 22);
        Button(b, settingsTab, "设置", !helpPage); Button(b, helpTab, "使用说明", helpPage);
        Button(b, optionsBack, "返回万物簿");
        if (helpPage)
        {
            string[] lines = HelpLines(); helpLine = Math.Clamp(helpLine, 0, Math.Max(0, lines.Length - HelpVisibleLines));
            for (int i = 0; i < HelpVisibleLines && helpLine + i < lines.Length; i++)
                Label(b, lines[helpLine + i], optionsContent.X, optionsContent.Y + i * TextLineHeight);
            OptionsText(b, "滚轮 / 上下方向键阅读", x, optionsBack.Y + 12, optionsPanel.Width - 240);
            return;
        }
        Button(b, creativeToggle, session.CreativeEnabled ? "生成模式：已开启" : "生成模式：已关闭", session.CreativeEnabled, Context.IsMainPlayer);
        OptionsText(b, Context.IsMainPlayer ? "房主统一控制，立即生效并保存。" : "由房主开启，队友可查看状态。", creativeToggle.Right + 20, creativeToggle.Y + 12, optionsPanel.Width - 376);
        OptionsText(b, "允许独立生成物品到背包，不扣箱子库存。", x, creativeToggle.Bottom + 10, optionsPanel.Width - 48);
        Button(b, bindingButton, bindingKey ? "请按字母 / 数字 / F1–F12" : $"打开快捷键：{session.OpenKey}", bindingKey);
        OptionsText(b, bindingKey ? "Esc 取消；单按键，保存后立即生效。" : "点击后按一个新键，无需编辑配置文件。", bindingButton.Right + 20, bindingButton.Y + 12, optionsPanel.Width - 376);
        OptionsText(b, $"本地离线百科：{session.Knowledge.ItemCount:N0} 条物品资料", x, bindingButton.Bottom + 18, optionsPanel.Width - 48);
        string[] status = WrapText(session.Status, optionsPanel.Width - 64);
        int statusY = bindingButton.Bottom + 54;
        int count = Math.Max(0, (optionsBack.Y - statusY - 12) / TextLineHeight);
        for (int i = 0; i < Math.Min(status.Length, count); i++) Label(b, status[i], x, statusY + i * TextLineHeight, Muted);
    }
}
