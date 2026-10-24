using DotnetApiDiff;

namespace DotnetApiDiff.Tests;

public sealed class ApiDiffResultExtensionsTests
{
    private static readonly ApiSurface EmptySurface =
        new("Acme.Sdk", new Version(1, 0, 0), new Dictionary<string, ApiMember>());

    private static ApiDiffOptions CreateOptions(bool failOnBreaking = true) =>
        new()
        {
            Baseline = ApiSource.FromFile("baseline.dll"),
            Candidate = ApiSource.FromFile("candidate.dll"),
            FailOnBreaking = failOnBreaking,
        };

    private static ApiDiffResult CreateResult(
        IReadOnlyList<ApiChange> changes,
        bool isCompatible = true) =>
        new(EmptySurface, EmptySurface, changes, SemVerBump.Major, isCompatible);

    private static ApiChange Breaking(string member = "M:Acme.Sdk.Client.Connect()", ApiChangeKind kind = ApiChangeKind.Removed, bool suppressed = false) =>
        new(kind, member, ChangeSeverity.Breaking, "removed", suppressed);

    [Fact]
    public void ToExitCode_NoChanges_ReturnsZero()
    {
        var result = CreateResult([]);

        Assert.Equal(0, result.ToExitCode(CreateOptions()));
    }

    [Fact]
    public void ToExitCode_UnsuppressedBreakingAndFailOnBreaking_ReturnsOne()
    {
        var result = CreateResult([Breaking()]);

        Assert.Equal(1, result.ToExitCode(CreateOptions(failOnBreaking: true)));
    }

    [Fact]
    public void ToExitCode_BreakingButFailOnBreakingDisabled_ReturnsZero()
    {
        var result = CreateResult([Breaking()]);

        Assert.Equal(0, result.ToExitCode(CreateOptions(failOnBreaking: false)));
    }

    [Fact]
    public void ToExitCode_OnlySuppressedBreaking_ReturnsZero()
    {
        var result = CreateResult([Breaking(suppressed: true)]);

        Assert.Equal(0, result.ToExitCode(CreateOptions()));
    }

    [Fact]
    public void ToExitCode_VersionMismatchWithoutBreaking_ReturnsTwo()
    {
        var result = CreateResult([], isCompatible: false);

        Assert.Equal(2, result.ToExitCode(CreateOptions()));
    }

    [Fact]
    public void ToExitCode_BreakingAndVersionMismatch_BreakingTakesPrecedence()
    {
        var result = CreateResult([Breaking()], isCompatible: false);

        Assert.Equal(1, result.ToExitCode(CreateOptions(failOnBreaking: true)));
    }

    [Fact]
    public void ToExitCode_BreakingIgnoredAndVersionMismatch_ReturnsTwo()
    {
        var result = CreateResult([Breaking()], isCompatible: false);

        Assert.Equal(2, result.ToExitCode(CreateOptions(failOnBreaking: false)));
    }

    [Fact]
    public void ToExitCode_NullResult_Throws()
    {
        ApiDiffResult result = null!;

        Assert.Throws<ArgumentNullException>(() => result.ToExitCode(CreateOptions()));
    }

    [Fact]
    public void ToExitCode_NullOptions_Throws()
    {
        var result = CreateResult([]);

        Assert.Throws<ArgumentNullException>(() => result.ToExitCode(null!));
    }

    [Fact]
    public void Summarize_MixedChanges_CountsEachBucket()
    {
        var result = CreateResult(
        [
            new ApiChange(ApiChangeKind.Added, "M:A.Add()", ChangeSeverity.Additive, "added"),
            new ApiChange(ApiChangeKind.Added, "M:A.Add2()", ChangeSeverity.Additive, "added", IsSuppressed: true),
            new ApiChange(ApiChangeKind.Removed, "M:A.Remove()", ChangeSeverity.Breaking, "removed"),
            new ApiChange(ApiChangeKind.Removed, "M:A.Remove2()", ChangeSeverity.Breaking, "removed", IsSuppressed: true),
            new ApiChange(ApiChangeKind.Modified, "M:A.Change()", ChangeSeverity.Breaking, "changed"),
            new ApiChange(ApiChangeKind.Modified, "M:A.Note()", ChangeSeverity.None, "obsolete text"),
        ]);

        var summary = result.Summarize();

        Assert.Equal(new ApiDiffSummary(Added: 2, Removed: 2, Modified: 2, Breaking: 2, Additive: 1, Suppressed: 2), summary);
    }

    [Fact]
    public void Summarize_NoChanges_ReturnsAllZero()
    {
        var summary = CreateResult([]).Summarize();

        Assert.Equal(new ApiDiffSummary(0, 0, 0, 0, 0, 0), summary);
    }

    [Fact]
    public void Summarize_NullResult_Throws()
    {
        ApiDiffResult result = null!;

        Assert.Throws<ArgumentNullException>(() => result.Summarize());
    }

    [Fact]
    public void ByKind_MixedKinds_ReturnsOnlyRequestedKindOrderedByMember()
    {
        var result = CreateResult(
        [
            new ApiChange(ApiChangeKind.Added, "M:Z.Last()", ChangeSeverity.Additive, "added"),
            new ApiChange(ApiChangeKind.Removed, "M:M.Gone()", ChangeSeverity.Breaking, "removed"),
            new ApiChange(ApiChangeKind.Added, "M:A.First()", ChangeSeverity.Additive, "added"),
        ]);

        var added = result.ByKind(ApiChangeKind.Added).Select(c => c.Member).ToList();

        Assert.Equal(["M:A.First()", "M:Z.Last()"], added);
    }

    [Fact]
    public void ByKind_NoMatches_ReturnsEmpty()
    {
        var result = CreateResult([Breaking()]);

        Assert.Empty(result.ByKind(ApiChangeKind.Added));
    }

    [Fact]
    public void ByKind_NullResult_Throws()
    {
        ApiDiffResult result = null!;

        Assert.Throws<ArgumentNullException>(() => result.ByKind(ApiChangeKind.Added));
    }
}
