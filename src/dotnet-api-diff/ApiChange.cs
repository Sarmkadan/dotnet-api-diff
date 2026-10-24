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
    bool IsSuppressed = false)
{
    // Field initializers read the primary-constructor parameters, so construction is validated.
    // The init accessors validate again, so `with` expressions are validated as well.
    private ApiChangeKind _kind = ValidateKind(Kind);
    private string _member = ValidateMember(Member);
    private ChangeSeverity _severity = ValidateSeverity(Severity);
    private string _rationale = ValidateRationale(Rationale);

    /// <summary>What happened to the member. Always a defined <see cref="ApiChangeKind"/> value.</summary>
    public ApiChangeKind Kind
    {
        get => _kind;
        init => _kind = ValidateKind(value);
    }

    /// <summary>Canonical signature of the affected member. Never null, empty or whitespace.</summary>
    public string Member
    {
        get => _member;
        init => _member = ValidateMember(value);
    }

    /// <summary>SemVer impact of the change. Always a defined <see cref="ChangeSeverity"/> value.</summary>
    public ChangeSeverity Severity
    {
        get => _severity;
        init => _severity = ValidateSeverity(value);
    }

    /// <summary>
    /// Human-readable explanation of the severity. Never null; empty is allowed because raw changes produced by
    /// <see cref="IApiComparer"/> are not classified yet.
    /// </summary>
    public string Rationale
    {
        get => _rationale;
        init => _rationale = ValidateRationale(value);
    }

    private static ApiChangeKind ValidateKind(ApiChangeKind value)
    {
        if (!Enum.IsDefined(value))
        {
            throw new ArgumentOutOfRangeException("Kind", value, "Kind must be a defined ApiChangeKind value.");
        }

        return value;
    }

    private static string ValidateMember(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, "Member");
        return value;
    }

    private static ChangeSeverity ValidateSeverity(ChangeSeverity value)
    {
        if (!Enum.IsDefined(value))
        {
            throw new ArgumentOutOfRangeException("Severity", value, "Severity must be a defined ChangeSeverity value.");
        }

        return value;
    }

    private static string ValidateRationale(string value)
    {
        ArgumentNullException.ThrowIfNull(value, "Rationale");
        return value;
    }
}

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
