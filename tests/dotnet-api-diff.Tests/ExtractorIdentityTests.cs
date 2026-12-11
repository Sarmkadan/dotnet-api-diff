using DotnetApiDiff;
using DotnetApiDiff.Tests.IdentityFixtures;
using DotnetApiDiff.Tests.IdentityFixtures.Internal.Helpers;

namespace DotnetApiDiff.Tests;

public sealed class ExtractorIdentityTests
{
    private const string ConverterNamespace = "DotnetApiDiff.Tests.IdentityFixtures.Converter";

    [Fact]
    public async Task ExtractAsync_GenericAndNonGenericOverload_BothPresent()
    {
        var surface = await ExtractAsync(new ApiDiffOptions { Baseline = FixtureSource(), Candidate = FixtureSource() });

        Assert.True(surface.Members.ContainsKey($"M:{ConverterNamespace}.Convert``1(System.String)"));
        Assert.True(surface.Members.ContainsKey($"M:{ConverterNamespace}.Convert(System.String)"));
    }

    [Fact]
    public async Task ExtractAsync_IndexerOverloads_KeyedByParameterTypes()
    {
        var surface = await ExtractAsync(new ApiDiffOptions { Baseline = FixtureSource(), Candidate = FixtureSource() });

        Assert.True(surface.Members.ContainsKey($"P:{ConverterNamespace}.Item(System.Int32)"));
        Assert.True(surface.Members.ContainsKey($"P:{ConverterNamespace}.Item(System.String)"));
        Assert.False(surface.Members.ContainsKey($"P:{ConverterNamespace}.Item"));
    }

    [Fact]
    public async Task ExtractAsync_PlainProperty_HasNoParameterList()
    {
        var surface = await ExtractAsync(new ApiDiffOptions { Baseline = FixtureSource(), Candidate = FixtureSource() });

        Assert.True(surface.Members.ContainsKey($"P:{ConverterNamespace}.Name"));
    }

    [Fact]
    public async Task ExtractAsync_PublicTypeNestedInInternalType_IsExcluded()
    {
        var surface = await ExtractAsync(new ApiDiffOptions { Baseline = FixtureSource(), Candidate = FixtureSource() });

        Assert.DoesNotContain(surface.Members.Keys, key => key.Contains("Hidden+Leaked", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ExtractAsync_NamespaceWithInternalInTheMiddle_ExcludedByDefault()
    {
        var surface = await ExtractAsync(new ApiDiffOptions { Baseline = FixtureSource(), Candidate = FixtureSource() });

        Assert.False(surface.Members.ContainsKey($"T:{typeof(Util).FullName}"));
    }

    [Fact]
    public async Task ExtractAsync_NamespaceWithInternalInTheMiddle_IncludedWhenIgnoreInternalNamespacesFalse()
    {
        var surface = await ExtractAsync(new ApiDiffOptions
        {
            Baseline = FixtureSource(),
            Candidate = FixtureSource(),
            IgnoreInternalNamespaces = false,
        });

        Assert.True(surface.Members.ContainsKey($"T:{typeof(Util).FullName}"));
    }

    private static ApiSource FixtureSource() => ApiSource.FromFile(typeof(Converter).Assembly.Location);

    private static Task<ApiSurface> ExtractAsync(ApiDiffOptions options) =>
        new MetadataApiSurfaceExtractor().ExtractAsync(options.Baseline, options);
}
