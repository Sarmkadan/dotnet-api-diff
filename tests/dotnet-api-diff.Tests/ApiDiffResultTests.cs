using DotnetApiDiff;

namespace DotnetApiDiff.Tests;

public sealed class ApiDiffResultTests
{
    private const string DisposeMember = "M:Acme.Sdk.Client.Dispose()";

    private static ApiSurface CreateSurface() =>
        new("Lib", new Version(1, 2, 3), new Dictionary<string, ApiMember>());

    private static ApiDiffResult CreateResult(IReadOnlyList<ApiChange> changes) =>
        new(CreateSurface(), CreateSurface(), changes, SemVerBump.Minor, true);

    private static ApiChange Additive(string member = "M:Acme.Sdk.Client.GetStatus()") =>
        new(ApiChangeKind.Added, member, ChangeSeverity.Additive, "added");

    private static ApiChange None(string member = "M:Acme.Sdk.Client.Connect()") =>
        new(ApiChangeKind.Modified, member, ChangeSeverity.None, "obsolete message changed");

    private static ApiChange Breaking(string member = DisposeMember, bool suppressed = false) =>
        new(ApiChangeKind.Removed, member, ChangeSeverity.Breaking, "removed", suppressed);

    [Fact]
    public void BreakingChanges_MixedSeverities_ReturnsOnlyBreaking()
    {
        var breaking = Breaking();
        var result = CreateResult([Additive(), None(), breaking]);

        Assert.Equal([breaking], result.BreakingChanges);
    }

    [Fact]
    public void BreakingChanges_SuppressedBreaking_IsExcluded()
    {
        var result = CreateResult([Breaking(suppressed: true)]);

        Assert.Empty(result.BreakingChanges);
    }

    [Fact]
    public void HasBreakingChanges_NoChanges_ReturnsFalse()
    {
        var result = CreateResult([]);

        Assert.False(result.HasBreakingChanges);
    }

    [Fact]
    public void HasBreakingChanges_OnlySuppressedBreaking_ReturnsFalse()
    {
        var result = CreateResult([Breaking(suppressed: true)]);

        Assert.False(result.HasBreakingChanges);
    }

    [Fact]
    public void HasBreakingChanges_OneUnsuppressedBreaking_ReturnsTrue()
    {
        var result = CreateResult([Additive(), Breaking()]);

        Assert.True(result.HasBreakingChanges);
    }

    [Fact]
    public void Record_WithExpression_KeepsOtherProperties()
    {
        var original = CreateResult([Additive()]);

        var bumped = original with { RequiredBump = SemVerBump.Major };

        Assert.Equal(SemVerBump.Major, bumped.RequiredBump);
        Assert.Same(original.Changes, bumped.Changes);
        Assert.Same(original.Baseline, bumped.Baseline);
    }

    [Fact]
    public void Record_Equality_SameValues_AreEqual()
    {
        // Surfaces are shared too: their Members dictionaries compare by reference.
        var baseline = CreateSurface();
        var candidate = CreateSurface();
        var changes = new List<ApiChange> { Breaking() };
        var first = new ApiDiffResult(baseline, candidate, changes, SemVerBump.Major, true);
        var second = new ApiDiffResult(baseline, candidate, changes, SemVerBump.Major, true);

        Assert.Equal(first, second);
    }
}
