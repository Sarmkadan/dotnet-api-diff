namespace DotnetApiDiff;

/// <summary>
/// Convenience helpers for consuming an <see cref="ApiDiffResult"/>: CI exit codes, counts and filtering.
/// </summary>
public static class ApiDiffResultExtensions
{
    /// <summary>Exit code for a clean run: no failing breaking change and the declared version is compatible.</summary>
    private const int ExitSuccess = 0;

    /// <summary>Exit code when unsuppressed breaking changes must fail the run.</summary>
    private const int ExitBreakingChanges = 1;

    /// <summary>Exit code when the declared version does not satisfy the required SemVer bump.</summary>
    private const int ExitVersionMismatch = 2;

    /// <summary>
    /// Maps the result to a process exit code for use as a CI gate.
    /// </summary>
    /// <param name="result">The comparison result to evaluate.</param>
    /// <param name="options">The options the comparison was run with; <see cref="ApiDiffOptions.FailOnBreaking"/> is consulted here.</param>
    /// <returns>
    /// <c>1</c> when <paramref name="options"/> has <see cref="ApiDiffOptions.FailOnBreaking"/> set and
    /// <paramref name="result"/> has unsuppressed breaking changes; otherwise <c>2</c> when
    /// <see cref="ApiDiffResult.IsCompatibleWithDeclaredVersion"/> is <see langword="false"/>; otherwise <c>0</c>.
    /// Breaking changes take precedence over a version mismatch when both apply.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="result"/> or <paramref name="options"/> is <see langword="null"/>.</exception>
    public static int ToExitCode(this ApiDiffResult result, ApiDiffOptions options)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(options);

        if (options.FailOnBreaking && result.HasBreakingChanges)
        {
            return ExitBreakingChanges;
        }

        if (!result.IsCompatibleWithDeclaredVersion)
        {
            return ExitVersionMismatch;
        }

        return ExitSuccess;
    }

    /// <summary>
    /// Counts the changes in the result by kind, severity and suppression state.
    /// </summary>
    /// <param name="result">The comparison result to summarize.</param>
    /// <returns>
    /// An <see cref="ApiDiffSummary"/>. <c>Added</c>, <c>Removed</c> and <c>Modified</c> count every change of that kind,
    /// including suppressed ones. <c>Breaking</c> and <c>Additive</c> count only unsuppressed changes of that severity.
    /// <c>Suppressed</c> counts changes with <see cref="ApiChange.IsSuppressed"/> set.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="result"/> is <see langword="null"/>.</exception>
    public static ApiDiffSummary Summarize(this ApiDiffResult result)
    {
        ArgumentNullException.ThrowIfNull(result);

        var changes = result.Changes;

        return new ApiDiffSummary(
            Added: changes.Count(c => c.Kind == ApiChangeKind.Added),
            Removed: changes.Count(c => c.Kind == ApiChangeKind.Removed),
            Modified: changes.Count(c => c.Kind == ApiChangeKind.Modified),
            Breaking: changes.Count(c => c.Severity == ChangeSeverity.Breaking && !c.IsSuppressed),
            Additive: changes.Count(c => c.Severity == ChangeSeverity.Additive && !c.IsSuppressed),
            Suppressed: changes.Count(c => c.IsSuppressed));
    }

    /// <summary>
    /// Returns the changes of a given kind, ordered by member signature.
    /// </summary>
    /// <param name="result">The comparison result to filter.</param>
    /// <param name="kind">The kind of change to select.</param>
    /// <returns>
    /// The matching changes, including suppressed ones, sorted by <see cref="ApiChange.Member"/> using ordinal comparison.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="result"/> is <see langword="null"/>.</exception>
    public static IEnumerable<ApiChange> ByKind(this ApiDiffResult result, ApiChangeKind kind)
    {
        ArgumentNullException.ThrowIfNull(result);

        return result.Changes
            .Where(c => c.Kind == kind)
            .OrderBy(c => c.Member, StringComparer.Ordinal);
    }
}

/// <summary>Aggregate counts of the changes in an <see cref="ApiDiffResult"/>.</summary>
/// <param name="Added">Number of members that exist only in the candidate.</param>
/// <param name="Removed">Number of members that exist only in the baseline.</param>
/// <param name="Modified">Number of members whose shape differs between the baseline and candidate.</param>
/// <param name="Breaking">Number of unsuppressed breaking changes.</param>
/// <param name="Additive">Number of unsuppressed additive changes.</param>
/// <param name="Suppressed">Number of changes accepted via the suppression file.</param>
public sealed record ApiDiffSummary(
    int Added,
    int Removed,
    int Modified,
    int Breaking,
    int Additive,
    int Suppressed);
