namespace DotnetApiDiff;

/// <summary>
/// Default <see cref="IApiDiffEngine"/> that wires together an extractor, a comparer and a classifier.
/// </summary>
public sealed class ApiDiffEngine : IApiDiffEngine
{
    private readonly IApiSurfaceExtractor _extractor;
    private readonly IApiComparer _comparer;
    private readonly IBreakingChangeClassifier _classifier;

    /// <summary>Initializes a new instance with the default metadata-based extractor, comparer and SemVer classifier.</summary>
    public ApiDiffEngine()
        : this(new MetadataApiSurfaceExtractor(), new ApiComparer(), new SemVerBreakingChangeClassifier())
    {
    }

    /// <summary>Initializes a new instance with custom pipeline components.</summary>
    public ApiDiffEngine(IApiSurfaceExtractor extractor, IApiComparer comparer, IBreakingChangeClassifier classifier)
    {
        _extractor = extractor ?? throw new ArgumentNullException(nameof(extractor));
        _comparer = comparer ?? throw new ArgumentNullException(nameof(comparer));
        _classifier = classifier ?? throw new ArgumentNullException(nameof(classifier));
    }

    /// <inheritdoc />
    public Task<ApiDiffResult> CompareAsync(ApiDiffOptions options, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        throw new NotImplementedException();
    }
}

/// <summary>Reads a public API surface using <c>System.Reflection.Metadata</c> without loading the assembly.</summary>
public sealed class MetadataApiSurfaceExtractor : IApiSurfaceExtractor
{
    /// <inheritdoc />
    public Task<ApiSurface> ExtractAsync(ApiSource source, ApiDiffOptions options, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(options);
        throw new NotImplementedException();
    }
}

/// <summary>Default signature-keyed comparer.</summary>
public sealed class ApiComparer : IApiComparer
{
    /// <inheritdoc />
    public IReadOnlyList<ApiChange> Compare(ApiSurface baseline, ApiSurface candidate)
    {
        ArgumentNullException.ThrowIfNull(baseline);
        ArgumentNullException.ThrowIfNull(candidate);
        throw new NotImplementedException();
    }
}

/// <summary>Classifier implementing SemVer 2.0 rules for .NET public APIs.</summary>
public sealed class SemVerBreakingChangeClassifier : IBreakingChangeClassifier
{
    /// <inheritdoc />
    public ApiChange Classify(ApiChange change, ApiSurface baseline, ApiSurface candidate, ApiDiffOptions options)
    {
        ArgumentNullException.ThrowIfNull(change);
        throw new NotImplementedException();
    }

    /// <inheritdoc />
    public SemVerBump ComputeRequiredBump(IEnumerable<ApiChange> changes)
    {
        ArgumentNullException.ThrowIfNull(changes);
        throw new NotImplementedException();
    }
}
