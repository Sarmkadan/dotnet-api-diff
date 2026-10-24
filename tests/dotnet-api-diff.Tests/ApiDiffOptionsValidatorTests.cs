using DotnetApiDiff;

namespace DotnetApiDiff.Tests;

public sealed class ApiDiffOptionsValidatorTests
{
    [Fact]
    public void Validate_Valid_ReturnsEmpty()
    {
        ApiDiffOptions options = CreateOptions();

        IReadOnlyList<string> errors = ApiDiffOptionsValidator.Validate(options);

        Assert.Empty(errors);
    }

    [Fact]
    public void Validate_NullOptions_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => ApiDiffOptionsValidator.Validate(null!));
    }

    [Fact]
    public void Validate_NullBaseline_ReportsError()
    {
        var options = new ApiDiffOptions
        {
            Baseline = null!,
            Candidate = ApiSource.FromFile("artifacts/Acme.Sdk.dll"),
        };

        IReadOnlyList<string> errors = ApiDiffOptionsValidator.Validate(options);

        Assert.Contains(errors, error => error.Contains("Baseline"));
    }

    [Fact]
    public void Validate_NullCandidate_ReportsError()
    {
        var options = new ApiDiffOptions
        {
            Baseline = ApiSource.FromNuGet("Acme.Sdk", "2.3.0"),
            Candidate = null!,
        };

        IReadOnlyList<string> errors = ApiDiffOptionsValidator.Validate(options);

        Assert.Contains(errors, error => error.Contains("Candidate"));
    }

    [Fact]
    public void Validate_SameBaselineAndCandidate_ReportsError()
    {
        ApiDiffOptions options = CreateOptions(
            baseline: ApiSource.FromNuGet("Acme.Sdk", "2.3.0"),
            candidate: ApiSource.FromNuGet("Acme.Sdk", "2.3.0"));

        IReadOnlyList<string> errors = ApiDiffOptionsValidator.Validate(options);

        string error = Assert.Single(errors);
        Assert.Contains("Baseline", error);
        Assert.Contains("Candidate", error);
    }

    [Fact]
    public void Validate_BadDeclaredVersion_ReportsError()
    {
        ApiDiffOptions options = CreateOptions(declaredVersion: "2.4");

        IReadOnlyList<string> errors = ApiDiffOptionsValidator.Validate(options);

        string error = Assert.Single(errors);
        Assert.Contains("DeclaredVersion", error);
    }

    [Fact]
    public void Validate_ValidPreReleaseVersion_NoError()
    {
        ApiDiffOptions options = CreateOptions(declaredVersion: "2.4.0-beta.1");

        IReadOnlyList<string> errors = ApiDiffOptionsValidator.Validate(options);

        Assert.Empty(errors);
    }

    [Fact]
    public void Validate_MissingSuppressionsFile_ReportsError()
    {
        string missingPath = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "suppressions.json");
        ApiDiffOptions options = CreateOptions(suppressionsFile: missingPath);

        IReadOnlyList<string> errors = ApiDiffOptionsValidator.Validate(options);

        string error = Assert.Single(errors);
        Assert.Contains("SuppressionsFile", error);
    }

    [Fact]
    public void Validate_ExistingSuppressionsFile_NoError()
    {
        string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".json");
        File.WriteAllText(path, "[]");
        try
        {
            ApiDiffOptions options = CreateOptions(suppressionsFile: path);

            IReadOnlyList<string> errors = ApiDiffOptionsValidator.Validate(options);

            Assert.Empty(errors);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Validate_WhitespacePackageCacheDirectory_ReportsError()
    {
        ApiDiffOptions options = CreateOptions(packageCacheDirectory: "   ");

        IReadOnlyList<string> errors = ApiDiffOptionsValidator.Validate(options);

        string error = Assert.Single(errors);
        Assert.Contains("PackageCacheDirectory", error);
    }

    [Fact]
    public void Validate_FileSourceWithoutDllExtension_ReportsError()
    {
        ApiDiffOptions options = CreateOptions(candidate: ApiSource.FromFile("artifacts/Acme.Sdk.exe"));

        IReadOnlyList<string> errors = ApiDiffOptionsValidator.Validate(options);

        string error = Assert.Single(errors);
        Assert.Contains("Candidate.Path", error);
    }

    [Fact]
    public void Validate_FileSourceWithUppercaseDllExtension_NoError()
    {
        ApiDiffOptions options = CreateOptions(candidate: ApiSource.FromFile("artifacts/Acme.Sdk.DLL"));

        IReadOnlyList<string> errors = ApiDiffOptionsValidator.Validate(options);

        Assert.Empty(errors);
    }

    [Fact]
    public void ThrowIfInvalid_Valid_DoesNotThrow()
    {
        ApiDiffOptions options = CreateOptions();

        ApiDiffOptionsValidator.ThrowIfInvalid(options);
    }

    [Fact]
    public void ThrowIfInvalid_Invalid_ThrowsArgumentExceptionWithAllErrors()
    {
        ApiDiffOptions options = CreateOptions(
            declaredVersion: "2.4",
            packageCacheDirectory: " ",
            candidate: ApiSource.FromFile("artifacts/Acme.Sdk.exe"));

        ArgumentException exception = Assert.Throws<ArgumentException>(
            () => ApiDiffOptionsValidator.ThrowIfInvalid(options));

        Assert.Equal("options", exception.ParamName);
        Assert.Contains("DeclaredVersion", exception.Message);
        Assert.Contains("PackageCacheDirectory", exception.Message);
        Assert.Contains("Candidate.Path", exception.Message);
        Assert.Contains(Environment.NewLine, exception.Message);
    }

    private static ApiDiffOptions CreateOptions(
        ApiSource? baseline = null,
        ApiSource? candidate = null,
        string? declaredVersion = null,
        string? suppressionsFile = null,
        string? packageCacheDirectory = null)
    {
        return new ApiDiffOptions
        {
            Baseline = baseline ?? ApiSource.FromNuGet("Acme.Sdk", "2.3.0"),
            Candidate = candidate ?? ApiSource.FromFile("artifacts/Acme.Sdk.dll"),
            DeclaredVersion = declaredVersion,
            SuppressionsFile = suppressionsFile,
            PackageCacheDirectory = packageCacheDirectory,
        };
    }
}
