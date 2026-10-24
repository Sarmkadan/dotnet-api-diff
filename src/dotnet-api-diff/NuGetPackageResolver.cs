using System.IO.Compression;
using System.Text.Json;

namespace DotnetApiDiff;

/// <summary>
/// Resolves a <see cref="ApiSourceKind.NuGet"/> source to a managed assembly on disk.
/// Downloads the <c>.nupkg</c> from a v3 feed into a cache directory and extracts the package's
/// assembly that matches the package id, so it can be read by the surface extractor.
/// </summary>
public sealed class NuGetPackageResolver
{
    private static readonly string[] PreferredTargetFrameworks =
    [
        "net8.0",
        "net6.0",
        "netstandard2.1",
        "netstandard2.0",
    ];

    private readonly HttpClient _httpClient;
    private readonly string _cacheDirectory;

    /// <summary>Initializes a new instance of the <see cref="NuGetPackageResolver"/> class.</summary>
    /// <param name="httpClient">The client used to query the feed and download packages.</param>
    /// <param name="cacheDirectory">
    /// Directory where downloaded packages are cached. Defaults to <c>dotnet-api-diff/packages</c> under the system temp path.
    /// </param>
    public NuGetPackageResolver(HttpClient httpClient, string? cacheDirectory = null)
    {
        ArgumentNullException.ThrowIfNull(httpClient);

        if (cacheDirectory is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(cacheDirectory);
        }

        _httpClient = httpClient;
        _cacheDirectory = cacheDirectory ?? Path.Combine(Path.GetTempPath(), "dotnet-api-diff", "packages");
    }

    /// <summary>
    /// Downloads (or reuses the cached) NuGet package described by <paramref name="source"/> and extracts its assembly.
    /// </summary>
    /// <param name="source">A source of kind <see cref="ApiSourceKind.NuGet"/> with a package id and version.</param>
    /// <param name="cancellationToken">A token to cancel the feed query and download.</param>
    /// <returns>The full path of the extracted <c>{PackageId}.dll</c>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">The source is not a NuGet source or lacks a package id or version.</exception>
    /// <exception cref="HttpRequestException">The feed or the package could not be fetched (for example, a 404).</exception>
    /// <exception cref="InvalidOperationException">
    /// The feed does not advertise a package base address, or the package has no matching assembly under <c>lib/</c>.
    /// </exception>
    public async Task<string> ResolveAssemblyPathAsync(ApiSource source, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);

        if (source.Kind != ApiSourceKind.NuGet)
        {
            throw new ArgumentException($"Expected a {ApiSourceKind.NuGet} source but got {source.Kind}.", nameof(source));
        }

        if (source.PackageId is null || source.Version is null)
        {
            throw new ArgumentException("NuGet source must specify both a package id and a version.", nameof(source));
        }

        string packageId = source.PackageId;
        string version = source.Version;

        string baseAddress = await GetPackageBaseAddressAsync(source.Path, cancellationToken);
        string packageDirectory = Path.Combine(_cacheDirectory, packageId, version);
        string nupkgPath = await EnsurePackageDownloadedAsync(baseAddress, packageId, version, packageDirectory, cancellationToken);

        return ExtractAssembly(nupkgPath, packageDirectory, packageId, version);
    }

    private async Task<string> GetPackageBaseAddressAsync(string serviceIndexUrl, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _httpClient.GetAsync(serviceIndexUrl, cancellationToken);
        response.EnsureSuccessStatusCode();

        string json = await response.Content.ReadAsStringAsync(cancellationToken);
        using JsonDocument document = JsonDocument.Parse(json);

        if (document.RootElement.TryGetProperty("resources", out JsonElement resources) &&
            resources.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement resource in resources.EnumerateArray())
            {
                if (!resource.TryGetProperty("@type", out JsonElement typeElement) ||
                    typeElement.ValueKind != JsonValueKind.String)
                {
                    continue;
                }

                string? type = typeElement.GetString();
                if (type is null || !type.StartsWith("PackageBaseAddress/3.0.0", StringComparison.Ordinal))
                {
                    continue;
                }

                if (resource.TryGetProperty("@id", out JsonElement idElement) &&
                    idElement.ValueKind == JsonValueKind.String &&
                    idElement.GetString() is { Length: > 0 } baseAddress)
                {
                    return baseAddress.EndsWith('/') ? baseAddress : baseAddress + "/";
                }
            }
        }

        throw new InvalidOperationException(
            $"The service index '{serviceIndexUrl}' does not advertise a PackageBaseAddress/3.0.0 resource.");
    }

    private async Task<string> EnsurePackageDownloadedAsync(
        string baseAddress,
        string packageId,
        string version,
        string packageDirectory,
        CancellationToken cancellationToken)
    {
        string nupkgPath = Path.Combine(packageDirectory, "package.nupkg");
        if (File.Exists(nupkgPath))
        {
            return nupkgPath;
        }

        string lowerId = packageId.ToLowerInvariant();
        string lowerVersion = version.ToLowerInvariant();
        string url = $"{baseAddress}{lowerId}/{lowerVersion}/{lowerId}.{lowerVersion}.nupkg";

        Directory.CreateDirectory(packageDirectory);

        // Download to a temporary file and move it into place, so an interrupted download never leaves a truncated cache entry.
        string tempPath = nupkgPath + ".download";
        try
        {
            using HttpResponseMessage response = await _httpClient.GetAsync(
                url, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            response.EnsureSuccessStatusCode();

            await using Stream content = await response.Content.ReadAsStreamAsync(cancellationToken);
            await using FileStream target = File.Create(tempPath);
            await content.CopyToAsync(target, cancellationToken);
        }
        catch
        {
            if (File.Exists(tempPath))
            {
                File.Delete(tempPath);
            }

            throw;
        }

        File.Move(tempPath, nupkgPath, overwrite: true);
        return nupkgPath;
    }

    private static string ExtractAssembly(string nupkgPath, string packageDirectory, string packageId, string version)
    {
        string assemblyName = $"{packageId}.dll";

        using ZipArchive archive = ZipFile.OpenRead(nupkgPath);
        ZipArchiveEntry? entry = archive.Entries
            .Where(e => IsLibAssembly(e.FullName, e.Name, assemblyName))
            .OrderBy(e => GetFrameworkRank(e.FullName))
            .FirstOrDefault();

        if (entry is null)
        {
            throw new InvalidOperationException(
                $"Package '{packageId}' {version} does not contain an assembly named '{assemblyName}' under 'lib/'.");
        }

        string extractedPath = Path.Combine(packageDirectory, entry.Name);
        entry.ExtractToFile(extractedPath, overwrite: true);
        return extractedPath;
    }

    private static bool IsLibAssembly(string entryPath, string fileName, string assemblyName) =>
        entryPath.StartsWith("lib/", StringComparison.OrdinalIgnoreCase) &&
        string.Equals(fileName, assemblyName, StringComparison.OrdinalIgnoreCase);

    private static int GetFrameworkRank(string entryPath)
    {
        // Entry layout is lib/{tfm}/{file}; anything not directly under a target-framework folder ranks last.
        string[] segments = entryPath.Split('/');
        string framework = segments.Length > 2 ? segments[1] : string.Empty;

        int index = Array.FindIndex(
            PreferredTargetFrameworks,
            tfm => string.Equals(tfm, framework, StringComparison.OrdinalIgnoreCase));

        return index >= 0 ? index : PreferredTargetFrameworks.Length;
    }
}
