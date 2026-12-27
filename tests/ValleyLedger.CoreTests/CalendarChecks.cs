using System.Text.RegularExpressions;

internal static class CalendarChecks
{
    private static string FindRepositoryRoot()
    {
        string? directory = AppContext.BaseDirectory;
        while (!string.IsNullOrEmpty(directory))
        {
            if (File.Exists(Path.Combine(directory, "src", "ValleyLedger", "UI", "LedgerMenu.cs"))) return directory;
            directory = Directory.GetParent(directory)?.FullName;
        }
        throw new InvalidOperationException("repository root containing LedgerMenu.cs was not found");
    }

    public static void Register(Action<string, Action> test, Action<bool, string> check)
    {
        test("vanilla calendar is reachable from every ledger header without a setting", () =>
        {
            string root = FindRepositoryRoot();
            string ui = Path.Combine(root, "src", "ValleyLedger", "UI");
            string menu = File.ReadAllText(Path.Combine(ui, "LedgerMenu.cs"));
            string calendar = File.ReadAllText(Path.Combine(ui, "LedgerCalendarMenu.cs"));
            string menuCalendar = File.ReadAllText(Path.Combine(ui, "LedgerMenu.Calendar.cs"));
            string options = File.ReadAllText(Path.Combine(ui, "LedgerMenu.Options.cs"));

            check(Regex.Matches(menu, @"Button\s*\(\s*b\s*,\s*calendarButton\s*,\s*""日历""\s*\)").Count == 3,
                "the calendar button should be drawn in the standard, compact-list and compact-detail headers");
            check(Regex.IsMatch(menu, @"if\s*\(\s*calendarButton\.Contains\s*\(\s*x\s*,\s*y\s*\)\s*\)\s*\{\s*OpenCalendar\s*\(\s*\)\s*;\s*return\s*;\s*\}"),
                "left-click routing does not open the calendar");
            check(Regex.Matches(menuCalendar, @"LayoutCalendarButton\s*\(\s*\)").Count == 1
                && Regex.Matches(menu, @"LayoutCalendarButton\s*\(\s*\)").Count >= 2,
                "calendar-button geometry should be laid out for the standard and compact views");
            check(Regex.IsMatch(menuCalendar, @"LedgerCalendarMenu\.Create\s*\(\s*this\s*\)"),
                "the ledger does not open the wrapped vanilla calendar");
            check(Regex.IsMatch(calendar, @"class\s+LedgerCalendarMenu\s*:\s*Billboard"),
                "the wrapper no longer derives from the game's own Billboard calendar");
            check(Regex.IsMatch(calendar, @":\s*base\s*\(\s*false\s*\)"),
                "the wrapper no longer requests the vanilla calendar page");
            check(!Regex.IsMatch(calendar, @"Data/(Characters|Festivals)|GetBirthdays|GetEventsForDay|calendarDays\s*="),
                "the wrapper should not duplicate the game's calendar data or layout");
            check(!Regex.IsMatch(menuCalendar, @"CreativeEnabled|ReadConfig|SetCreative|EnableExperimental"),
                "opening the calendar must not depend on creative mode or a new setting");
            check(options.Contains("游戏日历") && options.Contains("直接打开游戏原版日历"),
                "the in-game help should mention the calendar shortcut");
        });

        test("closing the vanilla calendar returns to the ledger and saves do not reopen it", () =>
        {
            string root = FindRepositoryRoot();
            string calendar = File.ReadAllText(Path.Combine(root, "src", "ValleyLedger", "UI", "LedgerCalendarMenu.cs"));
            string entry = File.ReadAllText(Path.Combine(root, "src", "ValleyLedger", "ModEntry.cs"));

            check(Regex.IsMatch(calendar, @"protected\s+override\s+void\s+cleanupBeforeExit\s*\(\s*\)[\s\S]*?Game1\.activeClickableMenu\s*=\s*returnTo\s*;"),
                "closing the calendar no longer returns to the ledger instance");
            check(Regex.IsMatch(calendar, @"protected\s+override\s+void\s+cleanupBeforeExit\s*\(\s*\)[\s\S]*?Context\.IsWorldReady"),
                "cleanup should not reopen menus after leaving the world");
            check(Regex.IsMatch(calendar, @"returnToLedger\s*=\s*false\s*;\s*exitThisMenuNoSound\s*\(\s*\)\s*;"),
                "the save-only close path should exist");
            check(Regex.IsMatch(entry, @"LedgerCalendarMenu\s+calendar\s*\)\s*calendar\.CloseWithoutReturn\s*\(\s*\)"),
                "the Saving handler should close the calendar without reopening the ledger");
            check(Regex.IsMatch(calendar, @"gameWindowSizeChanged[\s\S]*?Game1\.activeClickableMenu\s*=\s*Create\s*\(\s*returnTo\s*\)"),
                "resizing should recreate the wrapper instead of losing the way back");
        });

        test("calendar shortcut does not consume the first bulletin-board notification", () =>
        {
            string root = FindRepositoryRoot();
            string calendar = File.ReadAllText(Path.Combine(root, "src", "ValleyLedger", "UI", "LedgerCalendarMenu.cs"));
            check(Regex.IsMatch(calendar, @"hasOrWillReceiveMail\s*\(\s*""checkedBulletinOnce""\s*\)"),
                "the wrapper does not check the bulletin-board notification flag");
            check(Regex.IsMatch(calendar, @"mailReceived\.Add\s*\(\s*""checkedBulletinOnce""\s*\)"),
                "the wrapper does not temporarily protect the existing notification before the vanilla constructor runs");
            check(Regex.IsMatch(calendar, @"mailReceived\.Remove\s*\(\s*""checkedBulletinOnce""\s*\)"),
                "the wrapper does not restore the notification flag after constructing the calendar");
            check(Regex.IsMatch(calendar, @"new\s+LedgerCalendarMenu\s*\([^;]*new\s+BulletinGuard"),
                "the guarded construction path is not used");
        });
    }
}
