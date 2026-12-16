namespace ValleyLedger.Core;

/// <summary>Result of reconciling the current menu selection with the filtered list.</summary>
internal enum FilteredSelectionOutcome
{
    /// <summary>No valid backpack selection and no visible rows, so nothing should stay selected.</summary>
    Clear,
    /// <summary>The selected item is still the same live backpack item and keeps priority.</summary>
    KeepBackpack,
    /// <summary>The selected list row is still visible and stays selected.</summary>
    KeepCurrent,
    /// <summary>The previous list row disappeared, so the first visible row should be selected.</summary>
    SelectFirst,
}

/// <summary>
/// Pure selection policy for the native menu's filtered item list. Backpack selections are not list rows,
/// so a valid one keeps priority. Otherwise a still-visible row is retained, a non-empty list falls back to
/// its first row and an empty list selects nothing. Game reads, UI side effects and transfers stay in the caller.
/// </summary>
internal static class FilteredSelection
{
    public static FilteredSelectionOutcome Resolve(bool backpackSelectionValid, string? selectedKey, IEnumerable<string> visibleKeys)
    {
        if (backpackSelectionValid) return FilteredSelectionOutcome.KeepBackpack;
        bool any = false;
        foreach (string key in visibleKeys)
        {
            any = true;
            if (selectedKey is not null && string.Equals(key, selectedKey, StringComparison.Ordinal))
                return FilteredSelectionOutcome.KeepCurrent;
        }
        return any ? FilteredSelectionOutcome.SelectFirst : FilteredSelectionOutcome.Clear;
    }
}
