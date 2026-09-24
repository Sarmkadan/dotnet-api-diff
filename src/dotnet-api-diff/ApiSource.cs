namespace DotnetApiDiff;

/// <summary>
/// Describes where an assembly version comes from: a NuGet package or a local file.
/// </summary>
public sealed record ApiSource
{
    private ApiSource(ApiSourceKind kind, string path, string? packageId, string? version)
    {
        Kind = kind;
        Path = path;
        PackageId = packageId;
        Version = version;
    }

    /// <summary>Gets the kind of source.</summary>
    public ApiSourceKind Kind { get; }

    /// <summary>Gets the file path (for <see cref="ApiSourceKind.File"/>) or the feed URL (for <see cref="ApiSourceKind.NuGet"/>).</summary>
    public string Path { get; }

    /// <summary>Gets the NuGet package identifier, or <see langword="null"/> for file sources.</summary>
    public string? PackageId { get; }

    /// <summary>Gets the NuGet package version, or <see langword="null"/> for file sources.</summary>
    public string? Version { get; }

    /// <summary>Creates a source pointing at a local assembly file.</summary>
    /// <param name="assemblyPath">Path to a managed <c>.dll</c>.</param>
    public static ApiSource FromFile(string assemblyPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(assemblyPath);
        return new ApiSource(ApiSourceKind.File, assemblyPath, packageId: null, version: null);
    }

    /// <summary>Creates a source pointing at a specific NuGet package version.</summary>
    /// <param name="packageId">The package identifier.</param>
    /// <param name="version">The exact package version.</param>
    /// <param name="feedUrl">The feed to resolve from; defaults to nuget.org.</param>
    public static ApiSource FromNuGet(string packageId, string version, string feedUrl = "https://api.nuget.org/v3/index.json")
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(packageId);
        ArgumentException.ThrowIfNullOrWhiteSpace(version);
        ArgumentException.ThrowIfNullOrWhiteSpace(feedUrl);
        return new ApiSource(ApiSourceKind.NuGet, feedUrl, packageId, version);
    }
}

/// <summary>The kind of <see cref="ApiSource"/>.</summary>
public enum ApiSourceKind
{
    /// <summary>A local assembly file.</summary>
    File,

    /// <summary>A package resolved from a NuGet feed.</summary>
    NuGet,
}
