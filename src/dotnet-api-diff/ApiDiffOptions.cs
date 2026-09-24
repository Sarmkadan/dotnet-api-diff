namespace DotnetApiDiff;

/// <summary>
/// Configuration for a single API comparison run.
/// </summary>
public sealed class ApiDiffOptions
{
    /// <summary>Gets or sets the baseline (previously released) assembly.</summary>
    public required ApiSource Baseline { get; init; }

    /// <summary>Gets or sets the candidate (new) assembly to compare against the baseline.</summary>
    public required ApiSource Candidate { get; init; }

    /// <summary>
    /// Gets or sets the version the candidate claims to be (e.g. <c>2.4.0</c>).
    /// When set, the result reports whether that version is compatible with the detected changes.
    /// </summary>
    public string? DeclaredVersion { get; init; }

    /// <summary>Gets or sets a path to a JSON suppression file listing accepted breaking changes.</summary>
    public string? SuppressionsFile { get; init; }

    /// <summary>Gets or sets a value indicating whether the engine should treat unaccepted breaking changes as a failure.</summary>
    public bool FailOnBreaking { get; init; } = true;

    /// <summary>Gets or sets a value indicating whether members marked <c>[Obsolete]</c> in the baseline may be removed without a major bump.</summary>
    public bool AllowRemovingObsoleteMembers { get; init; }

    /// <summary>Gets or sets a value indicating whether types in namespaces ending with <c>.Internal</c> are excluded from the comparison.</summary>
    public bool IgnoreInternalNamespaces { get; init; } = true;

    /// <summary>Gets or sets an optional directory used to cache downloaded NuGet packages.</summary>
    public string? PackageCacheDirectory { get; init; }
}
