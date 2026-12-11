using DotnetApiDiff;

namespace DotnetApiDiff.Tests;

public sealed class ApiDiffEngineBaselineVersionTests
{
    private const string CandidatePath = "candidate.dll";
    private const string AddedSignature = "M:Acme.Sdk.Client.Connect(System.String)";

    [Fact]
    public async Task CompareAsync_NuGetBaselineAdditiveChange_PatchDeclared_IsIncompatible()
    {
        var result = await RunAsync(ApiSource.FromNuGet("Acme.Sdk", "2.3.5"), "2.3.6", AddedChange());

        Assert.Equal(SemVerBump.Minor, result.RequiredBump);
        Assert.False(result.IsCompatibleWithDeclaredVersion);
    }

    [Fact]
    public async Task CompareAsync_NuGetBaselineAdditiveChange_MinorDeclared_IsCompatible()
    {
        var result = await RunAsync(ApiSource.FromNuGet("Acme.Sdk", "2.3.5"), "2.4.0", AddedChange());

        Assert.Equal(SemVerBump.Minor, result.RequiredBump);
        Assert.True(result.IsCompatibleWithDeclaredVersion);
    }

    [Fact]
    public async Task CompareAsync_NuGetBaselineNoChanges_DeclaredLowerThanPackage_IsIncompatible()
    {
        var result = await RunAsync(ApiSource.FromNuGet("Acme.Sdk", "2.3.5"), "2.3.4");

        Assert.Equal(SemVerBump.None, result.RequiredBump);
        Assert.False(result.IsCompatibleWithDeclaredVersion);
    }

    [Fact]
    public async Task CompareAsync_NuGetBaselinePrereleaseVersion_UsesCore()
    {
        var result = await RunAsync(ApiSource.FromNuGet("Acme.Sdk", "2.3.5-rc.1"), "2.4.0", AddedChange());

        Assert.Equal(SemVerBump.Minor, result.RequiredBump);
        Assert.True(result.IsCompatibleWithDeclaredVersion);
    }

    [Fact]
    public async Task CompareAsync_NuGetBaselineUnparsableVersion_FallsBackToAssemblyVersion()
    {
        var result = await RunAsync(ApiSource.FromNuGet("Acme.Sdk", "2.3"), "2.0.0");

        Assert.Equal(SemVerBump.None, result.RequiredBump);
        Assert.True(result.IsCompatibleWithDeclaredVersion);
    }

    [Fact]
    public async Task CompareAsync_FileBaseline_StillUsesAssemblyVersion()
    {
        var result = await RunAsync(
            ApiSource.FromFile("baseline.dll"),
            "2.3.1",
            new Version(2, 3, 0, 0),
            AddedChange());

        Assert.Equal(SemVerBump.Minor, result.RequiredBump);
        Assert.False(result.IsCompatibleWithDeclaredVersion);
    }

    private static ApiChange AddedChange() =>
        new(ApiChangeKind.Added, AddedSignature, ChangeSeverity.None, string.Empty);

    private static Task<ApiDiffResult> RunAsync(ApiSource baseline, string? declaredVersion, params ApiChange[] changes) =>
        RunAsync(baseline, declaredVersion, new Version(2, 0, 0, 0), changes);

    private static Task<ApiDiffResult> RunAsync(ApiSource baseline, string? declaredVersion, Version baselineAssemblyVersion, params ApiChange[] changes)
    {
        var extractor = new FakeExtractor(
            (baseline.Path, new ApiSurface("Acme.Sdk", baselineAssemblyVersion, new Dictionary<string, ApiMember>())),
            (CandidatePath, new ApiSurface("Acme.Sdk", new Version(2, 4, 0, 0), new Dictionary<string, ApiMember>())));
        var engine = new ApiDiffEngine(extractor, new FakeComparer(changes), new SemVerBreakingChangeClassifier());
        var options = new ApiDiffOptions
        {
            Baseline = baseline,
            Candidate = ApiSource.FromFile(CandidatePath),
            DeclaredVersion = declaredVersion,
        };

        return engine.CompareAsync(options);
    }

    /// <summary>Returns a fixed surface per <see cref="ApiSource.Path"/>.</summary>
    private sealed class FakeExtractor : IApiSurfaceExtractor
    {
        private readonly Dictionary<string, ApiSurface> _surfaces;

        public FakeExtractor(params (string Path, ApiSurface Surface)[] surfaces)
        {
            _surfaces = surfaces.ToDictionary(entry => entry.Path, entry => entry.Surface, StringComparer.Ordinal);
        }

        public Task<ApiSurface> ExtractAsync(ApiSource source, ApiDiffOptions options, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(_surfaces[source.Path]);
        }
    }

    /// <summary>Returns a fixed list of raw changes.</summary>
    private sealed class FakeComparer : IApiComparer
    {
        private readonly IReadOnlyList<ApiChange> _changes;

        public FakeComparer(IReadOnlyList<ApiChange> changes)
        {
            _changes = changes;
        }

        public IReadOnlyList<ApiChange> Compare(ApiSurface baseline, ApiSurface candidate) => _changes;
    }
}
