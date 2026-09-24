namespace DotnetApiDiff;

/// <summary>Produces the structural difference between two API surfaces.</summary>
public interface IApiComparer
{
    /// <summary>
    /// Compares two surfaces and returns raw changes with <see cref="ChangeSeverity.None"/> severity;
    /// severity is assigned later by an <see cref="IBreakingChangeClassifier"/>.
    /// </summary>
    IReadOnlyList<ApiChange> Compare(ApiSurface baseline, ApiSurface candidate);
}
