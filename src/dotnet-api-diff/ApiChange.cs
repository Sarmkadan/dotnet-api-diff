namespace DotnetApiDiff;

/// <summary>A single difference between the baseline and candidate API surfaces.</summary>
/// <param name="Kind">What happened to the member.</param>
/// <param name="Member">Canonical signature of the affected member.</param>
/// <param name="Severity">SemVer impact assigned by the classifier.</param>
/// <param name="Rationale">Human-readable explanation of why the change has this severity.</param>
/// <param name="IsSuppressed">Whether the change was accepted via the suppression file.</param>
public sealed record ApiChange(
    ApiChangeKind Kind,
    string Member,
    ChangeSeverity Severity,
    string Rationale,
    bool IsSuppressed = false);

/// <summary>What happened to a member between two versions.</summary>
public enum ApiChangeKind
{
    /// <summary>The member exists only in the candidate.</summary>
    Added,

    /// <summary>The member exists only in the baseline.</summary>
    Removed,

    /// <summary>The member exists in both but its shape (signature, accessibility, virtuality, nullability) differs.</summary>
    Modified,
}

/// <summary>SemVer impact of a change.</summary>
public enum ChangeSeverity
{
    /// <summary>No observable impact on consumers (e.g. an <c>[Obsolete]</c> message text changed).</summary>
    None,

    /// <summary>Purely additive; requires a minor bump.</summary>
    Additive,

    /// <summary>Breaks existing consumers; requires a major bump.</summary>
    Breaking,
}

/// <summary>Minimum SemVer component that must be incremented.</summary>
public enum SemVerBump
{
    /// <summary>No public API change at all.</summary>
    None,

    /// <summary>Patch bump is enough.</summary>
    Patch,

    /// <summary>Minor bump required.</summary>
    Minor,

    /// <summary>Major bump required.</summary>
    Major,
}
