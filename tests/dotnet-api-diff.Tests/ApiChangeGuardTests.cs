using DotnetApiDiff;

namespace DotnetApiDiff.Tests;

public sealed class ApiChangeGuardTests
{
    private const string Member = "M:Acme.Sdk.Client.Connect(System.String)";
    private const string Rationale = "Method was removed.";

    [Fact]
    public void Ctor_NullMember_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() =>
            new ApiChange(ApiChangeKind.Removed, null!, ChangeSeverity.Breaking, Rationale));
    }

    [Fact]
    public void Ctor_WhitespaceMember_ThrowsArgumentException()
    {
        var ex = Assert.Throws<ArgumentException>(() =>
            new ApiChange(ApiChangeKind.Removed, "   ", ChangeSeverity.Breaking, Rationale));

        Assert.Equal("Member", ex.ParamName);
    }

    [Fact]
    public void Ctor_NullRationale_Throws()
    {
        var ex = Assert.Throws<ArgumentNullException>(() =>
            new ApiChange(ApiChangeKind.Removed, Member, ChangeSeverity.Breaking, null!));

        Assert.Equal("Rationale", ex.ParamName);
    }

    [Fact]
    public void Ctor_EmptyRationale_Allowed()
    {
        var change = new ApiChange(ApiChangeKind.Added, Member, ChangeSeverity.None, string.Empty);

        Assert.Equal(string.Empty, change.Rationale);
    }

    [Fact]
    public void Ctor_UndefinedKind_ThrowsArgumentOutOfRange()
    {
        var ex = Assert.Throws<ArgumentOutOfRangeException>(() =>
            new ApiChange((ApiChangeKind)99, Member, ChangeSeverity.Breaking, Rationale));

        Assert.Equal("Kind", ex.ParamName);
    }

    [Fact]
    public void Ctor_UndefinedSeverity_ThrowsArgumentOutOfRange()
    {
        var ex = Assert.Throws<ArgumentOutOfRangeException>(() =>
            new ApiChange(ApiChangeKind.Removed, Member, (ChangeSeverity)99, Rationale));

        Assert.Equal("Severity", ex.ParamName);
    }

    [Fact]
    public void With_ChangingSeverity_Revalidates()
    {
        var change = new ApiChange(ApiChangeKind.Removed, Member, ChangeSeverity.Breaking, Rationale);

        var bumped = change with { Severity = ChangeSeverity.Additive };
        Assert.Equal(ChangeSeverity.Additive, bumped.Severity);

        var ex = Assert.Throws<ArgumentOutOfRangeException>(() => change with { Severity = (ChangeSeverity)99 });
        Assert.Equal("Severity", ex.ParamName);
    }
}
