using System.Text.Json;
using System.Text.Json.Serialization;

namespace DotnetApiDiff;

/// <summary>
/// Serializes an <see cref="ApiDiffResult"/> into the machine-readable JSON report.
/// </summary>
/// <remarks>
/// The report is a summary-oriented DTO, not a dump of <see cref="ApiDiffResult"/>: the full
/// <see cref="ApiSurface"/> dictionaries are omitted. Changes are sorted by member signature
/// (ordinal) so that successive reports diff cleanly.
/// </remarks>
public sealed class JsonReportWriter
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() },
    };

    /// <summary>Serializes the result to an indented JSON string.</summary>
    /// <param name="result">The comparison result to report.</param>
    /// <returns>The JSON report.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="result"/> is <see langword="null"/>.</exception>
    public string Write(ApiDiffResult result)
    {
        ArgumentNullException.ThrowIfNull(result);

        return JsonSerializer.Serialize(ToReport(result), SerializerOptions);
    }

    /// <summary>Serializes the result as indented JSON into a stream.</summary>
    /// <param name="result">The comparison result to report.</param>
    /// <param name="destination">The stream to write the JSON report to. It is not disposed.</param>
    /// <param name="cancellationToken">A token to cancel the write.</param>
    /// <returns>A task that completes when the report has been written.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="result"/> or <paramref name="destination"/> is <see langword="null"/>.</exception>
    public Task WriteAsync(ApiDiffResult result, Stream destination, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(destination);

        return JsonSerializer.SerializeAsync(destination, ToReport(result), SerializerOptions, cancellationToken);
    }

    private static ReportDto ToReport(ApiDiffResult result)
    {
        IReadOnlyList<ChangeDto> changes = result.Changes
            .OrderBy(c => c.Member, StringComparer.Ordinal)
            .Select(c => new ChangeDto(
                c.Kind.ToString(),
                c.Member,
                c.Severity.ToString(),
                c.Rationale,
                c.IsSuppressed))
            .ToList();

        return new ReportDto(
            new SurfaceDto(result.Baseline.AssemblyName, result.Baseline.AssemblyVersion.ToString(), result.Baseline.Members.Count),
            new SurfaceDto(result.Candidate.AssemblyName, result.Candidate.AssemblyVersion.ToString(), result.Candidate.Members.Count),
            result.RequiredBump.ToString(),
            result.IsCompatibleWithDeclaredVersion,
            result.HasBreakingChanges,
            new SummaryDto(
                Added: changes.Count(c => c.Kind == nameof(ApiChangeKind.Added)),
                Removed: changes.Count(c => c.Kind == nameof(ApiChangeKind.Removed)),
                Modified: changes.Count(c => c.Kind == nameof(ApiChangeKind.Modified)),
                Breaking: result.BreakingChanges.Count(),
                Suppressed: changes.Count(c => c.IsSuppressed)),
            changes);
    }

    private sealed record ReportDto(
        SurfaceDto Baseline,
        SurfaceDto Candidate,
        string RequiredBump,
        bool IsCompatibleWithDeclaredVersion,
        bool HasBreakingChanges,
        SummaryDto Summary,
        IReadOnlyList<ChangeDto> Changes);

    private sealed record SurfaceDto(string AssemblyName, string AssemblyVersion, int MemberCount);

    private sealed record SummaryDto(int Added, int Removed, int Modified, int Breaking, int Suppressed);

    private sealed record ChangeDto(string Kind, string Member, string Severity, string Rationale, bool IsSuppressed);
}
