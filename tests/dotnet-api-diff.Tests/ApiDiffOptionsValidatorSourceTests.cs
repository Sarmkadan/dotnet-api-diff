using DotnetApiDiff;

namespace DotnetApiDiff.Tests;

public sealed class ApiDiffOptionsValidatorSourceTests
{
    private const string SameSourceMessage = "must not be the same source";

    [Fact]
    public void Validate_SameFileViaDotSlash_ReportsSameSource()
    {
        ApiDiffOptions options = CreateOptions(ApiSource.FromFile("a.dll"), ApiSource.FromFile("./a.dll"));

        IReadOnlyList<string> errors = ApiDiffOptionsValidator.Validate(options);

        string error = Assert.Single(errors);
        Assert.Contains(SameSourceMessage, error);
    }

    [Fact]
    public void Validate_SameFileRelativeAndAbsolute_ReportsSameSource()
    {
        ApiDiffOptions options = CreateOptions(ApiSource.FromFile("a.dll"), ApiSource.FromFile(Path.GetFullPath("a.dll")));

        IReadOnlyList<string> errors = ApiDiffOptionsValidator.Validate(options);

        string error = Assert.Single(errors);
        Assert.Contains(SameSourceMessage, error);
    }

    [Fact]
    public void Validate_SameFileViaParentSegment_ReportsSameSource()
    {
        ApiDiffOptions options = CreateOptions(ApiSource.FromFile("a.dll"), ApiSource.FromFile("bin/../a.dll"));

        IReadOnlyList<string> errors = ApiDiffOptionsValidator.Validate(options);

        string error = Assert.Single(errors);
        Assert.Contains(SameSourceMessage, error);
    }

    [Fact]
    public void Validate_DifferentFiles_NoSameSourceError()
    {
        ApiDiffOptions options = CreateOptions(ApiSource.FromFile("a.dll"), ApiSource.FromFile("b.dll"));

        IReadOnlyList<string> errors = ApiDiffOptionsValidator.Validate(options);

        Assert.Empty(errors);
    }

    [Fact]
    public void Validate_FileCaseDiffers_SameSourceOnlyOnWindows()
    {
        ApiDiffOptions options = CreateOptions(ApiSource.FromFile("a.dll"), ApiSource.FromFile("A.dll"));

        IReadOnlyList<string> errors = ApiDiffOptionsValidator.Validate(options);

        if (OperatingSystem.IsWindows())
        {
            string error = Assert.Single(errors);
            Assert.Contains(SameSourceMessage, error);
        }
        else
        {
            Assert.Empty(errors);
        }
    }

    [Fact]
    public void Validate_SameNuGetPackageDifferentCase_ReportsSameSource()
    {
        ApiDiffOptions options = CreateOptions(
            ApiSource.FromNuGet("Acme.Sdk", "2.3.0"),
            ApiSource.FromNuGet("acme.sdk", "2.3.0"));

        IReadOnlyList<string> errors = ApiDiffOptionsValidator.Validate(options);

        string error = Assert.Single(errors);
        Assert.Contains(SameSourceMessage, error);
    }

    [Fact]
    public void Validate_SameNuGetPackageFeedTrailingSlash_ReportsSameSource()
    {
        ApiDiffOptions options = CreateOptions(
            ApiSource.FromNuGet("Acme.Sdk", "2.3.0", "https://feed.test/v3/index.json"),
            ApiSource.FromNuGet("Acme.Sdk", "2.3.0", "https://feed.test/v3/index.json/"));

        IReadOnlyList<string> errors = ApiDiffOptionsValidator.Validate(options);

        string error = Assert.Single(errors);
        Assert.Contains(SameSourceMessage, error);
    }

    [Fact]
    public void Validate_SamePackageDifferentVersions_NoError()
    {
        ApiDiffOptions options = CreateOptions(
            ApiSource.FromNuGet("Acme.Sdk", "2.3.0"),
            ApiSource.FromNuGet("Acme.Sdk", "2.4.0"));

        IReadOnlyList<string> errors = ApiDiffOptionsValidator.Validate(options);

        Assert.Empty(errors);
    }

    [Fact]
    public void Validate_FileAndNuGet_NoSameSourceError()
    {
        ApiDiffOptions options = CreateOptions(
            ApiSource.FromNuGet("Acme.Sdk", "2.3.0"),
            ApiSource.FromFile("Acme.Sdk.dll"));

        IReadOnlyList<string> errors = ApiDiffOptionsValidator.Validate(options);

        Assert.DoesNotContain(errors, error => error.Contains(SameSourceMessage));
    }

    [Theory]
    [InlineData("latest")]
    [InlineData("2.3 ")]
    [InlineData("2")]
    [InlineData("1.0.0/..")]
    [InlineData("v1.0.0")]
    public void Validate_InvalidNuGetVersion_ReportsError(string version)
    {
        ApiDiffOptions options = CreateOptions(ApiSource.FromNuGet("Acme.Sdk", version), ApiSource.FromFile("artifacts/Acme.Sdk.dll"));

        IReadOnlyList<string> errors = ApiDiffOptionsValidator.Validate(options);

        string error = Assert.Single(errors);
        Assert.Contains("Baseline.Version", error);
    }

    [Theory]
    [InlineData("2.3.0")]
    [InlineData("1.0")]
    [InlineData("1.0.0.0")]
    [InlineData("1.0.0-beta.1")]
    [InlineData("1.0.0+build.5")]
    public void Validate_ValidNuGetVersion_NoError(string version)
    {
        ApiDiffOptions options = CreateOptions(ApiSource.FromNuGet("Acme.Sdk", version), ApiSource.FromFile("artifacts/Acme.Sdk.dll"));

        IReadOnlyList<string> errors = ApiDiffOptionsValidator.Validate(options);

        Assert.Empty(errors);
    }

    [Theory]
    [InlineData("../evil")]
    [InlineData("a/b")]
    [InlineData("a b")]
    [InlineData(".hidden")]
    [InlineData("a..b")]
    public void Validate_InvalidPackageId_ReportsError(string packageId)
    {
        ApiDiffOptions options = CreateOptions(ApiSource.FromNuGet(packageId, "2.3.0"), ApiSource.FromFile("artifacts/Acme.Sdk.dll"));

        IReadOnlyList<string> errors = ApiDiffOptionsValidator.Validate(options);

        string error = Assert.Single(errors);
        Assert.Contains("Baseline.PackageId", error);
    }

    [Theory]
    [InlineData("nuget.org")]
    [InlineData("file:///etc/passwd")]
    [InlineData("ftp://feed.test/index.json")]
    [InlineData("/relative/index.json")]
    public void Validate_InvalidFeedUrl_ReportsError(string feedUrl)
    {
        ApiDiffOptions options = CreateOptions(
            ApiSource.FromNuGet("Acme.Sdk", "2.3.0", feedUrl),
            ApiSource.FromFile("artifacts/Acme.Sdk.dll"));

        IReadOnlyList<string> errors = ApiDiffOptionsValidator.Validate(options);

        string error = Assert.Single(errors);
        Assert.Contains("Baseline.Path", error);
    }

    [Fact]
    public void Validate_FeedUrlWithCredentials_ErrorDoesNotLeakThem()
    {
        ApiDiffOptions options = CreateOptions(
            ApiSource.FromNuGet("Acme.Sdk", "2.3.0", "ftp://user:s3cr3t@feed.test/x?token=abc"),
            ApiSource.FromFile("artifacts/Acme.Sdk.dll"));

        IReadOnlyList<string> errors = ApiDiffOptionsValidator.Validate(options);

        string error = Assert.Single(errors);
        Assert.DoesNotContain("s3cr3t", error);
        Assert.DoesNotContain("abc", error);
    }

    [Fact]
    public void Validate_BothSourcesInvalid_ReportsErrorsForBothWithPropertyPrefix()
    {
        ApiDiffOptions options = CreateOptions(
            ApiSource.FromNuGet("../evil", "2.3.0"),
            ApiSource.FromNuGet("Acme.Sdk", "latest"));

        IReadOnlyList<string> errors = ApiDiffOptionsValidator.Validate(options);

        Assert.Equal(2, errors.Count);
        Assert.Contains(errors, error => error.StartsWith("Baseline.", StringComparison.Ordinal));
        Assert.Contains(errors, error => error.StartsWith("Candidate.", StringComparison.Ordinal));
    }

    [Fact]
    public void Validate_ValidNuGetBaselineAndFileCandidate_ReturnsEmpty()
    {
        ApiDiffOptions options = CreateOptions(
            ApiSource.FromNuGet("Acme.Sdk", "2.3.0"),
            ApiSource.FromFile("artifacts/Acme.Sdk.dll"));

        IReadOnlyList<string> errors = ApiDiffOptionsValidator.Validate(options);

        Assert.Empty(errors);
    }

    private static ApiDiffOptions CreateOptions(ApiSource baseline, ApiSource candidate)
    {
        return new ApiDiffOptions
        {
            Baseline = baseline,
            Candidate = candidate,
        };
    }
}
