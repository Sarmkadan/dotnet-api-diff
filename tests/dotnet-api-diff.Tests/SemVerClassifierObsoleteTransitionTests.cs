using DotnetApiDiff;

namespace DotnetApiDiff.Tests;

public sealed class SemVerClassifierObsoleteTransitionTests
{
    private const string ConnectSignature = "M:Acme.Sdk.Client.Connect(System.String)";
    private const string ClientType = "Acme.Sdk.Client";
    private const string OtherType = "Acme.Sdk.Other";

    private static ApiSurface Surface(params ApiMember[] members)
    {
        var dict = members.ToDictionary(member => member.Signature, member => member);
        return new ApiSurface("Lib", new Version(1, 0, 0), dict);
    }

    private static ApiMember Method(bool isObsolete = false, string declaringType = ClientType) =>
        new(ConnectSignature, ApiMemberKind.Method, declaringType, isObsolete);

    private static ApiDiffOptions Options() => new()
    {
        Baseline = ApiSource.FromFile("a.dll"),
        Candidate = ApiSource.FromFile("b.dll"),
        FailOnBreaking = true,
    };

    private static ApiChange Modified() =>
        new(ApiChangeKind.Modified, ConnectSignature, ChangeSeverity.None, string.Empty);

    [Fact]
    public void Classify_ModifiedObsoleteRemoved_ReturnsNone()
    {
        var classifier = new SemVerBreakingChangeClassifier();
        var baseline = Surface(Method(isObsolete: true));
        var candidate = Surface(Method(isObsolete: false));

        var result = classifier.Classify(Modified(), baseline, candidate, Options());

        Assert.Equal(ChangeSeverity.None, result.Severity);
        Assert.Equal("Member is no longer marked obsolete; still callable.", result.Rationale);
    }

    [Fact]
    public void Classify_ModifiedObsoleteAdded_StillReturnsNone()
    {
        var classifier = new SemVerBreakingChangeClassifier();
        var baseline = Surface(Method(isObsolete: false));
        var candidate = Surface(Method(isObsolete: true));

        var result = classifier.Classify(Modified(), baseline, candidate, Options());

        Assert.Equal(ChangeSeverity.None, result.Severity);
        Assert.Equal("Member marked obsolete; still callable.", result.Rationale);
    }

    [Fact]
    public void Classify_ModifiedDeclaringTypeChanged_ReturnsBreaking()
    {
        var classifier = new SemVerBreakingChangeClassifier();
        var baseline = Surface(Method(isObsolete: false, declaringType: ClientType));
        var candidate = Surface(Method(isObsolete: false, declaringType: OtherType));

        var result = classifier.Classify(Modified(), baseline, candidate, Options());

        Assert.Equal(ChangeSeverity.Breaking, result.Severity);
    }

    [Fact]
    public void Classify_ModifiedMemberMissingFromCandidate_ThrowsArgumentException()
    {
        var classifier = new SemVerBreakingChangeClassifier();
        var baseline = Surface(Method(isObsolete: true));
        var candidate = Surface();

        var exception = Assert.Throws<ArgumentException>(
            () => classifier.Classify(Modified(), baseline, candidate, Options()));

        Assert.Equal("change", exception.ParamName);
        Assert.Equal(
            $"Modified change '{ConnectSignature}' must exist in both surfaces. (Parameter 'change')",
            exception.Message);
    }

    [Fact]
    public void ComputeRequiredBump_OnlyObsoleteTransitions_ReturnsPatch()
    {
        var classifier = new SemVerBreakingChangeClassifier();
        var options = Options();
        var becameObsolete = classifier.Classify(
            Modified(),
            Surface(Method(isObsolete: false)),
            Surface(Method(isObsolete: true)),
            options);
        var lostObsolete = classifier.Classify(
            Modified(),
            Surface(Method(isObsolete: true)),
            Surface(Method(isObsolete: false)),
            options);

        var bump = classifier.ComputeRequiredBump(new[] { becameObsolete, lostObsolete });

        Assert.Equal(SemVerBump.Patch, bump);
    }

    [Fact]
    public void EndToEnd_ObsoleteRemoved_ExitCodeZero()
    {
        var options = Options();
        var baseline = Surface(Method(isObsolete: true));
        var candidate = Surface(Method(isObsolete: false));
        var classifier = new SemVerBreakingChangeClassifier();

        var changes = new ApiComparer()
            .Compare(baseline, candidate)
            .Select(change => classifier.Classify(change, baseline, candidate, options))
            .ToList();
        var bump = classifier.ComputeRequiredBump(changes);
        var result = new ApiDiffResult(baseline, candidate, changes, bump, IsCompatibleWithDeclaredVersion: true);

        Assert.Equal(0, result.ToExitCode(options));
    }
}
