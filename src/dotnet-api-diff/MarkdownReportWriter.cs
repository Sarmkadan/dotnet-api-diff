using System.Text;

namespace DotnetApiDiff;

/// <summary>
/// Renders an <see cref="ApiDiffResult"/> as the human-readable Markdown report posted as a PR comment.
/// </summary>
/// <remarks>
/// The report starts with a title and verdict, followed by a table of changes sorted by severity
/// (breaking, additive, none) and then by member signature (ordinal). Suppressed changes stay in the
/// table, struck through and marked <c>(suppressed)</c>, so reviewers can see what was accepted.
/// Lines are always terminated with <c>\n</c>, regardless of the host operating system.
/// </remarks>
public sealed class MarkdownReportWriter
{
    private const string NoChangesMessage = "_No public API changes detected._";
    private const string NoBreakingMessage = ":white_check_mark: No unaccepted breaking changes.";
    private const string SuppressedMarker = " (suppressed)";

    /// <summary>Renders the result as a Markdown report.</summary>
    /// <param name="result">The comparison result to report.</param>
    /// <returns>The Markdown report, using <c>\n</c> line endings.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="result"/> is <see langword="null"/>.</exception>
    public string Write(ApiDiffResult result)
    {
        ArgumentNullException.ThrowIfNull(result);

        var builder = new StringBuilder();

        builder.Append("## API diff: ")
            .Append(result.Baseline.AssemblyName).Append(' ')
            .Append(result.Baseline.AssemblyVersion).Append(" -> ")
            .Append(result.Candidate.AssemblyVersion).Append('\n')
            .Append('\n');

        builder.Append("**Required bump:** ").Append(result.RequiredBump).Append('\n');
        builder.Append(result.HasBreakingChanges
            ? $":x: {result.BreakingChanges.Count()} unaccepted breaking change(s).\n"
            : NoBreakingMessage + "\n");
        builder.Append('\n');

        if (result.Changes.Count == 0)
        {
            builder.Append(NoChangesMessage).Append('\n');
            return builder.ToString();
        }

        builder.Append("| Severity | Kind | Member | Rationale |\n");
        builder.Append("| --- | --- | --- | --- |\n");

        IEnumerable<ApiChange> sorted = result.Changes
            .OrderBy(c => SeverityRank(c.Severity))
            .ThenBy(c => c.Member, StringComparer.Ordinal);

        foreach (ApiChange change in sorted)
        {
            AppendRow(builder, change);
        }

        return builder.ToString();
    }

    private static void AppendRow(StringBuilder builder, ApiChange change)
    {
        string member = $"`{EscapeCell(change.Member)}`";
        string rationale = EscapeCell(change.Rationale);

        if (change.IsSuppressed)
        {
            member = $"~~{member}~~";
            rationale += SuppressedMarker;
        }

        builder.Append("| ")
            .Append(change.Severity).Append(" | ")
            .Append(change.Kind).Append(" | ")
            .Append(member).Append(" | ")
            .Append(rationale).Append(" |\n");
    }

    private static int SeverityRank(ChangeSeverity severity) => severity switch
    {
        ChangeSeverity.Breaking => 0,
        ChangeSeverity.Additive => 1,
        _ => 2,
    };

    private static string EscapeCell(string text) =>
        text.Replace("|", "\\|", StringComparison.Ordinal)
            .Replace("\r\n", " ", StringComparison.Ordinal)
            .Replace('\n', ' ')
            .Replace('\r', ' ');
}
