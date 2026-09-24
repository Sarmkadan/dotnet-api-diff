namespace DotnetApiDiff;

/// <summary>Extracts the public API surface of an assembly described by an <see cref="ApiSource"/>.</summary>
public interface IApiSurfaceExtractor
{
    /// <summary>Resolves the source (downloading a package if needed) and reads its public surface.</summary>
    /// <param name="source">Where the assembly comes from.</param>
    /// <param name="options">Run options affecting what is included (e.g. internal namespaces).</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task<ApiSurface> ExtractAsync(ApiSource source, ApiDiffOptions options, CancellationToken cancellationToken = default);
}
