using DotnetApiDiff;

namespace DotnetApiDiff.Tests;

public sealed class DeclaredVersionValidatorTests
{
    [Theory]
    [InlineData("2.3.0", "3.0.0", true)]
    [InlineData("2.3.0", "2.4.0", false)]
    [InlineData("2.3.0", "2.3.1", false)]
    [InlineData("2.3.0", "2.3.0", false)]
    [InlineData("2.3.0", "1.9.9", false)]
    [InlineData("2.3.0", "10.0.0", true)]
    public void IsCompatible_MajorRequired(string baseline, string declared, bool expected)
    {
        bool result = DeclaredVersionValidator.IsCompatible(Version.Parse(baseline), declared, SemVerBump.Major);

        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData("0.3.0", "0.4.0", true)]
    [InlineData("0.3.0", "0.3.1", false)]
    [InlineData("0.3.0", "1.0.0", true)]
    [InlineData("0.3.0", "0.3.0", false)]
    public void IsCompatible_MajorRequiredOnZeroBaseline(string baseline, string declared, bool expected)
    {
        bool result = DeclaredVersionValidator.IsCompatible(Version.Parse(baseline), declared, SemVerBump.Major);

        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData("2.3.0", "2.4.0", true)]
    [InlineData("2.3.0", "2.3.9", false)]
    [InlineData("2.3.0", "3.0.0", true)]
    [InlineData("2.3.0", "2.3.0", false)]
    [InlineData("2.3.0", "2.2.0", false)]
    public void IsCompatible_MinorRequired(string baseline, string declared, bool expected)
    {
        bool result = DeclaredVersionValidator.IsCompatible(Version.Parse(baseline), declared, SemVerBump.Minor);

        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData("2.3.0", "2.3.1", true)]
    [InlineData("2.3.0", "2.3.0", false)]
    [InlineData("2.3.0", "2.4.0", true)]
    [InlineData("2.3.0", "2.2.9", false)]
    [InlineData("2.3.0", "3.0.0", true)]
    public void IsCompatible_PatchRequired(string baseline, string declared, bool expected)
    {
        bool result = DeclaredVersionValidator.IsCompatible(Version.Parse(baseline), declared, SemVerBump.Patch);

        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData("2.3.0", "2.3.0", true)]
    [InlineData("2.3.0", "2.2.0", false)]
    [InlineData("2.3.0", "2.3.1", true)]
    public void IsCompatible_NoneRequired(string baseline, string declared, bool expected)
    {
        bool result = DeclaredVersionValidator.IsCompatible(Version.Parse(baseline), declared, SemVerBump.None);

        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData("2.4.0-beta.1", true)]
    [InlineData("2.4.0+build.5", true)]
    [InlineData("2.4.0-rc.1+sha", true)]
    [InlineData("2.3.0-beta.1", false)]
    public void IsCompatible_PreReleaseAndMetadataIgnored(string declared, bool expected)
    {
        bool result = DeclaredVersionValidator.IsCompatible(new Version(2, 3, 0), declared, SemVerBump.Minor);

        Assert.Equal(expected, result);
    }

    [Fact]
    public void IsCompatible_DeclaredIsTrimmed_ReturnsTrue()
    {
        bool result = DeclaredVersionValidator.IsCompatible(new Version(2, 3, 0), "  2.4.0  ", SemVerBump.Minor);

        Assert.True(result);
    }

    [Theory]
    [MemberData(nameof(BlankDeclaredRows))]
    public void IsCompatible_NullOrWhitespaceDeclared_ReturnsTrue(string? declared, SemVerBump requiredBump)
    {
        bool result = DeclaredVersionValidator.IsCompatible(new Version(2, 3, 0), declared, requiredBump);

        Assert.True(result);
    }

    [Fact]
    public void IsCompatible_TwoPartBaseline_TreatsPatchAsZero()
    {
        Version baseline = new(2, 3);

        Assert.False(DeclaredVersionValidator.IsCompatible(baseline, "2.3.0", SemVerBump.Patch));
        Assert.True(DeclaredVersionValidator.IsCompatible(baseline, "2.3.0", SemVerBump.None));
        Assert.True(DeclaredVersionValidator.IsCompatible(baseline, "2.3.1", SemVerBump.Patch));
    }

    [Fact]
    public void IsCompatible_FourPartBaseline_IgnoresRevision()
    {
        Version baseline = new(2, 3, 0, 99);

        Assert.True(DeclaredVersionValidator.IsCompatible(baseline, "2.3.0", SemVerBump.None));
        Assert.True(DeclaredVersionValidator.IsCompatible(baseline, "2.3.1", SemVerBump.Patch));
    }

    [Theory]
    [InlineData("2.4")]
    [InlineData("abc")]
    [InlineData("v2.4.0")]
    [InlineData("2.4.0.0")]
    [InlineData("-beta")]
    [InlineData("02.4.0")]
    public void IsCompatible_InvalidDeclared_ThrowsFormatException(string declared)
    {
        Assert.Throws<FormatException>(() =>
            DeclaredVersionValidator.IsCompatible(new Version(2, 3, 0), declared, SemVerBump.Minor));
    }

    [Fact]
    public void IsCompatible_NullBaseline_ThrowsArgumentNull()
    {
        Assert.Throws<ArgumentNullException>(() =>
            DeclaredVersionValidator.IsCompatible(null!, "2.4.0", SemVerBump.Minor));
    }

    [Fact]
    public void IsCompatible_UndefinedBumpWithDeclared_ThrowsArgumentOutOfRange()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            DeclaredVersionValidator.IsCompatible(new Version(1, 0, 0), "1.0.0", (SemVerBump)99));
    }

    [Fact]
    public void IsCompatible_LargeComponents_NoOverflow()
    {
        Version baseline = new(int.MaxValue, 0, 0);

        bool result = DeclaredVersionValidator.IsCompatible(baseline, "2147483647.0.1", SemVerBump.Patch);

        Assert.True(result);
    }

    public static TheoryData<string?, SemVerBump> BlankDeclaredRows()
    {
        TheoryData<string?, SemVerBump> rows = [];
        foreach (string? declared in new string?[] { null, string.Empty, "   " })
        {
            foreach (SemVerBump bump in Enum.GetValues<SemVerBump>())
            {
                rows.Add(declared, bump);
            }

            rows.Add(declared, (SemVerBump)99);
        }

        return rows;
    }
}
