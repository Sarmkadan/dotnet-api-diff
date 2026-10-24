using DotnetApiDiff;

namespace DotnetApiDiff.Tests;

public sealed class ApiComparerTests
{
    private const string ConnectSignature = "M:Acme.Sdk.Client.Connect(System.String)";
    private const string ClientSignature = "T:Acme.Sdk.Client";
    private const string DisconnectSignature = "M:Acme.Sdk.Client.Disconnect()";

    private static ApiMember Method(
        string signature = ConnectSignature,
        bool isObsolete = false) =>
        new(signature, ApiMemberKind.Method, "Acme.Sdk.Client", isObsolete);

    private static ApiSurface Surface(params ApiMember[] members)
    {
        var dict = members.ToDictionary(member => member.Signature, member => member);
        return new ApiSurface("Lib", new Version(1, 0, 0), dict);
    }

    [Fact]
    public void Compare_IdenticalSurfaces_ReturnsEmpty()
    {
        var comparer = new ApiComparer();
        var baseline = Surface(
            new ApiMember(ClientSignature, ApiMemberKind.Type, "Acme.Sdk.Client", false),
            Method());
        var candidate = Surface(
            new ApiMember(ClientSignature, ApiMemberKind.Type, "Acme.Sdk.Client", false),
            Method());

        var changes = comparer.Compare(baseline, candidate);

        Assert.Empty(changes);
    }

    [Fact]
    public void Compare_MemberOnlyInCandidate_ReportsAdded()
    {
        var comparer = new ApiComparer();
        var baseline = Surface(Method());
        var candidate = Surface(Method(), Method(DisconnectSignature));

        var changes = comparer.Compare(baseline, candidate);

        var change = Assert.Single(changes);
        Assert.Equal(ApiChangeKind.Added, change.Kind);
        Assert.Equal(DisconnectSignature, change.Member);
    }

    [Fact]
    public void Compare_MemberOnlyInBaseline_ReportsRemoved()
    {
        var comparer = new ApiComparer();
        var baseline = Surface(Method(), Method(DisconnectSignature));
        var candidate = Surface(Method());

        var changes = comparer.Compare(baseline, candidate);

        var change = Assert.Single(changes);
        Assert.Equal(ApiChangeKind.Removed, change.Kind);
        Assert.Equal(DisconnectSignature, change.Member);
    }

    [Fact]
    public void Compare_SameSignatureObsoleteFlagFlipped_ReportsModified()
    {
        var comparer = new ApiComparer();
        var baseline = Surface(Method(isObsolete: false));
        var candidate = Surface(Method(isObsolete: true));

        var changes = comparer.Compare(baseline, candidate);

        var change = Assert.Single(changes);
        Assert.Equal(ApiChangeKind.Modified, change.Kind);
        Assert.Equal(ConnectSignature, change.Member);
    }

    [Fact]
    public void Compare_AnyChange_SeverityIsNone()
    {
        var comparer = new ApiComparer();
        var baseline = Surface(Method(isObsolete: false), Method(DisconnectSignature));
        var candidate = Surface(Method(isObsolete: true), Method("M:Acme.Sdk.Client.Ping()"));

        var changes = comparer.Compare(baseline, candidate);

        Assert.Equal(3, changes.Count);
        Assert.All(changes, change => Assert.Equal(ChangeSeverity.None, change.Severity));
        Assert.All(changes, change => Assert.Equal(string.Empty, change.Rationale));
    }

    [Fact]
    public void Compare_MultipleChanges_SortedByMemberOrdinal()
    {
        var comparer = new ApiComparer();
        var baseline = Surface(
            Method(DisconnectSignature),
            Method(ConnectSignature, isObsolete: false));
        var candidate = Surface(
            Method("M:Acme.Sdk.Client.Ping()"),
            Method(ConnectSignature, isObsolete: true),
            new ApiMember(ClientSignature, ApiMemberKind.Type, "Acme.Sdk.Client", false));

        var changes = comparer.Compare(baseline, candidate);

        var members = changes.Select(change => change.Member).ToList();
        var expected = members.OrderBy(member => member, StringComparer.Ordinal).ToList();
        Assert.Equal(expected, members);
        Assert.Equal(
            new[] { ConnectSignature, DisconnectSignature, "M:Acme.Sdk.Client.Ping()", ClientSignature },
            members);
    }

    [Fact]
    public void Compare_NullBaseline_ThrowsArgumentNullException()
    {
        var comparer = new ApiComparer();
        var candidate = Surface(Method());

        var ex = Assert.Throws<ArgumentNullException>(() => comparer.Compare(null!, candidate));

        Assert.Equal("baseline", ex.ParamName);
    }
}
