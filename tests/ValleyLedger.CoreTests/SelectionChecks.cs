using ValleyLedger.Core;

internal static class SelectionChecks
{
    public static void Register(Action<string, Action> test, Action<bool, string> check)
    {
        test("filtered selection keeps a matching row and falls back to the first for a removed row", () =>
        {
            string[] visible = { "stone", "wood", "fiber" };
            check(FilteredSelection.Resolve(false, "wood", visible) == FilteredSelectionOutcome.KeepCurrent,
                "a selected item still in the filtered results must stay selected");
            check(FilteredSelection.Resolve(false, "removed", visible) == FilteredSelectionOutcome.SelectFirst,
                "a selected item excluded by search or quality filter must fall back to the first result");
            check(FilteredSelection.Resolve(false, "removed", new[] { "fiber" }) == FilteredSelectionOutcome.SelectFirst,
                "the fallback must still apply when only one result remains");
        });

        test("filtered selection selects the first row on initial load and clears an empty result", () =>
        {
            check(FilteredSelection.Resolve(false, null, new[] { "stone", "wood" }) == FilteredSelectionOutcome.SelectFirst,
                "initial load or a reset selection should choose the first result");
            check(FilteredSelection.Resolve(false, "wood", Array.Empty<string>()) == FilteredSelectionOutcome.Clear,
                "empty results must leave nothing selected even when an item was selected before");
            check(FilteredSelection.Resolve(false, null, Array.Empty<string>()) == FilteredSelectionOutcome.Clear,
                "empty results with no previous selection must stay empty");
        });

        test("a valid backpack selection keeps priority over list fallback until the live slot stops matching", () =>
        {
            check(FilteredSelection.Resolve(true, null, new[] { "stone", "wood" }) == FilteredSelectionOutcome.KeepBackpack,
                "filtering the stock list must not replace a selected backpack item");
            check(FilteredSelection.Resolve(true, "removed", Array.Empty<string>()) == FilteredSelectionOutcome.KeepBackpack,
                "an empty filtered list must not clear a still-valid backpack selection");
            check(FilteredSelection.Resolve(false, null, new[] { "stone", "wood" }) == FilteredSelectionOutcome.SelectFirst,
                "an invalidated backpack selection should fall back to the first visible row");
        });

        test("filtered selection matching is ordinal and does not treat a missing key as a match", () =>
        {
            check(FilteredSelection.Resolve(false, "Wood", new[] { "wood", "stone" }) == FilteredSelectionOutcome.SelectFirst,
                "selection matching must not ignore case");
            check(FilteredSelection.Resolve(false, "", new[] { "wood" }) == FilteredSelectionOutcome.SelectFirst,
                "an empty key must not match a row and suppress the fallback");
            check(FilteredSelection.Resolve(false, "wood", new[] { "wood", "wood" }) == FilteredSelectionOutcome.KeepCurrent,
                "duplicate visible keys should still keep the current selection");
        });

        test("filtered selection stays stable across search and filter result changes", () =>
        {
            FilteredSelectionOutcome Step(string? selected, string[] visible) => FilteredSelection.Resolve(false, selected, visible);
            check(Step(null, new[] { "apple", "wood" }) == FilteredSelectionOutcome.SelectFirst, "initial load");
            check(Step("wood", new[] { "apple", "wood" }) == FilteredSelectionOutcome.KeepCurrent, "unchanged filter");
            check(Step("wood", new[] { "wood" }) == FilteredSelectionOutcome.KeepCurrent, "remaining filter match");
            check(Step("wood", new[] { "apple" }) == FilteredSelectionOutcome.SelectFirst, "search excludes wood");
            check(Step("apple", new[] { "apple" }) == FilteredSelectionOutcome.KeepCurrent, "selected fallback stays when filter changes again");
            check(Step("apple", Array.Empty<string>()) == FilteredSelectionOutcome.Clear, "no results");
            check(Step(null, new[] { "wood", "apple" }) == FilteredSelectionOutcome.SelectFirst, "results return after empty");
        });
    }
}
