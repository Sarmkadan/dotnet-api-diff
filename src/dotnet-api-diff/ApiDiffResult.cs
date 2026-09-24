namespace DotnetApiDiff;

/// <summary>Outcome of an API comparison run.</summary>
/// <param name="Baseline">Surface extracted from the baseline source.</param>
/// <param name="Candidate">Surface extracted from the candidate source.</param>
/// <param name="Changes">All detected changes, including suppressed ones.</param>
/// <param name="RequiredBump">Minimum SemVer bump implied by the unsuppressed changes.</param>
/// <param name="IsCompatibleWithDeclaredVersion">
/// Whether <see cref="ApiDiffOptions.DeclaredVersion"/> satisfies <paramref name="RequiredBump"/>;
/// <see langword="true"/> when no declared version was supplied.
/// </param>
public sealed record ApiDiffResult(
    ApiSurface Baseline,
    ApiSurface Candidate,
    IReadOnlyList<ApiChange> Changes,
    SemVerBump RequiredBump,
    bool IsCompatibleWithDeclaredVersion)
{
    /// <summary>Gets the unsuppressed breaking changes.</summary>
    public IEnumerable<ApiChange> BreakingChanges =>
        Changes.Where(c => c.Severity == ChangeSeverity.Breaking && !c.IsSuppressed);

    /// <summary>Gets a value indicating whether any unsuppressed breaking change exists.</summary>
    public bool HasBreakingChanges => BreakingChanges.Any();
}
