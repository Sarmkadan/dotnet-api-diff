using System.Net;
using System.Text;
using System.Text.Json;
using DotnetApiDiff;

namespace DotnetApiDiff.Tests;

public sealed class NuGetServiceIndexTests : IDisposable
{
    private const string CredentialedFeedUrl = "https://user:s3cr3t@feed.test/v3/index.json?token=abc123";
    private const string IndexPath = "/v3/index.json";

    private readonly string _cacheDirectory;

    public NuGetServiceIndexTests()
    {
        _cacheDirectory = Path.Combine(Path.GetTempPath(), "dotnet-api-diff-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_cacheDirectory);
    }

    [Fact]
    public async Task Resolve_IndexWithoutBaseAddress_MessageRedactsCredentials()
    {
        using var client = new HttpClient(new StubHandler(_ => Json("{\"resources\":[]}")));
        var resolver = new NuGetPackageResolver(client, _cacheDirectory);

        InvalidOperationException ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => resolver.ResolveAssemblyPathAsync(ApiSource.FromNuGet("Acme.Sdk", "1.0.0", CredentialedFeedUrl)));

        Assert.Contains("feed.test/v3/index.json", ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("s3cr3t", ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("abc123", ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("user:", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Resolve_IndexIsHtml_ThrowsInvalidOperationWithJsonInner()
    {
        using var client = new HttpClient(new StubHandler(_ => Html("<html>login</html>")));
        var resolver = new NuGetPackageResolver(client, _cacheDirectory);

        InvalidOperationException ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => resolver.ResolveAssemblyPathAsync(ApiSource.FromNuGet("Acme.Sdk", "1.0.0", CredentialedFeedUrl)));

        Assert.Contains("feed.test/v3/index.json", ex.Message, StringComparison.Ordinal);
        Assert.IsAssignableFrom<JsonException>(ex.InnerException);
    }

    [Fact]
    public async Task Resolve_IndexLargerThanLimit_Throws()
    {
        using var client = new HttpClient(new StubHandler(_ => Json(new string(' ', 2 * 1024 * 1024))));
        var resolver = new NuGetPackageResolver(client, _cacheDirectory);

        InvalidOperationException ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => resolver.ResolveAssemblyPathAsync(ApiSource.FromNuGet("Acme.Sdk", "1.0.0", CredentialedFeedUrl)));

        Assert.Contains("1 MB", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Resolve_RelativeBaseAddress_IsIgnored()
    {
        const string index = "{\"resources\":[{\"@type\":\"PackageBaseAddress/3.0.0\",\"@id\":\"flat/\"}]}";
        var handler = new StubHandler(_ => Json(index));
        using var client = new HttpClient(handler);
        var resolver = new NuGetPackageResolver(client, _cacheDirectory);

        InvalidOperationException ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => resolver.ResolveAssemblyPathAsync(ApiSource.FromNuGet("Acme.Sdk", "1.0.0", "https://feed.test/v3/index.json")));

        Assert.Contains("PackageBaseAddress/3.0.0", ex.Message, StringComparison.Ordinal);
        Assert.Single(handler.RequestUrls);
    }

    [Fact]
    public async Task Resolve_BaseAddressWithoutTrailingSlash_RequestsNormalizedUrl()
    {
        const string index = "{\"resources\":[{\"@type\":\"PackageBaseAddress/3.0.0\",\"@id\":\"https://feed.test/flat\"}]}";
        var handler = new StubHandler(request => IsIndex(request) ? Json(index) : NotFound());
        using var client = new HttpClient(handler);
        var resolver = new NuGetPackageResolver(client, _cacheDirectory);

        await Assert.ThrowsAsync<HttpRequestException>(
            () => resolver.ResolveAssemblyPathAsync(ApiSource.FromNuGet("Acme.Sdk", "1.0.0", "https://feed.test/v3/index.json")));

        Assert.Equal("https://feed.test/flat/acme.sdk/1.0.0/acme.sdk.1.0.0.nupkg", handler.RequestUrls[1]);
    }

    [Fact]
    public async Task Resolve_VersionedResourceType_IsAccepted()
    {
        const string index = "{\"resources\":[" +
            "{\"@type\":\"SearchQueryService/3.5.0\",\"@id\":\"https://feed.test/search\"}," +
            "{\"@type\":\"PackageBaseAddress/3.0.0\",\"@id\":\"https://feed.test/flat/\"}]}";
        var handler = new StubHandler(request => IsIndex(request) ? Json(index) : NotFound());
        using var client = new HttpClient(handler);
        var resolver = new NuGetPackageResolver(client, _cacheDirectory);

        await Assert.ThrowsAsync<HttpRequestException>(
            () => resolver.ResolveAssemblyPathAsync(ApiSource.FromNuGet("Acme.Sdk", "1.0.0", "https://feed.test/v3/index.json")));

        Assert.Equal("https://feed.test/flat/acme.sdk/1.0.0/acme.sdk.1.0.0.nupkg", handler.RequestUrls[1]);
    }

    public void Dispose()
    {
        if (Directory.Exists(_cacheDirectory))
        {
            Directory.Delete(_cacheDirectory, recursive: true);
        }
    }

    private static bool IsIndex(HttpRequestMessage request) =>
        request.RequestUri!.AbsolutePath.Equals(IndexPath, StringComparison.Ordinal);

    private static HttpResponseMessage Json(string body) =>
        new(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private static HttpResponseMessage Html(string body) =>
        new(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "text/html") };

    private static HttpResponseMessage NotFound() => new(HttpStatusCode.NotFound);

    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _respond;

        public StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond)
        {
            _respond = respond;
        }

        public List<string> RequestUrls { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestUrls.Add(request.RequestUri!.AbsoluteUri);
            return Task.FromResult(_respond(request));
        }
    }
}
