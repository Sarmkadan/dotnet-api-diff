using DotnetApiDiff;

namespace DotnetApiDiff.Tests;

public sealed class ApiMemberGuardTests
{
    private const string MethodSignature = "M:Acme.Sdk.Client.Connect(System.String)";
    private const string DeclaringType = "Acme.Sdk.Client";

    [Fact]
    public void Ctor_NullSignature_Throws()
    {
        Assert.Throws<ArgumentNullException>(() =>
            new ApiMember(null!, ApiMemberKind.Method, DeclaringType, false));
    }

    [Fact]
    public void Ctor_PrefixMismatch_Throws()
    {
        var ex = Assert.Throws<ArgumentException>(() =>
            new ApiMember("P:Foo.Bar", ApiMemberKind.Method, DeclaringType, false));

        Assert.Equal("Signature", ex.ParamName);
        Assert.Contains("P:Foo.Bar", ex.Message);
        Assert.Contains("M:", ex.Message);
    }

    [Fact]
    public void Ctor_UndefinedKind_Throws()
    {
        var ex = Assert.Throws<ArgumentException>(() =>
            new ApiMember(MethodSignature, (ApiMemberKind)42, DeclaringType, false));

        Assert.Equal("Kind", ex.ParamName);
    }

    [Fact]
    public void Ctor_WhitespaceDeclaringType_Throws()
    {
        var ex = Assert.Throws<ArgumentException>(() =>
            new ApiMember(MethodSignature, ApiMemberKind.Method, "   ", false));

        Assert.Equal("DeclaringType", ex.ParamName);
    }

    [Fact]
    public void Ctor_ValidMethod_Succeeds()
    {
        var member = new ApiMember(MethodSignature, ApiMemberKind.Method, DeclaringType, true);

        Assert.Equal(MethodSignature, member.Signature);
        Assert.Equal(ApiMemberKind.Method, member.Kind);
        Assert.Equal(DeclaringType, member.DeclaringType);
        Assert.True(member.IsObsolete);
    }

    [Fact]
    public void With_PrefixMismatchOnSignature_Throws()
    {
        var member = new ApiMember(MethodSignature, ApiMemberKind.Method, DeclaringType, false);

        Assert.Throws<ArgumentException>(() => member with { Signature = "P:Acme.Sdk.Client.Name" });
    }

    [Fact]
    public void With_KindChangedAwayFromSignaturePrefix_Throws()
    {
        var member = new ApiMember(MethodSignature, ApiMemberKind.Method, DeclaringType, false);

        Assert.Throws<ArgumentException>(() => member with { Kind = ApiMemberKind.Property });
    }

    [Fact]
    public void With_ValidChange_Succeeds()
    {
        var member = new ApiMember(MethodSignature, ApiMemberKind.Method, DeclaringType, false);

        var modified = member with { IsObsolete = true };

        Assert.Equal(MethodSignature, modified.Signature);
        Assert.True(modified.IsObsolete);
    }

    [Theory]
    [InlineData(ApiMemberKind.Type, "T:Acme.Sdk.Client")]
    [InlineData(ApiMemberKind.Method, "M:Acme.Sdk.Client.Connect(System.String)")]
    [InlineData(ApiMemberKind.Property, "P:Acme.Sdk.Client.Name")]
    [InlineData(ApiMemberKind.Field, "F:Acme.Sdk.Client.Port")]
    [InlineData(ApiMemberKind.Event, "E:Acme.Sdk.Client.Connected")]
    public void Ctor_EachKindWithMatchingPrefix_Succeeds(ApiMemberKind kind, string signature)
    {
        var member = new ApiMember(signature, kind, DeclaringType, false);

        Assert.Equal(signature, member.Signature);
        Assert.Equal(kind, member.Kind);
    }
}
