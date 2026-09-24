namespace DotnetApiDiff;

/// <summary>Entry point: runs the full extract, compare, classify pipeline.</summary>
public interface IApiDiffEngine
{
    /// <summary>Runs a comparison according to <paramref name="options"/>.</summary>
    /// <param name="options">What to compare and how.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The classified result; never throws for breaking changes - inspect <see cref="ApiDiffResult.HasBreakingChanges"/>.</returns>
    Task<ApiDiffResult> CompareAsync(ApiDiffOptions options, CancellationToken cancellationToken = default);
}
