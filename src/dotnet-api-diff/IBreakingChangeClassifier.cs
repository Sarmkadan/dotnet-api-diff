namespace DotnetApiDiff;

/// <summary>Assigns a SemVer severity to each raw <see cref="ApiChange"/>.</summary>
public interface IBreakingChangeClassifier
{
    /// <summary>Returns a copy of <paramref name="change"/> with <see cref="ApiChange.Severity"/> and <see cref="ApiChange.Rationale"/> filled in.</summary>
    /// <param name="change">The raw change from the comparer.</param>
    /// <param name="baseline">Baseline surface, for context such as obsolescence.</param>
    /// <param name="candidate">Candidate surface.</param>
    /// <param name="options">Options that influence classification rules.</param>
    ApiChange Classify(ApiChange change, ApiSurface baseline, ApiSurface candidate, ApiDiffOptions options);

    /// <summary>Computes the minimum bump implied by a set of classified, unsuppressed changes.</summary>
    SemVerBump ComputeRequiredBump(IEnumerable<ApiChange> changes);
}
