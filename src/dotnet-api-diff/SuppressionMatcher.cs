using System.Text.RegularExpressions;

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
            .Select(entry => new CompiledEntry(entry.Member, CompileMember(entry.Member), entry.Kind))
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

            if (entry.Pattern is { } pattern
                ? pattern.IsMatch(change.Member)
                : string.Equals(entry.Member, change.Member, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Compiles a member pattern to an anchored regular expression when it contains a wildcard.
    /// </summary>
    /// <param name="member">The member from a suppression entry.</param>
    /// <returns>The compiled pattern, or <see langword="null"/> when <paramref name="member"/> has no <c>*</c> and needs an exact match.</returns>
    private static Regex? CompileMember(string member)
    {
        if (!member.Contains('*', StringComparison.Ordinal))
        {
            return null;
        }

        string pattern = string.Join(".*", member.Split('*').Select(Regex.Escape));
        return new Regex(@"\A" + pattern + @"\z", RegexOptions.CultureInvariant | RegexOptions.Singleline);
    }

    /// <summary>A suppression entry with its member pattern prepared for matching.</summary>
    /// <param name="Member">The member as written in the suppression file.</param>
    /// <param name="Pattern">The compiled glob, or <see langword="null"/> for an exact match.</param>
    /// <param name="Kind">The change kind the entry applies to, or <see langword="null"/> for any kind.</param>
    private sealed record CompiledEntry(string Member, Regex? Pattern, ApiChangeKind? Kind);
}
