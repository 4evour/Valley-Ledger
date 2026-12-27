using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;

namespace ValleyLedger.UI;

/// <summary>
/// Opens the game's own calendar from the ledger. The wrapper only adds the trip back;
/// the calendar layout, season, birthdays, festivals and other events stay vanilla.
/// </summary>
internal sealed class LedgerCalendarMenu : Billboard
{
    private readonly LedgerMenu returnTo;
    private bool returnToLedger = true;

    private LedgerCalendarMenu(LedgerMenu returnTo, BulletinGuard guard) : base(false)
    {
        guard.Restore();
        this.returnTo = returnTo;
    }

    internal static LedgerCalendarMenu Create(LedgerMenu returnTo)
    {
        // Billboard's constructor marks the town bulletin board as checked. Merely
        // viewing the calendar from the ledger must not consume that first-time
        // notification or persist a mail flag.
        return new LedgerCalendarMenu(returnTo, new BulletinGuard());
    }

    /// <summary>Leave the menu without reopening the ledger (used while the game saves or leaves the world).</summary>
    internal void CloseWithoutReturn()
    {
        returnToLedger = false;
        exitThisMenuNoSound();
    }

    public override void gameWindowSizeChanged(Rectangle oldBounds, Rectangle newBounds)
    {
        // The vanilla resize handler replaces the billboard with a new base-menu instance.
        // Recreate our thin wrapper instead so closing still returns to the same ledger state.
        Game1.activeClickableMenu = Create(returnTo);
    }

    protected override void cleanupBeforeExit()
    {
        base.cleanupBeforeExit();
        if (returnToLedger && Context.IsWorldReady && ReferenceEquals(Game1.activeClickableMenu, this))
            Game1.activeClickableMenu = returnTo;
    }

    private sealed class BulletinGuard
    {
        private readonly bool added;

        internal BulletinGuard()
        {
            added = !Game1.player.hasOrWillReceiveMail("checkedBulletinOnce");
            if (added) Game1.player.mailReceived.Add("checkedBulletinOnce");
        }

        internal void Restore()
        {
            if (added) Game1.player.mailReceived.Remove("checkedBulletinOnce");
        }
    }
}
