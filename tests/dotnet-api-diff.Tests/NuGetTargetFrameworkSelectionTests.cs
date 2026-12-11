using System.IO.Compression;
using System.Net;
using System.Text;
using DotnetApiDiff;

namespace DotnetApiDiff.Tests;

public sealed class NuGetTargetFrameworkSelectionTests : IDisposable
{
    private const string IndexJson =
        "{\"resources\":[{\"@type\":\"PackageBaseAddress/3.0.0\",\"@id\":\"https://feed.test/flat/\"}]}";

    private readonly string _cacheRoot;

    public NuGetTargetFrameworkSelectionTests()
    {
        _cacheRoot = Path.Combine(Path.GetTempPath(), "dotnet-api-diff-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_cacheRoot);
    }

    [Theory]
    [InlineData(new[] { "net462", "net9.0" }, "net9.0")]
    [InlineData(new[] { "netstandard2.0", "net10.0" }, "net10.0")]
    [InlineData(new[] { "net6.0", "net8.0" }, "net8.0")]
    [InlineData(new[] { "netstandard2.1", "netstandard2.0", "netstandard1.6" }, "netstandard2.1")]
    [InlineData(new[] { "net48", "net462", "net472" }, "net48")]
    [InlineData(new[] { "netcoreapp3.1", "netstandard2.0" }, "netcoreapp3.1")]
    [InlineData(new[] { "net8.0-windows10.0.19041", "net8.0" }, "net8.0")]
    [InlineData(new[] { "net8.0-windows10.0.19041", "net6.0" }, "net8.0-windows10.0.19041")]
    [InlineData(new[] { "NET8.0", "net6.0" }, "NET8.0")]
    [InlineData(new[] { "monoandroid10.0", "netstandard2.0" }, "netstandard2.0")]
    public async Task Resolve_PicksExpectedTargetFramework(string[] entries, string expected)
    {
        string resolved = await ResolveAsync(entries);

        Assert.Equal(expected, resolved);
    }

    [Theory]
    [InlineData(new[] { "net462", "net9.0" }, "net9.0")]
    [InlineData(new[] { "netstandard2.0", "net10.0" }, "net10.0")]
    [InlineData(new[] { "net6.0", "net8.0" }, "net8.0")]
    public async Task Resolve_SameEntriesInReverseOrder_PicksSameFramework(string[] entries, string expected)
    {
        string[] reversed = (string[])entries.Clone();
        Array.Reverse(reversed);

        string resolved = await ResolveAsync(reversed);

        Assert.Equal(expected, resolved);
    }

    public void Dispose()
    {
        if (Directory.Exists(_cacheRoot))
        {
            Directory.Delete(_cacheRoot, recursive: true);
        }
    }

    private async Task<string> ResolveAsync(string[] frameworkFolders)
    {
        using var client = new HttpClient(new PackageFeedHandler(BuildPackage(frameworkFolders)));
        var resolver = new NuGetPackageResolver(client, Path.Combine(_cacheRoot, Guid.NewGuid().ToString("N")));

        string path = await resolver.ResolveAssemblyPathAsync(
            ApiSource.FromNuGet("Acme.Sdk", "1.0.0", "https://feed.test/v3/index.json"));

        return File.ReadAllText(path);
    }

    /// <summary>Builds a nupkg whose <c>lib/{tfm}/Acme.Sdk.dll</c> entries contain their own TFM name as UTF-8.</summary>
    private static byte[] BuildPackage(IEnumerable<string> frameworkFolders)
    {
        using var buffer = new MemoryStream();
        using (var archive = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (string tfm in frameworkFolders)
            {
                ZipArchiveEntry entry = archive.CreateEntry($"lib/{tfm}/Acme.Sdk.dll");
                using Stream stream = entry.Open();
                stream.Write(Encoding.UTF8.GetBytes(tfm));
            }
        }

        return buffer.ToArray();
    }

    private sealed class PackageFeedHandler : HttpMessageHandler
    {
        private const string IndexPath = "/v3/index.json";
        private const string PackagePath = "/flat/acme.sdk/1.0.0/acme.sdk.1.0.0.nupkg";

        private readonly byte[] _package;

        public PackageFeedHandler(byte[] package)
        {
            _package = package;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            string path = request.RequestUri!.AbsolutePath;

            HttpResponseMessage response;
            if (path.Equals(IndexPath, StringComparison.Ordinal))
            {
                response = new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(IndexJson, Encoding.UTF8, "application/json"),
                };
            }
            else if (path.Equals(PackagePath, StringComparison.Ordinal))
            {
                response = new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new ByteArrayContent(_package),
                };
            }
            else
            {
                response = new HttpResponseMessage(HttpStatusCode.NotFound);
            }

            return Task.FromResult(response);
        }
    }
}
