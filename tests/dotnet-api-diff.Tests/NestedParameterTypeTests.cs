using DotnetApiDiff;
using DotnetApiDiff.Tests.NestedParamFixtures;

namespace DotnetApiDiff.Tests;

public sealed class NestedParameterTypeTests
{
    private const string DispatcherType = "DotnetApiDiff.Tests.NestedParamFixtures.Dispatcher";

    [Fact]
    public async Task ExtractAsync_OverloadsDifferingByNestedType_BothPresent()
    {
        var surface = await ExtractAsync();

        Assert.True(surface.Members.ContainsKey($"M:{DispatcherType}.Run(DotnetApiDiff.Tests.NestedParamFixtures.First+Options)"));
        Assert.True(surface.Members.ContainsKey($"M:{DispatcherType}.Run(DotnetApiDiff.Tests.NestedParamFixtures.Second+Options)"));
    }

    [Fact]
    public async Task ExtractAsync_DeeplyNestedParameter_UsesPlusChain()
    {
        var surface = await ExtractAsync();

        Assert.True(surface.Members.ContainsKey($"M:{DispatcherType}.Walk(DotnetApiDiff.Tests.NestedParamFixtures.Second+Options+Deep)"));
    }

    [Fact]
    public async Task ExtractAsync_NestedTypeFromAnotherAssembly_IncludesDeclaringType()
    {
        var surface = await ExtractAsync();

        Assert.True(surface.Members.ContainsKey($"M:{DispatcherType}.Open(System.Environment+SpecialFolder)"));
    }

    [Fact]
    public async Task ExtractAsync_TopLevelParameter_Unchanged()
    {
        var surface = await ExtractAsync();

        Assert.True(surface.Members.ContainsKey($"M:{DispatcherType}.Plain(System.String)"));
    }

    private static Task<ApiSurface> ExtractAsync()
    {
        var source = ApiSource.FromFile(typeof(Dispatcher).Assembly.Location);
        return new MetadataApiSurfaceExtractor().ExtractAsync(source, new ApiDiffOptions { Baseline = source, Candidate = source });
    }
}
