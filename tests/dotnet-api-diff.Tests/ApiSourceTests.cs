using DotnetApiDiff;

namespace DotnetApiDiff.Tests;

public sealed class ApiSourceTests
{
    [Fact]
    public void FromFile_ValidPath_SetsKindFile()
    {
        ApiSource source = ApiSource.FromFile("lib.dll");

        Assert.Equal(ApiSourceKind.File, source.Kind);
        Assert.Equal("lib.dll", source.Path);
        Assert.Null(source.PackageId);
    }

    [Fact]
    public void FromNuGet_ValidArgs_SetsPackageAndVersion()
    {
        ApiSource source = ApiSource.FromNuGet("Foo.Bar", "1.2.3");

        Assert.Equal(ApiSourceKind.NuGet, source.Kind);
        Assert.Equal("Foo.Bar", source.PackageId);
        Assert.Equal("1.2.3", source.Version);
    }

    [Fact]
    public void FromFile_Empty_Throws()
    {
        Assert.Throws<ArgumentException>(() => ApiSource.FromFile(""));
    }
}
