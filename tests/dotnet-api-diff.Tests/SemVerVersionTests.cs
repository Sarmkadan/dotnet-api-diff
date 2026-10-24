using DotnetApiDiff;

namespace DotnetApiDiff.Tests;

public sealed class SemVerVersionTests
{
    [Fact]
    public void Parse_Plain_SetsComponents()
    {
        SemVerVersion version = SemVerVersion.Parse("2.4.0");

        Assert.Equal(2, version.Major);
        Assert.Equal(4, version.Minor);
        Assert.Equal(0, version.Patch);
        Assert.Null(version.PreRelease);
        Assert.Null(version.BuildMetadata);
    }

    [Fact]
    public void Parse_WithPreReleaseAndBuild_SetsBoth()
    {
        SemVerVersion version = SemVerVersion.Parse("1.0.0-rc.1+build.5");

        Assert.Equal(1, version.Major);
        Assert.Equal(0, version.Minor);
        Assert.Equal(0, version.Patch);
        Assert.Equal("rc.1", version.PreRelease);
        Assert.Equal("build.5", version.BuildMetadata);
    }

    [Fact]
    public void TryParse_MissingPatch_ReturnsFalse()
    {
        bool parsed = SemVerVersion.TryParse("1.2", out SemVerVersion? version);

        Assert.False(parsed);
        Assert.Null(version);
    }

    [Fact]
    public void TryParse_LeadingZero_ReturnsFalse()
    {
        bool parsed = SemVerVersion.TryParse("01.2.3", out SemVerVersion? version);

        Assert.False(parsed);
        Assert.Null(version);
    }

    [Fact]
    public void TryParse_Null_ReturnsFalse()
    {
        bool parsed = SemVerVersion.TryParse(null, out SemVerVersion? version);

        Assert.False(parsed);
        Assert.Null(version);
    }

    [Fact]
    public void Parse_Invalid_ThrowsFormatException()
    {
        Assert.Throws<FormatException>(() => SemVerVersion.Parse("1.2"));
    }

    [Fact]
    public void CompareTo_PreReleaseLowerThanRelease()
    {
        var preRelease = SemVerVersion.Parse("1.0.0-alpha");
        var release = SemVerVersion.Parse("1.0.0");

        Assert.True(preRelease.CompareTo(release) < 0);
        Assert.True(release.CompareTo(preRelease) > 0);
    }

    [Fact]
    public void CompareTo_NumericIdentifiers_ComparedNumerically()
    {
        var alpha2 = SemVerVersion.Parse("1.0.0-alpha.2");
        var alpha10 = SemVerVersion.Parse("1.0.0-alpha.10");

        Assert.True(alpha2.CompareTo(alpha10) < 0);
        Assert.True(alpha10.CompareTo(alpha2) > 0);
    }

    [Fact]
    public void CompareTo_BuildMetadataIgnored()
    {
        var first = SemVerVersion.Parse("1.0.0+a");
        var second = SemVerVersion.Parse("1.0.0+b");

        Assert.Equal(0, first.CompareTo(second));
    }

    [Theory]
    [InlineData("0.0.0")]
    [InlineData("2.4.0")]
    [InlineData("10.20.30")]
    [InlineData("1.0.0-alpha")]
    [InlineData("1.0.0-alpha.1")]
    [InlineData("1.0.0-0.3.7")]
    [InlineData("1.0.0-x.7.z.92")]
    [InlineData("1.0.0-rc.1+build.5")]
    [InlineData("1.0.0+20130313144700")]
    [InlineData("1.0.0-beta+exp.sha.5114f85")]
    public void ToString_RoundTrips(string text)
    {
        SemVerVersion version = SemVerVersion.Parse(text);

        Assert.Equal(text, version.ToString());
        Assert.Equal(version, SemVerVersion.Parse(version.ToString()));
    }
}
