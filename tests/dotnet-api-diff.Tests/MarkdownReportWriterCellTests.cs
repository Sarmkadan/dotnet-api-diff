using DotnetApiDiff;

namespace DotnetApiDiff.Tests;

public sealed class MarkdownReportWriterCellTests
{
    private const string PlainMember = "M:Acme.Client.Run()";
    private const string GenericMember = "T:Acme.Repository`1";
    private const string DoubleBacktickMember = "M:Acme.Map.To``1(!!0)";
    private const string PipeMember = "M:A.B(X|Y)";

    private static string Write(ApiChange change)
    {
        var surface = new ApiSurface("Acme.Sdk", new Version(1, 0, 0), new Dictionary<string, ApiMember>());
        var result = new ApiDiffResult(surface, surface, new[] { change }, SemVerBump.Major, true);
        return new MarkdownReportWriter().Write(result);
    }

    private static string[] Cells(string report)
    {
        string row = report.Split('\n')
            .Where(line => line.StartsWith("| ", StringComparison.Ordinal))
            .Skip(2) // header and separator
            .Single();

        return row[2..^2].Split(" | ");
    }

    [Fact]
    public void Write_PlainMember_UsesSingleBackticks()
    {
        string report = Write(new ApiChange(ApiChangeKind.Removed, PlainMember, ChangeSeverity.Breaking, "r"));

        Assert.Contains("| Breaking | Removed | `M:Acme.Client.Run()` | r |", report);
    }

    [Fact]
    public void Write_GenericTypeMember_UsesDoubleBackticksWithPadding()
    {
        string report = Write(new ApiChange(ApiChangeKind.Removed, GenericMember, ChangeSeverity.Breaking, "r"));

        Assert.Equal("`` T:Acme.Repository`1 ``", Cells(report)[2]);
    }

    [Fact]
    public void Write_MemberWithDoubleBacktick_UsesTripleBackticks()
    {
        string report = Write(new ApiChange(ApiChangeKind.Removed, DoubleBacktickMember, ChangeSeverity.Breaking, "r"));

        Assert.Equal("``` M:Acme.Map.To``1(!!0) ```", Cells(report)[2]);
    }

    [Fact]
    public void Write_MemberWithPipe_IsEscaped()
    {
        string report = Write(new ApiChange(ApiChangeKind.Removed, PipeMember, ChangeSeverity.Breaking, "r"));

        Assert.Contains("X\\|Y", report);
    }

    [Fact]
    public void Write_RationaleWithAngleBrackets_IsHtmlEscaped()
    {
        string report = Write(new ApiChange(
            ApiChangeKind.Modified, PlainMember, ChangeSeverity.Breaking, "Use IFoo<T> & co"));

        Assert.Equal("Use IFoo&lt;T&gt; &amp; co", Cells(report)[3]);
    }

    [Fact]
    public void Write_RationaleWithNewline_BecomesSingleLine()
    {
        string report = Write(new ApiChange(ApiChangeKind.Modified, PlainMember, ChangeSeverity.Breaking, "a\r\nb"));

        Assert.Equal("a b", Cells(report)[3]);

        int rowCount = report.Split('\n').Count(line => line.StartsWith("| ", StringComparison.Ordinal));
        Assert.Equal(3, rowCount);
    }

    [Fact]
    public void Write_SuppressedGenericMember_StrikesThroughCodeSpan()
    {
        string report = Write(new ApiChange(
            ApiChangeKind.Removed, GenericMember, ChangeSeverity.Breaking, "r", IsSuppressed: true));

        string cell = Cells(report)[2];
        Assert.StartsWith("~~``", cell, StringComparison.Ordinal);
        Assert.EndsWith("``~~", cell, StringComparison.Ordinal);
        Assert.EndsWith(" (suppressed)", Cells(report)[3], StringComparison.Ordinal);
    }
}
