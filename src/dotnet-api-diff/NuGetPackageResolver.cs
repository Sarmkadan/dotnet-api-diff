using System.IO.Compression;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace DotnetApiDiff;

/// <summary>
/// Resolves a <see cref="ApiSourceKind.NuGet"/> source to a managed assembly on disk.
/// Downloads the <c>.nupkg</c> from a v3 feed into a cache directory and extracts the package's
/// assembly that matches the package id, so it can be read by the surface extractor.
/// </summary>
public sealed partial class NuGetPackageResolver
{
    private const int MaxServiceIndexBytes = 1024 * 1024;

    // Ranks are family * FamilyStride - version, so a lower rank wins and families never overlap (versions stay below FamilyStride).
    private const int FamilyStride = 1_000_000;

    private enum FrameworkFamily
    {
        Modern = 0,
        NetCoreApp = 1,
        NetStandard = 2,
        NetFramework = 3,
        Unknown = 4,
        LibRoot = 5,
    }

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
    /// <exception cref="ArgumentException">
    /// The package id or version is malformed (path separators, <c>..</c>, or characters outside the NuGet grammar), or the cache path would resolve outside the cache directory. Thrown before any request is sent.
    /// </exception>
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

        ValidatePackageId(packageId);
        ValidateVersion(version);
        string packageDirectory = CombineCachePath(_cacheDirectory, packageId, version);

        string baseAddress = await GetPackageBaseAddressAsync(source.Path, cancellationToken);
        string nupkgPath = await EnsurePackageDownloadedAsync(baseAddress, packageId, version, packageDirectory, cancellationToken);

        return ExtractAssembly(nupkgPath, packageDirectory, packageId, version);
    }

    private async Task<string> GetPackageBaseAddressAsync(string serviceIndexUrl, CancellationToken cancellationToken)
    {
        string redactedUrl = RedactUrl(serviceIndexUrl);

        using HttpResponseMessage response = await _httpClient.GetAsync(
            serviceIndexUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();

        byte[] body = await ReadServiceIndexBodyAsync(response, redactedUrl, cancellationToken);
        using JsonDocument document = ParseServiceIndex(body, redactedUrl);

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
                    idElement.GetString() is { Length: > 0 } baseAddress &&
                    IsAbsoluteHttpUri(baseAddress))
                {
                    return baseAddress.EndsWith('/') ? baseAddress : baseAddress + "/";
                }
            }
        }

        throw new InvalidOperationException(
            $"The service index '{redactedUrl}' does not advertise a PackageBaseAddress/3.0.0 resource.");
    }

    private static async Task<byte[]> ReadServiceIndexBodyAsync(
        HttpResponseMessage response,
        string redactedUrl,
        CancellationToken cancellationToken)
    {
        await using Stream content = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var buffer = new MemoryStream();
        byte[] chunk = new byte[8192];

        int read;
        while ((read = await content.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (buffer.Length + read > MaxServiceIndexBytes)
            {
                throw new InvalidOperationException($"The service index '{redactedUrl}' is larger than 1 MB.");
            }

            buffer.Write(chunk, 0, read);
        }

        return buffer.ToArray();
    }

    private static JsonDocument ParseServiceIndex(byte[] body, string redactedUrl)
    {
        try
        {
            return JsonDocument.Parse(body);
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException($"The service index '{redactedUrl}' did not return valid JSON.", ex);
        }
    }

    private static bool IsAbsoluteHttpUri(string value) =>
        Uri.TryCreate(value, UriKind.Absolute, out Uri? uri) &&
        (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

    /// <summary>
    /// Reduces a URL to scheme, host, non-default port and path so that user info, query and fragment
    /// (which often carry credentials) never reach exception messages or logs.
    /// </summary>
    private static string RedactUrl(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? uri))
        {
            return "<invalid url>";
        }

        return uri.GetComponents(UriComponents.SchemeAndServer | UriComponents.Path, UriFormat.SafeUnescaped);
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
        // Entry layout is lib/{tfm}/{file}; an entry directly under lib/ has no target-framework folder and ranks last.
        string[] segments = entryPath.Split('/');
        if (segments.Length <= 2)
        {
            return (int)FrameworkFamily.LibRoot * FamilyStride;
        }

        string folder = segments[1];
        (FrameworkFamily family, int version) = ParseTargetFramework(folder);

        // A platform suffix (e.g. -windows) sorts directly after the same TFM without one.
        int platformRank = folder.Contains('-') ? 1 : 0;
        return (int)family * FamilyStride - version + platformRank;
    }

    private static (FrameworkFamily Family, int Version) ParseTargetFramework(string folder)
    {
        Match dotted = DottedTargetFrameworkPattern().Match(folder);
        if (dotted.Success)
        {
            int major = int.Parse(dotted.Groups["major"].Value);
            int minor = int.Parse(dotted.Groups["minor"].Value);
            int version = major * 1000 + minor;
            string family = dotted.Groups["family"].Value;

            if (string.Equals(family, "netcoreapp", StringComparison.OrdinalIgnoreCase))
            {
                return (FrameworkFamily.NetCoreApp, version);
            }

            if (string.Equals(family, "netstandard", StringComparison.OrdinalIgnoreCase))
            {
                return (FrameworkFamily.NetStandard, version);
            }

            return major >= 5 ? (FrameworkFamily.Modern, version) : (FrameworkFamily.Unknown, 0);
        }

        // .NET Framework folders encode the version in digits: net48 is 4.8, net462 is 4.6.2.
        Match legacy = LegacyFrameworkPattern().Match(folder);
        if (legacy.Success)
        {
            string digits = legacy.Groups["digits"].Value;
            int patch = digits.Length == 3 ? digits[2] - '0' : 0;
            int version = (digits[0] - '0') * 10000 + (digits[1] - '0') * 100 + patch;
            return (FrameworkFamily.NetFramework, version);
        }

        return (FrameworkFamily.Unknown, 0);
    }

    /// <summary>Matches a dotted TFM folder such as <c>net8.0</c>, <c>netstandard2.0</c> or <c>netcoreapp3.1</c>, with an optional platform suffix.</summary>
    /// <returns>The compiled pattern.</returns>
    [GeneratedRegex(@"^(?<family>netcoreapp|netstandard|net)(?<major>[0-9]{1,3})\.(?<minor>[0-9]{1,3})(?:-.*)?\z", RegexOptions.IgnoreCase)]
    private static partial Regex DottedTargetFrameworkPattern();

    /// <summary>Matches a .NET Framework TFM folder such as <c>net462</c> or <c>net48</c>, with an optional platform suffix.</summary>
    /// <returns>The compiled pattern.</returns>
    [GeneratedRegex(@"^net(?<digits>[0-9]{2,3})(?:-.*)?\z", RegexOptions.IgnoreCase)]
    private static partial Regex LegacyFrameworkPattern();

    /// <summary>Matches a NuGet package id: 1-100 characters, starting with a letter, digit or underscore.</summary>
    /// <returns>The compiled pattern.</returns>
    [GeneratedRegex(@"^[A-Za-z0-9_][A-Za-z0-9._-]{0,99}\z")]
    private static partial Regex PackageIdPattern();

    /// <summary>Matches a NuGet version string: 1-128 characters, starting with a letter or digit.</summary>
    /// <returns>The compiled pattern.</returns>
    [GeneratedRegex(@"^[0-9A-Za-z][0-9A-Za-z.+-]{0,127}\z")]
    private static partial Regex VersionPattern();

    private static void ValidatePackageId(string packageId)
    {
        if (!PackageIdPattern().IsMatch(packageId) || packageId.Contains("..", StringComparison.Ordinal))
        {
            throw new ArgumentException($"'{packageId}' is not a valid NuGet package id.", "source");
        }
    }

    private static void ValidateVersion(string version)
    {
        if (!VersionPattern().IsMatch(version) || version.Contains("..", StringComparison.Ordinal))
        {
            throw new ArgumentException($"'{version}' is not a valid NuGet package version.", "source");
        }
    }

    private static string CombineCachePath(string cacheDirectory, string packageId, string version)
    {
        string packageDirectory = Path.Combine(cacheDirectory, packageId, version);

        string root = Path.GetFullPath(cacheDirectory);
        string rootPrefix = Path.EndsInDirectorySeparator(root) ? root : root + Path.DirectorySeparatorChar;
        if (!Path.GetFullPath(packageDirectory).StartsWith(rootPrefix, StringComparison.Ordinal))
        {
            throw new ArgumentException(
                $"Package '{packageId}' {version} would be cached outside the cache directory.", "source");
        }

        return packageDirectory;
    }
}
