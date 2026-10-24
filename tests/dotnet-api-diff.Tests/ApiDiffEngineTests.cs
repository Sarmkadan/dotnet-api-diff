using DotnetApiDiff;

namespace DotnetApiDiff.Tests;

public sealed class ApiDiffEngineTests
{
    private const string BaselinePath = "baseline.dll";
    private const string CandidatePath = "candidate.dll";
    private const string RemovedSignature = "M:Acme.Sdk.Client.Disconnect()";
    private const string AddedSignature = "M:Acme.Sdk.Client.Connect(System.String)";

    [Fact]
    public void Ctor_NullExtractor_ThrowsArgumentNullException()
    {
        var ex = Assert.Throws<ArgumentNullException>(() =>
            new ApiDiffEngine(null!, new FakeComparer(), new FakeClassifier()));

        Assert.Equal("extractor", ex.ParamName);
    }

    [Fact]
    public void Ctor_NullComparer_ThrowsArgumentNullException()
    {
        var ex = Assert.Throws<ArgumentNullException>(() =>
            new ApiDiffEngine(new FakeExtractor(), null!, new FakeClassifier()));

        Assert.Equal("comparer", ex.ParamName);
    }

    [Fact]
    public void Ctor_NullClassifier_ThrowsArgumentNullException()
    {
        var ex = Assert.Throws<ArgumentNullException>(() =>
            new ApiDiffEngine(new FakeExtractor(), new FakeComparer(), null!));

        Assert.Equal("classifier", ex.ParamName);
    }

    [Fact]
    public async Task CompareAsync_NullOptions_ThrowsArgumentNullException()
    {
        var engine = CreateEngine(new FakeExtractor(), new FakeComparer(), new FakeClassifier());

        var ex = await Assert.ThrowsAsync<ArgumentNullException>(() => engine.CompareAsync(null!));

        Assert.Equal("options", ex.ParamName);
    }

    [Fact]
    public async Task CompareAsync_ExtractsBothSources_PassesToComparer()
    {
        var baseline = Surface(new Version(2, 3, 0));
        var candidate = Surface(new Version(2, 4, 0));
        var extractor = new FakeExtractor(
            (BaselinePath, baseline),
            (CandidatePath, candidate));
        var comparer = new FakeComparer();
        var engine = CreateEngine(extractor, comparer, new FakeClassifier());

        await engine.CompareAsync(Options());

        Assert.Equal(new[] { BaselinePath, CandidatePath }, extractor.RequestedPaths.OrderBy(p => p, StringComparer.Ordinal));
        Assert.Same(baseline, comparer.LastBaseline);
        Assert.Same(candidate, comparer.LastCandidate);
    }

    [Fact]
    public async Task CompareAsync_ClassifiesEveryChange()
    {
        var comparer = new FakeComparer(
            new ApiChange(ApiChangeKind.Added, AddedSignature, ChangeSeverity.None, string.Empty),
            new ApiChange(ApiChangeKind.Removed, RemovedSignature, ChangeSeverity.None, string.Empty));
        var classifier = new FakeClassifier();
        var engine = CreateEngine(DefaultExtractor(), comparer, classifier);

        var result = await engine.CompareAsync(Options());

        Assert.Equal(2, classifier.ClassifiedCount);
        Assert.Collection(
            result.Changes,
            change =>
            {
                Assert.Equal(AddedSignature, change.Member);
                Assert.Equal(ChangeSeverity.Additive, change.Severity);
            },
            change =>
            {
                Assert.Equal(RemovedSignature, change.Member);
                Assert.Equal(ChangeSeverity.Breaking, change.Severity);
            });
    }

    [Fact]
    public async Task CompareAsync_NoDeclaredVersion_IsCompatibleTrue()
    {
        var comparer = new FakeComparer(
            new ApiChange(ApiChangeKind.Removed, RemovedSignature, ChangeSeverity.None, string.Empty));
        var engine = CreateEngine(DefaultExtractor(), comparer, new FakeClassifier());

        var result = await engine.CompareAsync(Options(declaredVersion: null));

        Assert.Equal(SemVerBump.Major, result.RequiredBump);
        Assert.True(result.IsCompatibleWithDeclaredVersion);
    }

    [Fact]
    public async Task CompareAsync_BreakingWithSamePatchVersion_IsCompatibleFalse()
    {
        var comparer = new FakeComparer(
            new ApiChange(ApiChangeKind.Removed, RemovedSignature, ChangeSeverity.None, string.Empty));
        var engine = CreateEngine(DefaultExtractor(baselineVersion: new Version(2, 3, 0)), comparer, new FakeClassifier());

        var result = await engine.CompareAsync(Options(declaredVersion: "2.3.1"));

        Assert.Equal(SemVerBump.Major, result.RequiredBump);
        Assert.False(result.IsCompatibleWithDeclaredVersion);
    }

    [Fact]
    public async Task CompareAsync_BreakingWithMajorBump_IsCompatibleTrue()
    {
        var comparer = new FakeComparer(
            new ApiChange(ApiChangeKind.Removed, RemovedSignature, ChangeSeverity.None, string.Empty));
        var engine = CreateEngine(DefaultExtractor(baselineVersion: new Version(2, 3, 0)), comparer, new FakeClassifier());

        var result = await engine.CompareAsync(Options(declaredVersion: "3.0.0"));

        Assert.Equal(SemVerBump.Major, result.RequiredBump);
        Assert.True(result.IsCompatibleWithDeclaredVersion);
    }

    [Fact]
    public async Task CompareAsync_BreakingChanges_DoesNotThrow()
    {
        var comparer = new FakeComparer(
            new ApiChange(ApiChangeKind.Removed, RemovedSignature, ChangeSeverity.None, string.Empty));
        var engine = CreateEngine(DefaultExtractor(), comparer, new FakeClassifier());

        var result = await engine.CompareAsync(Options());

        Assert.True(result.HasBreakingChanges);
    }

    private static ApiDiffEngine CreateEngine(IApiSurfaceExtractor extractor, IApiComparer comparer, IBreakingChangeClassifier classifier) =>
        new(extractor, comparer, classifier);

    private static FakeExtractor DefaultExtractor(Version? baselineVersion = null) =>
        new(
            (BaselinePath, Surface(baselineVersion ?? new Version(2, 3, 0))),
            (CandidatePath, Surface(new Version(2, 4, 0))));

    private static ApiSurface Surface(Version version) =>
        new("Acme.Sdk", version, new Dictionary<string, ApiMember>());

    private static ApiDiffOptions Options(string? declaredVersion = null) => new()
    {
        Baseline = ApiSource.FromFile(BaselinePath),
        Candidate = ApiSource.FromFile(CandidatePath),
        DeclaredVersion = declaredVersion,
    };

    /// <summary>Returns a fixed surface per <see cref="ApiSource.Path"/> and records the paths it was asked for.</summary>
    private sealed class FakeExtractor : IApiSurfaceExtractor
    {
        private readonly Dictionary<string, ApiSurface> _surfaces;
        private readonly List<string> _requestedPaths = new();

        public FakeExtractor(params (string Path, ApiSurface Surface)[] surfaces)
        {
            _surfaces = surfaces.ToDictionary(entry => entry.Path, entry => entry.Surface, StringComparer.Ordinal);
        }

        public IReadOnlyList<string> RequestedPaths => _requestedPaths;

        public Task<ApiSurface> ExtractAsync(ApiSource source, ApiDiffOptions options, CancellationToken cancellationToken = default)
        {
            _requestedPaths.Add(source.Path);
            return Task.FromResult(_surfaces[source.Path]);
        }
    }

    /// <summary>Returns a fixed list of raw changes and records the surfaces it was given.</summary>
    private sealed class FakeComparer : IApiComparer
    {
        private readonly IReadOnlyList<ApiChange> _changes;

        public FakeComparer(params ApiChange[] changes)
        {
            _changes = changes;
        }

        public ApiSurface? LastBaseline { get; private set; }

        public ApiSurface? LastCandidate { get; private set; }

        public IReadOnlyList<ApiChange> Compare(ApiSurface baseline, ApiSurface candidate)
        {
            LastBaseline = baseline;
            LastCandidate = candidate;
            return _changes;
        }
    }

    /// <summary>Maps Added to Additive and Removed to Breaking; computes the bump with SemVer rules.</summary>
    private sealed class FakeClassifier : IBreakingChangeClassifier
    {
        public int ClassifiedCount { get; private set; }

        public ApiChange Classify(ApiChange change, ApiSurface baseline, ApiSurface candidate, ApiDiffOptions options)
        {
            ClassifiedCount++;
            return change with
            {
                Severity = change.Kind switch
                {
                    ApiChangeKind.Added => ChangeSeverity.Additive,
                    ApiChangeKind.Removed => ChangeSeverity.Breaking,
                    _ => ChangeSeverity.None,
                },
            };
        }

        public SemVerBump ComputeRequiredBump(IEnumerable<ApiChange> changes)
        {
            var active = changes.Where(change => !change.IsSuppressed).ToList();
            if (active.Any(change => change.Severity == ChangeSeverity.Breaking))
            {
                return SemVerBump.Major;
            }

            if (active.Any(change => change.Severity == ChangeSeverity.Additive))
            {
                return SemVerBump.Minor;
            }

            return active.Count == 0 ? SemVerBump.None : SemVerBump.Patch;
        }
    }
}
