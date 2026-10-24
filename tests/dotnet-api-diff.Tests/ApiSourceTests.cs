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

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("\t")]
    public void FromFile_Whitespace_ThrowsArgumentException(string path)
    {
        Assert.Throws<ArgumentException>(() => ApiSource.FromFile(path));
    }

    [Fact]
    public void FromFile_SetsVersionNull()
    {
        ApiSource source = ApiSource.FromFile("lib.dll");

        Assert.Null(source.Version);
    }

    [Fact]
    public void FromNuGet_DefaultFeed_IsNuGetOrgV3Index()
    {
        ApiSource source = ApiSource.FromNuGet("Foo.Bar", "1.2.3");

        Assert.Equal("https://api.nuget.org/v3/index.json", source.Path);
    }

    [Fact]
    public void FromNuGet_CustomFeed_SetsPath()
    {
        const string feed = "https://nuget.example.test/v3/index.json";

        ApiSource source = ApiSource.FromNuGet("Foo.Bar", "1.2.3", feed);

        Assert.Equal(feed, source.Path);
    }

    [Fact]
    public void FromNuGet_NullPackageId_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => ApiSource.FromNuGet(null!, "1.2.3"));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("\t")]
    public void FromNuGet_WhitespaceVersion_ThrowsArgumentException(string version)
    {
        Assert.Throws<ArgumentException>(() => ApiSource.FromNuGet("Foo.Bar", version));
    }

    [Fact]
    public void FromNuGet_EmptyFeed_ThrowsArgumentException()
    {
        Assert.Throws<ArgumentException>(() => ApiSource.FromNuGet("Foo.Bar", "1.2.3", ""));
    }

    [Fact]
    public void Record_Equality_SameFile_AreEqual()
    {
        ApiSource first = ApiSource.FromFile("lib.dll");
        ApiSource second = ApiSource.FromFile("lib.dll");

        Assert.Equal(first, second);
        Assert.Equal(first.GetHashCode(), second.GetHashCode());
    }

    [Fact]
    public void Record_Equality_DifferentVersion_AreNotEqual()
    {
        ApiSource first = ApiSource.FromNuGet("Foo.Bar", "1.0.0");
        ApiSource second = ApiSource.FromNuGet("Foo.Bar", "2.0.0");

        Assert.NotEqual(first, second);
    }
}
