using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using ValleyLedger.Runtime;

namespace ValleyLedger.UI;

internal sealed partial class LedgerMenu
{
    private void LayoutCalendarButton()
    {
        int gap = compact ? 8 : 12;
        int buttonWidth = compact ? 80 : 136;
        calendarButton = new Rectangle(optionsButton.X - gap - buttonWidth, optionsButton.Y, buttonWidth, optionsButton.Height);
    }

    private void OpenCalendar()
    {
        if (!Context.IsWorldReady) return;
        search.Selected = false;
        quantity.Selected = false;
        categoryOpen = false;
        optionsOpen = false;
        try
        {
            Game1.activeClickableMenu = LedgerCalendarMenu.Create(this);
        }
        catch (Exception ex)
        {
            notice = "无法打开游戏日历，请查看 SMAPI 日志。";
            session.LogUiFailure("Failed to open the vanilla game calendar", ex);
        }
    }
}
