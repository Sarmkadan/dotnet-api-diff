using DotnetApiDiff;

namespace DotnetApiDiff.Tests;

public sealed class ApiDiffOptionsTests
{
    [Fact]
    public void Defaults_FailOnBreaking_IsTrue()
    {
        ApiDiffOptions options = CreateOptions();

        Assert.True(options.FailOnBreaking);
    }

    [Fact]
    public void Defaults_IgnoreInternalNamespaces_IsTrue()
    {
        ApiDiffOptions options = CreateOptions();

        Assert.True(options.IgnoreInternalNamespaces);
    }

    [Fact]
    public void Defaults_AllowRemovingObsoleteMembers_IsFalse()
    {
        ApiDiffOptions options = CreateOptions();

        Assert.False(options.AllowRemovingObsoleteMembers);
    }

    [Fact]
    public void Defaults_DeclaredVersion_IsNull()
    {
        ApiDiffOptions options = CreateOptions();

        Assert.Null(options.DeclaredVersion);
    }

    [Fact]
    public void Defaults_SuppressionsFile_IsNull()
    {
        ApiDiffOptions options = CreateOptions();

        Assert.Null(options.SuppressionsFile);
    }

    [Fact]
    public void Defaults_PackageCacheDirectory_IsNull()
    {
        ApiDiffOptions options = CreateOptions();

        Assert.Null(options.PackageCacheDirectory);
    }

    [Fact]
    public void Init_AllPropertiesSet_RoundTrip()
    {
        ApiSource baseline = ApiSource.FromNuGet("Acme.Sdk", "2.3.0");
        ApiSource candidate = ApiSource.FromFile("artifacts/Acme.Sdk.dll");

        ApiDiffOptions options = new()
        {
            Baseline = baseline,
            Candidate = candidate,
            DeclaredVersion = "2.4.0",
            SuppressionsFile = "suppressions.json",
            FailOnBreaking = false,
            AllowRemovingObsoleteMembers = true,
            IgnoreInternalNamespaces = false,
            PackageCacheDirectory = "/tmp/nuget-cache",
        };

        Assert.Equal(baseline, options.Baseline);
        Assert.Equal(candidate, options.Candidate);
        Assert.Equal("2.4.0", options.DeclaredVersion);
        Assert.Equal("suppressions.json", options.SuppressionsFile);
        Assert.False(options.FailOnBreaking);
        Assert.True(options.AllowRemovingObsoleteMembers);
        Assert.False(options.IgnoreInternalNamespaces);
        Assert.Equal("/tmp/nuget-cache", options.PackageCacheDirectory);
    }

    private static ApiDiffOptions CreateOptions() => new()
    {
        Baseline = ApiSource.FromNuGet("Acme.Sdk", "2.3.0"),
        Candidate = ApiSource.FromFile("artifacts/Acme.Sdk.dll"),
    };
}
