using System.Collections.ObjectModel;
using DotnetApiDiff;

namespace DotnetApiDiff.Tests;

public sealed class ApiSurfaceGuardTests
{
    private static readonly Version DefaultVersion = new(1, 0, 0, 0);

    private static IReadOnlyDictionary<string, ApiMember> EmptyMembers() =>
        new ReadOnlyDictionary<string, ApiMember>(new Dictionary<string, ApiMember>());

    [Fact]
    public void Ctor_NullAssemblyName_Throws()
    {
        Assert.Throws<ArgumentNullException>(() =>
            new ApiSurface(null!, DefaultVersion, EmptyMembers()));
    }

    [Fact]
    public void Ctor_WhitespaceAssemblyName_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            new ApiSurface("   ", DefaultVersion, EmptyMembers()));
    }

    [Fact]
    public void Ctor_NullVersion_Throws()
    {
        Assert.Throws<ArgumentNullException>(() =>
            new ApiSurface("Acme.Sdk", null!, EmptyMembers()));
    }

    [Fact]
    public void Ctor_NullMembers_Throws()
    {
        Assert.Throws<ArgumentNullException>(() =>
            new ApiSurface("Acme.Sdk", DefaultVersion, null!));
    }

    [Fact]
    public void Ctor_KeySignatureMismatch_Throws()
    {
        var member = new ApiMember("M:Acme.Sdk.Client.Connect", ApiMemberKind.Method, "Acme.Sdk.Client", false);
        var members = new ReadOnlyDictionary<string, ApiMember>(
            new Dictionary<string, ApiMember> { ["M:Acme.Sdk.Client.Wrong"] = member });

        var ex = Assert.Throws<ArgumentException>(() =>
            new ApiSurface("Acme.Sdk", DefaultVersion, members));

        Assert.Equal("Members", ex.ParamName);
        Assert.Contains("M:Acme.Sdk.Client.Wrong", ex.Message);
    }

    [Fact]
    public void Ctor_Valid_Succeeds()
    {
        var member = new ApiMember("M:Acme.Sdk.Client.Connect", ApiMemberKind.Method, "Acme.Sdk.Client", false);
        var members = new ReadOnlyDictionary<string, ApiMember>(
            new Dictionary<string, ApiMember> { [member.Signature] = member });

        var surface = new ApiSurface("Acme.Sdk", DefaultVersion, members);

        Assert.Equal("Acme.Sdk", surface.AssemblyName);
        Assert.Equal(DefaultVersion, surface.AssemblyVersion);
        Assert.Same(members, surface.Members);
    }
}
