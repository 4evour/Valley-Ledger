using System.Text.RegularExpressions;
using ValleyLedger.Core;

internal static class OpenKeyChecks
{
    private enum TestKey
    {
        None = 0, Escape = 1, B = 2, A = 3,
        D0 = 10, D1, D2, D3, D4, D5, D6, D7, D8, D9,
        F1 = 30, F2, F3, F4, F5, F6, F7, F8, F9, F10, F11, F12
    }

    private static readonly TestKey[] InvalidKeys = { (TestKey)(-1), (TestKey)9999, TestKey.None, TestKey.Escape };
    private static readonly TestKey[] LegalKeys =
        { TestKey.B, TestKey.A, TestKey.D0, TestKey.D1, TestKey.D2, TestKey.D3, TestKey.D4, TestKey.D5, TestKey.D6, TestKey.D7, TestKey.D8, TestKey.D9,
          TestKey.F1, TestKey.F2, TestKey.F3, TestKey.F4, TestKey.F5, TestKey.F6, TestKey.F7, TestKey.F8, TestKey.F9, TestKey.F10, TestKey.F11, TestKey.F12 };

    public static void Register(Action<string, Action> test, Action<bool, string> check)
    {
        test("open key normalization replaces undefined, None and Escape with fallback", () =>
        {
            foreach (TestKey invalid in InvalidKeys)
            {
                TestKey normalized = OpenKeyPolicy.Normalize(invalid, TestKey.B, TestKey.None, TestKey.Escape, out bool replaced);
                check(replaced && normalized == TestKey.B, $"invalid key {invalid} was not replaced by B");
            }
        });

        test("open key normalization preserves legal custom keys", () =>
        {
            foreach (TestKey valid in LegalKeys)
            {
                TestKey normalized = OpenKeyPolicy.Normalize(valid, TestKey.B, TestKey.None, TestKey.Escape, out bool replaced);
                check(!replaced && normalized == valid, $"valid key {valid} changed to {normalized}");
            }
        });

        test("open key UI validation still rejects invalid, None and Escape", () =>
        {
            foreach (TestKey invalid in InvalidKeys)
                check(!OpenKeyPolicy.IsUsable(invalid, TestKey.None, TestKey.Escape), $"invalid key {invalid} passed UI validation");
            foreach (TestKey valid in LegalKeys)
                check(OpenKeyPolicy.IsUsable(valid, TestKey.None, TestKey.Escape), $"valid key {valid} failed UI validation");
        });

        test("persisted config wiring normalizes before copying and retains creative mode", () =>
        {
            string root = FindRepositoryRoot();
            string entry = File.ReadAllText(Path.Combine(root, "src", "ValleyLedger", "ModEntry.cs"));
            string preferences = File.ReadAllText(Path.Combine(root, "src", "ValleyLedger", "Runtime", "LedgerSession.Preferences.cs"));
            string protocol = File.ReadAllText(Path.Combine(root, "src", "ValleyLedger", "Protocol.cs"));

            check(Regex.IsMatch(entry, @"config\s*=\s*helper\.ReadConfig<ModConfig>\s*\(\s*\)\s*;"), "ModEntry no longer reads ModConfig");
            check(Regex.IsMatch(entry, @"OpenKeyPolicy\.Normalize\s*\(\s*\w+\s*,\s*SButton\.B\s*,\s*SButton\.None\s*,\s*SButton\.Escape\s*,\s*out\s+bool\s+\w+\s*\)"), "ModEntry does not normalize the persisted OpenKey with fallback SButton.B");
            check(Regex.IsMatch(entry, @"config\s*=\s*helper\.ReadConfig<ModConfig>\s*\(\s*\)\s*;[\s\S]*?OpenKeyPolicy\.Normalize\s*\([\s\S]*?\)\s*;[\s\S]*?session\s*=\s*new LedgerSession\s*\("), "persisted OpenKey is not normalized before the session copies preferences");
            Match block = Regex.Match(entry, @"SButton\s+\w+\s*=\s*config\.OpenKey\s*;[\s\S]*?LogLevel\.Warn\s*\)\s*;");
            check(block.Success, "persisted OpenKey normalization block and warning log were not found");
            if (block.Success) check(!Regex.IsMatch(block.Value, @"EnableCreativeMode"), "open-key normalization touches EnableCreativeMode");
            if (block.Success) check(!Regex.IsMatch(block.Value, @"WriteConfig"), "open-key normalization forces a config write-back");
            check(Regex.IsMatch(preferences, @"OpenKeyPolicy\.IsUsable\s*\(\s*key\s*,\s*SButton\.None\s*,\s*SButton\.Escape\s*\)"), "SetOpenKey no longer shares the usable-key validation");
            check(Regex.IsMatch(preferences, @"EnableCreativeMode\s*=\s*source\.EnableCreativeMode"), "CopyPreferences no longer preserves EnableCreativeMode");
            check(Regex.IsMatch(preferences, @"config\.EnableCreativeMode\s*=\s*preferences\.EnableCreativeMode"), "ApplySavedPreferences no longer preserves EnableCreativeMode");
            check(Regex.IsMatch(protocol, @"public bool EnableCreativeMode \{ get; set; \} = false;"), "EnableCreativeMode explicit-off default changed");
        });
    }

    private static string FindRepositoryRoot()
    {
        string? directory = AppContext.BaseDirectory;
        while (!string.IsNullOrEmpty(directory))
        {
            if (File.Exists(Path.Combine(directory, "src", "ValleyLedger", "ModEntry.cs"))) return directory;
            directory = Directory.GetParent(directory)?.FullName;
        }
        throw new InvalidOperationException("repository root containing ModEntry.cs was not found");
    }
}
