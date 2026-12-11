namespace DotnetApiDiff;

/// <summary>
/// Matches <see cref="ApiChange"/> records against the entries of a <see cref="SuppressionFile"/> and marks the accepted ones as suppressed.
/// </summary>
/// <remarks>
/// An entry matches a change when its <see cref="SuppressionEntry.Member"/> equals the change's <see cref="ApiChange.Member"/>
/// (ordinal comparison), or when the entry's member contains <c>*</c> and the pattern matches the whole member name, where each
/// <c>*</c> matches any sequence of characters. If the entry has a <see cref="SuppressionEntry.Kind"/>, the change's kind must equal it too.
/// </remarks>
public sealed class SuppressionMatcher
{
    private readonly IReadOnlyList<CompiledEntry> _entries;

    /// <summary>Initializes a new instance of the <see cref="SuppressionMatcher"/> class for the given suppression file.</summary>
    /// <param name="suppressions">The suppression file whose entries are matched. Glob patterns are compiled once here.</param>
    /// <exception cref="ArgumentNullException"><paramref name="suppressions"/> is <see langword="null"/>.</exception>
    public SuppressionMatcher(SuppressionFile suppressions)
    {
        ArgumentNullException.ThrowIfNull(suppressions);

        _entries = suppressions.Entries
            .Select(entry => new CompiledEntry(entry.Member, entry.Member.Contains('*', StringComparison.Ordinal), entry.Kind))
            .ToArray();
    }

    /// <summary>
    /// Returns a copy of <paramref name="changes"/> in which every change matched by a suppression entry has <see cref="ApiChange.IsSuppressed"/> set to <see langword="true"/>.
    /// Changes that match no entry are returned unchanged.
    /// </summary>
    /// <param name="changes">The changes to evaluate. The input list is not modified.</param>
    /// <returns>A new list with the same changes, in the same order, with matching ones suppressed.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="changes"/> is <see langword="null"/>.</exception>
    public IReadOnlyList<ApiChange> Apply(IReadOnlyList<ApiChange> changes)
    {
        ArgumentNullException.ThrowIfNull(changes);

        var result = new List<ApiChange>(changes.Count);
        foreach (ApiChange change in changes)
        {
            result.Add(IsSuppressed(change) ? change with { IsSuppressed = true } : change);
        }

        return result;
    }

    /// <summary>
    /// Determines whether any suppression entry matches <paramref name="change"/>.
    /// </summary>
    /// <param name="change">The change to test.</param>
    /// <returns><see langword="true"/> if an entry matches the member and, when set, the kind; otherwise <see langword="false"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="change"/> is <see langword="null"/>.</exception>
    public bool IsSuppressed(ApiChange change)
    {
        ArgumentNullException.ThrowIfNull(change);

        foreach (CompiledEntry entry in _entries)
        {
            if (entry.Kind is { } kind && kind != change.Kind)
            {
                continue;
            }

            if (entry.HasWildcard
                ? WildcardMatch(entry.Member, change.Member)
                : string.Equals(entry.Member, change.Member, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Matches <paramref name="text"/> against a pattern in which each <c>*</c> matches any sequence of characters, including none.
    /// </summary>
    /// <remarks>
    /// Uses the greedy two-pointer algorithm with a single backtrack point: on mismatch it returns to the most recent <c>*</c>
    /// and lets it consume one more character. Runs in O(pattern × text) time without allocating, so a hostile pattern cannot
    /// cause catastrophic backtracking. Comparison is ordinal and case-sensitive; consecutive <c>*</c> behave like one.
    /// </remarks>
    /// <param name="pattern">The glob pattern from a suppression entry.</param>
    /// <param name="text">The member signature to test.</param>
    /// <returns><see langword="true"/> if the whole <paramref name="text"/> matches <paramref name="pattern"/>; otherwise <see langword="false"/>.</returns>
    private static bool WildcardMatch(ReadOnlySpan<char> pattern, ReadOnlySpan<char> text)
    {
        int patternIndex = 0;
        int textIndex = 0;
        int starPatternIndex = -1;
        int starTextIndex = -1;

        while (textIndex < text.Length)
        {
            if (patternIndex < pattern.Length && pattern[patternIndex] == '*')
            {
                starPatternIndex = patternIndex++;
                starTextIndex = textIndex;
            }
            else if (patternIndex < pattern.Length && pattern[patternIndex] == text[textIndex])
            {
                patternIndex++;
                textIndex++;
            }
            else if (starPatternIndex >= 0)
            {
                patternIndex = starPatternIndex + 1;
                textIndex = ++starTextIndex;
            }
            else
            {
                return false;
            }
        }

        while (patternIndex < pattern.Length && pattern[patternIndex] == '*')
        {
            patternIndex++;
        }

        return patternIndex == pattern.Length;
    }

    /// <summary>A suppression entry with its member pattern prepared for matching.</summary>
    /// <param name="Member">The member as written in the suppression file.</param>
    /// <param name="HasWildcard">Whether <paramref name="Member"/> contains <c>*</c> and must be matched as a glob rather than compared exactly.</param>
    /// <param name="Kind">The change kind the entry applies to, or <see langword="null"/> for any kind.</param>
    private sealed record CompiledEntry(string Member, bool HasWildcard, ApiChangeKind? Kind);
}
