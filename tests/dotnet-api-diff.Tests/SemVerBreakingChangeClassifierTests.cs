using DotnetApiDiff;

namespace DotnetApiDiff.Tests;

public sealed class SemVerBreakingChangeClassifierTests
{
    private const string ConnectSignature = "M:Acme.Sdk.Client.Connect(System.String)";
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

    private static ApiDiffOptions Options(bool allowRemovingObsoleteMembers = false) => new()
    {
        Baseline = ApiSource.FromFile("a.dll"),
        Candidate = ApiSource.FromFile("b.dll"),
        AllowRemovingObsoleteMembers = allowRemovingObsoleteMembers,
    };

    private static ApiChange Change(
        ApiChangeKind kind,
        ChangeSeverity severity = ChangeSeverity.None,
        bool isSuppressed = false) =>
        new(kind, ConnectSignature, severity, string.Empty, isSuppressed);

    [Fact]
    public void Classify_Added_ReturnsAdditive()
    {
        var classifier = new SemVerBreakingChangeClassifier();
        var baseline = Surface();
        var candidate = Surface(Method(DisconnectSignature));
        var change = new ApiChange(ApiChangeKind.Added, DisconnectSignature, ChangeSeverity.None, string.Empty);

        var result = classifier.Classify(change, baseline, candidate, Options());

        Assert.Equal(ChangeSeverity.Additive, result.Severity);
        Assert.False(string.IsNullOrWhiteSpace(result.Rationale));
    }

    [Fact]
    public void Classify_Removed_ReturnsBreaking()
    {
        var classifier = new SemVerBreakingChangeClassifier();
        var baseline = Surface(Method());
        var candidate = Surface();
        var change = new ApiChange(ApiChangeKind.Removed, ConnectSignature, ChangeSeverity.None, string.Empty);

        var result = classifier.Classify(change, baseline, candidate, Options());

        Assert.Equal(ChangeSeverity.Breaking, result.Severity);
    }

    [Fact]
    public void Classify_RemovedObsoleteWithAllowFlag_ReturnsNone()
    {
        var classifier = new SemVerBreakingChangeClassifier();
        var baseline = Surface(Method(isObsolete: true));
        var candidate = Surface();
        var change = new ApiChange(ApiChangeKind.Removed, ConnectSignature, ChangeSeverity.None, string.Empty);

        var result = classifier.Classify(change, baseline, candidate, Options(allowRemovingObsoleteMembers: true));

        Assert.Equal(ChangeSeverity.None, result.Severity);
    }

    [Fact]
    public void Classify_RemovedObsoleteWithoutAllowFlag_ReturnsBreaking()
    {
        var classifier = new SemVerBreakingChangeClassifier();
        var baseline = Surface(Method(isObsolete: true));
        var candidate = Surface();
        var change = new ApiChange(ApiChangeKind.Removed, ConnectSignature, ChangeSeverity.None, string.Empty);

        var result = classifier.Classify(change, baseline, candidate, Options(allowRemovingObsoleteMembers: false));

        Assert.Equal(ChangeSeverity.Breaking, result.Severity);
    }

    [Fact]
    public void Classify_ModifiedOnlyObsoleteAdded_ReturnsNone()
    {
        var classifier = new SemVerBreakingChangeClassifier();
        var baseline = Surface(Method(isObsolete: false));
        var candidate = Surface(Method(isObsolete: true));
        var change = new ApiChange(ApiChangeKind.Modified, ConnectSignature, ChangeSeverity.None, string.Empty);

        var result = classifier.Classify(change, baseline, candidate, Options());

        Assert.Equal(ChangeSeverity.None, result.Severity);
    }

    [Fact]
    public void Classify_PreservesIsSuppressed()
    {
        var classifier = new SemVerBreakingChangeClassifier();
        var baseline = Surface(Method());
        var candidate = Surface();
        var change = new ApiChange(ApiChangeKind.Removed, ConnectSignature, ChangeSeverity.None, string.Empty, IsSuppressed: true);

        var result = classifier.Classify(change, baseline, candidate, Options());

        Assert.True(result.IsSuppressed);
        Assert.Equal(ChangeSeverity.Breaking, result.Severity);
    }

    [Fact]
    public void ComputeRequiredBump_Empty_ReturnsNone()
    {
        var classifier = new SemVerBreakingChangeClassifier();

        var bump = classifier.ComputeRequiredBump(Array.Empty<ApiChange>());

        Assert.Equal(SemVerBump.None, bump);
    }

    [Fact]
    public void ComputeRequiredBump_OnlySuppressedBreaking_ReturnsNone()
    {
        var classifier = new SemVerBreakingChangeClassifier();
        var changes = new[]
        {
            Change(ApiChangeKind.Removed, ChangeSeverity.Breaking, isSuppressed: true),
        };

        var bump = classifier.ComputeRequiredBump(changes);

        Assert.Equal(SemVerBump.None, bump);
    }

    [Fact]
    public void ComputeRequiredBump_MixedAdditiveAndBreaking_ReturnsMajor()
    {
        var classifier = new SemVerBreakingChangeClassifier();
        var changes = new[]
        {
            Change(ApiChangeKind.Added, ChangeSeverity.Additive),
            Change(ApiChangeKind.Removed, ChangeSeverity.Breaking),
        };

        var bump = classifier.ComputeRequiredBump(changes);

        Assert.Equal(SemVerBump.Major, bump);
    }

    [Fact]
    public void ComputeRequiredBump_OnlyAdditive_ReturnsMinor()
    {
        var classifier = new SemVerBreakingChangeClassifier();
        var changes = new[]
        {
            Change(ApiChangeKind.Added, ChangeSeverity.Additive),
        };

        var bump = classifier.ComputeRequiredBump(changes);

        Assert.Equal(SemVerBump.Minor, bump);
    }
}
