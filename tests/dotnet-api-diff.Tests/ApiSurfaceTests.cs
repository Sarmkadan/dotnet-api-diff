using System.Collections.ObjectModel;
using DotnetApiDiff;

namespace DotnetApiDiff.Tests;

public sealed class ApiSurfaceTests
{
    private static ApiMember CreateMember(
        string signature = "M:Acme.Sdk.Client.Connect(System.String)",
        ApiMemberKind kind = ApiMemberKind.Method,
        string declaringType = "Acme.Sdk.Client",
        bool isObsolete = false) =>
        new(signature, kind, declaringType, isObsolete);

    [Fact]
    public void ApiMember_Equality_SameValues_AreEqual()
    {
        var a = CreateMember();
        var b = CreateMember();

        Assert.Equal(a, b);
        Assert.True(a == b);
    }

    [Fact]
    public void ApiMember_Equality_DifferentIsObsolete_AreNotEqual()
    {
        var a = CreateMember(isObsolete: false);
        var b = CreateMember(isObsolete: true);

        Assert.NotEqual(a, b);
        Assert.True(a != b);
    }

    [Fact]
    public void ApiMember_With_ChangesOnlyTargetProperty()
    {
        var original = CreateMember(isObsolete: false);
        var modified = original with { IsObsolete = true };

        Assert.Equal(original.Signature, modified.Signature);
        Assert.Equal(original.Kind, modified.Kind);
        Assert.Equal(original.DeclaringType, modified.DeclaringType);
        Assert.True(modified.IsObsolete);
        Assert.False(original.IsObsolete);
    }

    [Fact]
    public void ApiSurface_Members_LookupBySignature_ReturnsMember()
    {
        var member = CreateMember();
        var dict = new Dictionary<string, ApiMember>
        {
            [member.Signature] = member
        };
        var surface = new ApiSurface("Acme.Sdk", new Version(1, 0, 0, 0),
            new ReadOnlyDictionary<string, ApiMember>(dict));

        Assert.True(surface.Members.TryGetValue("M:Acme.Sdk.Client.Connect(System.String)", out var found));
        Assert.Equal(member, found);
    }

    [Fact]
    public void ApiSurface_Members_UnknownSignature_TryGetValueFalse()
    {
        var dict = new Dictionary<string, ApiMember>
        {
            ["M:Known"] = CreateMember(signature: "M:Known")
        };
        var surface = new ApiSurface("Acme.Sdk", new Version(1, 0, 0, 0),
            new ReadOnlyDictionary<string, ApiMember>(dict));

        Assert.False(surface.Members.TryGetValue("M:Unknown", out _));
    }

    [Fact]
    public void ApiSurface_Members_ReadOnlyDictionary_CannotBeCastToMutable()
    {
        var dict = new Dictionary<string, ApiMember>();
        var readOnly = new ReadOnlyDictionary<string, ApiMember>(dict);
        var surface = new ApiSurface("Acme.Sdk", new Version(1, 0, 0, 0), readOnly);

        Assert.IsNotType<Dictionary<string, ApiMember>>(surface.Members);
    }

    [Fact]
    public void ApiSurface_AssemblyVersion_PreservesFourParts()
    {
        var version = new Version(1, 2, 3, 4);
        var surface = new ApiSurface("Acme.Sdk", version,
            new ReadOnlyDictionary<string, ApiMember>(new Dictionary<string, ApiMember>()));

        Assert.Equal(1, surface.AssemblyVersion.Major);
        Assert.Equal(2, surface.AssemblyVersion.Minor);
        Assert.Equal(3, surface.AssemblyVersion.Build);
        Assert.Equal(4, surface.AssemblyVersion.Revision);
    }

    [Fact]
    public void ApiMemberKind_HasExpectedValues()
    {
        var values = Enum.GetValues<ApiMemberKind>();

        Assert.Equal(5, values.Length);
        Assert.Contains(ApiMemberKind.Type, values);
        Assert.Contains(ApiMemberKind.Method, values);
        Assert.Contains(ApiMemberKind.Property, values);
        Assert.Contains(ApiMemberKind.Field, values);
        Assert.Contains(ApiMemberKind.Event, values);
    }
}
