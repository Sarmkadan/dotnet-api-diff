using System.Text.RegularExpressions;

namespace DotnetApiDiff;

/// <summary>
/// Checks <see cref="ApiDiffOptions"/> for misconfiguration before a comparison runs, so problems are reported
/// up front instead of surfacing as obscure failures deeper in the pipeline.
/// </summary>
public static class ApiDiffOptionsValidator
{
    private static readonly Regex PackageIdPattern = new(@"^[A-Za-z0-9_][A-Za-z0-9._-]{0,99}\z", RegexOptions.CultureInvariant);

    private static readonly Regex NuGetVersionPattern = new(
        @"^[0-9]+(\.[0-9]+){1,3}(-[0-9A-Za-z.-]+)?(\+[0-9A-Za-z.-]+)?\z",
        RegexOptions.CultureInvariant);

    /// <summary>
    /// Collects every configuration problem in <paramref name="options"/>.
    /// </summary>
    /// <param name="options">The options to check.</param>
    /// <returns>
    /// Error messages, each naming the offending property; an empty list when the options are valid.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="options"/> is <see langword="null"/>.</exception>
    public static IReadOnlyList<string> Validate(ApiDiffOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var errors = new List<string>();

        if (options.Baseline is null)
        {
            errors.Add($"{nameof(ApiDiffOptions.Baseline)} must not be null.");
        }

        if (options.Candidate is null)
        {
            errors.Add($"{nameof(ApiDiffOptions.Candidate)} must not be null.");
        }

        if (options.Baseline is not null && options.Candidate is not null)
        {
            if (IsSameSource(options.Baseline, options.Candidate))
            {
                errors.Add(
                    $"{nameof(ApiDiffOptions.Baseline)} and {nameof(ApiDiffOptions.Candidate)} must not be the same source; " +
                    "comparing an assembly with itself is a misconfiguration.");
            }

            ValidateSource(nameof(ApiDiffOptions.Baseline), options.Baseline, errors);
            ValidateSource(nameof(ApiDiffOptions.Candidate), options.Candidate, errors);
        }

        if (options.DeclaredVersion is not null && !SemVerVersion.TryParse(options.DeclaredVersion, out _))
        {
            errors.Add(
                $"{nameof(ApiDiffOptions.DeclaredVersion)} '{options.DeclaredVersion}' is not a valid SemVer version; " +
                "expected Major.Minor.Patch with optional -prerelease and +build, e.g. 2.4.0 or 2.4.0-beta.1.");
        }

        if (options.SuppressionsFile is not null)
        {
            if (string.IsNullOrWhiteSpace(options.SuppressionsFile))
            {
                errors.Add($"{nameof(ApiDiffOptions.SuppressionsFile)} must not be empty or whitespace.");
            }
            else if (!File.Exists(options.SuppressionsFile))
            {
                errors.Add($"{nameof(ApiDiffOptions.SuppressionsFile)} '{options.SuppressionsFile}' does not exist.");
            }
        }

        if (options.PackageCacheDirectory is not null)
        {
            if (string.IsNullOrWhiteSpace(options.PackageCacheDirectory))
            {
                errors.Add($"{nameof(ApiDiffOptions.PackageCacheDirectory)} must not be empty or whitespace.");
            }
            else if (options.PackageCacheDirectory.IndexOfAny(Path.GetInvalidPathChars()) >= 0)
            {
                errors.Add($"{nameof(ApiDiffOptions.PackageCacheDirectory)} '{options.PackageCacheDirectory}' contains invalid path characters.");
            }
        }

        return errors;
    }

    /// <summary>
    /// Checks <paramref name="options"/> and throws if any problem is found.
    /// </summary>
    /// <param name="options">The options to check.</param>
    /// <exception cref="ArgumentNullException"><paramref name="options"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">
    /// <paramref name="options"/> is invalid. The message contains every error, one per line; the parameter name is <c>options</c>.
    /// </exception>
    public static void ThrowIfInvalid(ApiDiffOptions options)
    {
        IReadOnlyList<string> errors = Validate(options);
        if (errors.Count > 0)
        {
            throw new ArgumentException(string.Join(Environment.NewLine, errors), nameof(options));
        }
    }

    /// <summary>
    /// Checks the source-specific rules for one side of the comparison.
    /// </summary>
    /// <param name="propertyName">The name of the <see cref="ApiDiffOptions"/> property holding <paramref name="source"/>.</param>
    /// <param name="source">The source to check.</param>
    /// <param name="errors">The list that collects error messages.</param>
    private static void ValidateSource(string propertyName, ApiSource source, List<string> errors)
    {
        if (source.Kind == ApiSourceKind.File)
        {
            if (!source.Path.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
            {
                errors.Add($"{propertyName}.{nameof(ApiSource.Path)} must end with '.dll' for file sources, but was '{source.Path}'.");
            }

            if (source.Path.Contains('\0'))
            {
                errors.Add($"{propertyName}.{nameof(ApiSource.Path)} must not contain NUL characters.");
            }
        }
        else if (source.Kind == ApiSourceKind.NuGet)
        {
            ValidateNuGetSource(propertyName, source, errors);
        }
    }

    /// <summary>
    /// Checks the package id, version and feed URL of a NuGet source. Error messages never include the feed's
    /// user info or query string.
    /// </summary>
    /// <param name="propertyName">The name of the <see cref="ApiDiffOptions"/> property holding <paramref name="source"/>.</param>
    /// <param name="source">A source of kind <see cref="ApiSourceKind.NuGet"/>.</param>
    /// <param name="errors">The list that collects error messages.</param>
    private static void ValidateNuGetSource(string propertyName, ApiSource source, List<string> errors)
    {
        if (source.PackageId is not null && !IsValidPackageId(source.PackageId))
        {
            errors.Add($"{propertyName}.{nameof(ApiSource.PackageId)} '{source.PackageId}' is not a valid NuGet package id.");
        }

        if (source.Version is not null && !NuGetVersionPattern.IsMatch(source.Version))
        {
            errors.Add($"{propertyName}.{nameof(ApiSource.Version)} '{source.Version}' is not a valid NuGet version.");
        }

        if (!Uri.TryCreate(source.Path, UriKind.Absolute, out Uri? feed) || feed.Scheme is not ("https" or "http"))
        {
            errors.Add(
                $"{propertyName}.{nameof(ApiSource.Path)} '{DescribeFeed(feed)}' is not a valid NuGet feed URL; " +
                "expected an absolute https:// or http:// URL, e.g. https://api.nuget.org/v3/index.json.");
        }
    }

    private static bool IsValidPackageId(string packageId)
    {
        return PackageIdPattern.IsMatch(packageId) && !packageId.Contains("..", StringComparison.Ordinal);
    }

    /// <summary>
    /// Renders a feed URL for an error message as scheme, host and path only.
    /// </summary>
    /// <param name="feed">The parsed feed URL, or <see langword="null"/> when it is not an absolute URI.</param>
    /// <returns>The reduced URL, or <c>&lt;invalid url&gt;</c> when <paramref name="feed"/> is <see langword="null"/>.</returns>
    private static string DescribeFeed(Uri? feed)
    {
        if (feed is null)
        {
            return "<invalid url>";
        }

        // Some schemes (e.g. ftp) keep the query inside AbsolutePath, percent-encoded; cut it at the first '?' or '#'.
        string path = feed.AbsolutePath;
        int end = path.Length;
        foreach (string marker in new[] { "%3F", "%23" })
        {
            int index = path.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
            if (index >= 0 && index < end)
            {
                end = index;
            }
        }

        return $"{feed.Scheme}://{feed.Host}{path[..end]}";
    }

    /// <summary>
    /// Decides whether two sources name the same input, in which case comparing them yields an empty diff.
    /// </summary>
    /// <param name="left">The first source.</param>
    /// <param name="right">The second source.</param>
    /// <returns><see langword="true"/> when both sources refer to the same file or the same NuGet package and feed.</returns>
    private static bool IsSameSource(ApiSource left, ApiSource right)
    {
        if (left.Kind != right.Kind)
        {
            return false;
        }

        if (left.Kind == ApiSourceKind.File)
        {
            return IsSameFile(left.Path, right.Path);
        }

        return string.Equals(left.PackageId, right.PackageId, StringComparison.OrdinalIgnoreCase)
            && string.Equals(left.Version, right.Version, StringComparison.OrdinalIgnoreCase)
            && string.Equals(left.Path.TrimEnd('/'), right.Path.TrimEnd('/'), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Compares two file paths after resolving them to full paths. Falls back to raw ordinal equality when a path
    /// cannot be normalized.
    /// </summary>
    /// <param name="left">The first file path.</param>
    /// <param name="right">The second file path.</param>
    /// <returns><see langword="true"/> when both paths resolve to the same file.</returns>
    private static bool IsSameFile(string left, string right)
    {
        StringComparison comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

        try
        {
            return string.Equals(Path.GetFullPath(left), Path.GetFullPath(right), comparison);
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return string.Equals(left, right, StringComparison.Ordinal);
        }
    }
}
