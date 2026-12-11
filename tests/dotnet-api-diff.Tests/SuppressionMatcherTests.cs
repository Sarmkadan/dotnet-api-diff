using System.Diagnostics;

namespace DotnetApiDiff.Tests;

public sealed class SuppressionMatcherTests
{
    [Theory]
    [InlineData("T:Acme.Legacy.*", "T:Acme.Legacy.Old", true)]
    [InlineData("T:Acme.Legacy.*", "T:Acme.LegacyX.Old", false)]
    [InlineData("*", "M:A.B()", true)]
    [InlineData("M:*.Dispose()", "M:Acme.Client.Dispose()", true)]
    [InlineData("M:*.Dispose()", "M:Acme.Client.Dispose(System.Boolean)", false)]
    [InlineData("M:A.B(*[])", "M:A.B(System.String[])", true)]
    [InlineData("M:A.B(*[])", "M:A.B(System.String)", false)]
    [InlineData("M:A.+B", "M:A.xB", false)]
    [InlineData("T:A**B", "T:AxyzB", true)]
    [InlineData("*a*b", "ab", true)]
    [InlineData("*a*b", "ba", false)]
    [InlineData("T:acme.*", "T:Acme.X", false)]
    public void IsSuppressed_WildcardPatterns(string pattern, string member, bool expected)
    {
        var matcher = CreateMatcher(Entry(pattern));

        Assert.Equal(expected, matcher.IsSuppressed(Change(ApiChangeKind.Removed, member)));
    }

    [Fact]
    public void IsSuppressed_ExactEntry_IsOrdinalCaseSensitive()
    {
        var matcher = CreateMatcher(Entry("T:Acme.Client"));

        Assert.True(matcher.IsSuppressed(Change(ApiChangeKind.Removed, "T:Acme.Client")));
        Assert.False(matcher.IsSuppressed(Change(ApiChangeKind.Removed, "T:acme.client")));
    }

    [Fact]
    public void IsSuppressed_KindFilter_OnlyMatchesThatKind()
    {
        var matcher = CreateMatcher(Entry("M:A.B()", "Removed"));

        Assert.False(matcher.IsSuppressed(Change(ApiChangeKind.Added, "M:A.B()")));
        Assert.True(matcher.IsSuppressed(Change(ApiChangeKind.Removed, "M:A.B()")));
    }

    [Fact]
    public void IsSuppressed_NoKind_MatchesAnyKind()
    {
        var matcher = CreateMatcher(Entry("M:A.B()"));

        Assert.True(matcher.IsSuppressed(Change(ApiChangeKind.Added, "M:A.B()")));
        Assert.True(matcher.IsSuppressed(Change(ApiChangeKind.Removed, "M:A.B()")));
        Assert.True(matcher.IsSuppressed(Change(ApiChangeKind.Modified, "M:A.B()")));
    }

    [Fact]
    public void Apply_MarksOnlyMatchingChanges_PreservesOrderAndCount()
    {
        var matcher = CreateMatcher(Entry("T:Acme.Legacy.*"));
        IReadOnlyList<ApiChange> changes =
        [
            Change(ApiChangeKind.Removed, "T:Acme.Legacy.Old"),
            Change(ApiChangeKind.Removed, "T:Acme.Current"),
            Change(ApiChangeKind.Modified, "T:Acme.Legacy.Other"),
        ];

        IReadOnlyList<ApiChange> result = matcher.Apply(changes);

        Assert.Equal(changes.Count, result.Count);
        Assert.Equal(["T:Acme.Legacy.Old", "T:Acme.Current", "T:Acme.Legacy.Other"], result.Select(change => change.Member));
        Assert.Equal([true, false, true], result.Select(change => change.IsSuppressed));
    }

    [Fact]
    public void Apply_EmptyFile_ReturnsEqualChanges()
    {
        var matcher = new SuppressionMatcher(SuppressionFile.Empty);
        IReadOnlyList<ApiChange> changes =
        [
            Change(ApiChangeKind.Removed, "M:A.B()"),
            Change(ApiChangeKind.Added, "M:A.C()"),
        ];

        IReadOnlyList<ApiChange> result = matcher.Apply(changes);

        Assert.Equal(changes, result);
    }

    [Fact]
    public void Ctor_Null_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new SuppressionMatcher(null!));
    }

    [Fact]
    public void IsSuppressed_PathologicalPattern_CompletesQuickly()
    {
        string pattern = string.Concat(Enumerable.Repeat("*a", 25)) + "*b";
        var matcher = CreateMatcher(Entry(pattern));
        ApiChange change = Change(ApiChangeKind.Removed, new string('a', 5000));

        var stopwatch = Stopwatch.StartNew();
        bool suppressed = matcher.IsSuppressed(change);
        stopwatch.Stop();

        Assert.False(suppressed);
        Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(1), $"Matching took {stopwatch.Elapsed}.");
    }

    private static SuppressionMatcher CreateMatcher(string entryJson)
    {
        return new SuppressionMatcher(SuppressionFile.Parse($"{{\"suppressions\":[{entryJson}]}}"));
    }

    private static string Entry(string member, string? kind = null)
    {
        string kindJson = kind is null ? string.Empty : $", \"kind\": \"{kind}\"";
        return $"{{ \"member\": \"{member}\"{kindJson}, \"justification\": \"test\" }}";
    }

    private static ApiChange Change(ApiChangeKind kind, string member)
    {
        return new ApiChange(kind, member, ChangeSeverity.Breaking, "test");
    }
}
