using System.Net;
using DotnetApiDiff;

namespace DotnetApiDiff.Tests;

public sealed class NuGetPackageResolverPathSafetyTests : IDisposable
{
    private readonly string _cacheDirectory;
    private readonly CountingHandler _handler = new();
    private readonly HttpClient _httpClient;

    public NuGetPackageResolverPathSafetyTests()
    {
        _cacheDirectory = Path.Combine(Path.GetTempPath(), "dotnet-api-diff-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_cacheDirectory);
        _httpClient = new HttpClient(_handler);
    }

    public static TheoryData<string> UnsafePackageIds => new()
    {
        "..",
        "../evil",
        "a/b",
        "a\\b",
        "/etc/cron.d",
        "C:evil",
        "a..b",
        ".hidden",
        new string('a', 101),
    };

    [Theory]
    [MemberData(nameof(UnsafePackageIds))]
    public async Task ResolveAssemblyPathAsync_UnsafePackageId_ThrowsBeforeAnyRequest(string packageId)
    {
        var resolver = new NuGetPackageResolver(_httpClient, _cacheDirectory);

        ArgumentException ex = await Assert.ThrowsAsync<ArgumentException>(
            () => resolver.ResolveAssemblyPathAsync(ApiSource.FromNuGet(packageId, "1.0.0")));

        Assert.Equal("source", ex.ParamName);
        Assert.Equal(0, _handler.CallCount);
        Assert.Empty(Directory.EnumerateFileSystemEntries(_cacheDirectory));
    }

    [Theory]
    [InlineData("..")]
    [InlineData("1.0.0/../..")]
    [InlineData("1.0.0\\x")]
    [InlineData("1 0")]
    [InlineData("1.0.0%2f")]
    public async Task ResolveAssemblyPathAsync_UnsafeVersion_ThrowsBeforeAnyRequest(string version)
    {
        var resolver = new NuGetPackageResolver(_httpClient, _cacheDirectory);

        ArgumentException ex = await Assert.ThrowsAsync<ArgumentException>(
            () => resolver.ResolveAssemblyPathAsync(ApiSource.FromNuGet("Newtonsoft.Json", version)));

        Assert.Equal("source", ex.ParamName);
        Assert.Equal(0, _handler.CallCount);
        Assert.Empty(Directory.EnumerateFileSystemEntries(_cacheDirectory));
    }

    [Theory]
    [InlineData("Newtonsoft.Json", "13.0.3")]
    [InlineData("My_Pkg-2", "1.0.0-beta.1+build.5")]
    [InlineData("a", "1.0")]
    public async Task ResolveAssemblyPathAsync_ValidIdAndVersion_ReachesFeed(string packageId, string version)
    {
        var resolver = new NuGetPackageResolver(_httpClient, _cacheDirectory);

        await Assert.ThrowsAsync<HttpRequestException>(
            () => resolver.ResolveAssemblyPathAsync(
                ApiSource.FromNuGet(packageId, version, "https://feed.invalid/v3/index.json")));

        Assert.True(_handler.CallCount >= 1);
    }

    public void Dispose()
    {
        _httpClient.Dispose();
        if (Directory.Exists(_cacheDirectory))
        {
            Directory.Delete(_cacheDirectory, recursive: true);
        }
    }

    private sealed class CountingHandler : HttpMessageHandler
    {
        public int CallCount { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            CallCount++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
        }
    }
}
