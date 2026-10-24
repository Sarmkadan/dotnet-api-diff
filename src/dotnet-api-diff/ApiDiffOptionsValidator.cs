namespace DotnetApiDiff;

/// <summary>
/// Checks <see cref="ApiDiffOptions"/> for misconfiguration before a comparison runs, so problems are reported
/// up front instead of surfacing as obscure failures deeper in the pipeline.
/// </summary>
public static class ApiDiffOptionsValidator
{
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
            if (options.Baseline == options.Candidate)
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
        if (source.Kind == ApiSourceKind.File && !source.Path.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
        {
            errors.Add($"{propertyName}.{nameof(ApiSource.Path)} must end with '.dll' for file sources, but was '{source.Path}'.");
        }
    }
}
