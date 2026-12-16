namespace ValleyLedger.Core;

internal static class OpenKeyPolicy
{
    public static bool IsUsable<TKey>(TKey candidate, TKey none, TKey escape) where TKey : struct, Enum
        => Enum.IsDefined(typeof(TKey), candidate)
            && !EqualityComparer<TKey>.Default.Equals(candidate, none)
            && !EqualityComparer<TKey>.Default.Equals(candidate, escape);

    public static TKey Normalize<TKey>(TKey candidate, TKey fallback, TKey none, TKey escape, out bool replaced) where TKey : struct, Enum
    {
        replaced = !IsUsable(candidate, none, escape);
        return replaced ? fallback : candidate;
    }
}
