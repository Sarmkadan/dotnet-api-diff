using DotnetApiDiff;
using Microsoft.Extensions.DependencyInjection;

namespace DotnetApiDiff.Tests;

public sealed class ServiceCollectionExtensionsTests
{
    [Fact]
    public void AddApiDiff_ResolvesIApiDiffEngine()
    {
        using var provider = new ServiceCollection()
            .AddApiDiff()
            .BuildServiceProvider();

        var engine = provider.GetRequiredService<IApiDiffEngine>();

        Assert.IsType<ApiDiffEngine>(engine);
    }

    [Fact]
    public async Task AddApiDiff_EngineUsesRegisteredComponents()
    {
        var comparer = new RecordingComparer();
        using var provider = new ServiceCollection()
            .AddSingleton<IApiComparer>(comparer)
            .AddApiDiff()
            .BuildServiceProvider();

        Assert.Same(comparer, provider.GetRequiredService<IApiComparer>());

        // Run the resolved engine end to end on an assembly that exists on disk, so the default extractor reads it.
        var assemblyPath = typeof(ApiDiffEngine).Assembly.Location;
        var options = new ApiDiffOptions
        {
            Baseline = ApiSource.FromFile(assemblyPath),
            Candidate = ApiSource.FromFile(assemblyPath),
        };

        await provider.GetRequiredService<IApiDiffEngine>().CompareAsync(options);

        Assert.Equal(1, comparer.CallCount);
    }

    [Fact]
    public void AddApiDiff_CalledTwice_DoesNotDuplicateRegistrations()
    {
        var services = new ServiceCollection();

        services.AddApiDiff();
        var countAfterFirstCall = services.Count;
        services.AddApiDiff();

        Assert.Equal(countAfterFirstCall, services.Count);
        Assert.Single(services, descriptor => descriptor.ServiceType == typeof(IApiSurfaceExtractor));
        Assert.Single(services, descriptor => descriptor.ServiceType == typeof(IApiComparer));
        Assert.Single(services, descriptor => descriptor.ServiceType == typeof(IBreakingChangeClassifier));
        Assert.Single(services, descriptor => descriptor.ServiceType == typeof(IApiDiffEngine));
    }

    [Fact]
    public void AddApiDiff_NullServices_Throws()
    {
        IServiceCollection services = null!;

        var ex = Assert.Throws<ArgumentNullException>(() => services.AddApiDiff());

        Assert.Equal("services", ex.ParamName);
    }

    /// <summary>Returns no changes and counts how many times the engine asked it to compare.</summary>
    private sealed class RecordingComparer : IApiComparer
    {
        public int CallCount { get; private set; }

        public IReadOnlyList<ApiChange> Compare(ApiSurface baseline, ApiSurface candidate)
        {
            CallCount++;
            return Array.Empty<ApiChange>();
        }
    }
}
