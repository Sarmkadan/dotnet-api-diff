namespace DotnetApiDiff;

/// <summary>
/// Checks whether a declared package version satisfies the SemVer bump required by the detected API changes.
/// </summary>
public static class DeclaredVersionValidator
{
    /// <summary>
    /// Determines whether <paramref name="declaredVersion"/> is high enough to carry <paramref name="requiredBump"/>
    /// relative to <paramref name="baselineVersion"/>.
    /// </summary>
    /// <remarks>
    /// Pre-release and build suffixes on the declared version are ignored. While the baseline is pre-1.0
    /// (<c>Major == 0</c>), a <see cref="SemVerBump.Major"/> requirement is also satisfied by a minor increase,
    /// since 0.x releases conventionally use the minor component for breaking changes.
    /// </remarks>
    /// <param name="baselineVersion">The version of the baseline the candidate is compared against.</param>
    /// <param name="declaredVersion">
    /// The version the candidate declares, e.g. <c>2.0.0</c> or <c>1.3.0-beta.1</c>.
    /// <see langword="null"/> or whitespace means no version was declared, which is always compatible.
    /// </param>
    /// <param name="requiredBump">The minimum SemVer component that must have been incremented.</param>
    /// <returns>
    /// <see langword="true"/> if the declared version satisfies <paramref name="requiredBump"/>
    /// or no version was declared; otherwise <see langword="false"/>.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="baselineVersion"/> is <see langword="null"/>.</exception>
    /// <exception cref="FormatException"><paramref name="declaredVersion"/> is not a valid <c>Major.Minor.Patch</c> version.</exception>
    public static bool IsCompatible(Version baselineVersion, string? declaredVersion, SemVerBump requiredBump)
    {
        ArgumentNullException.ThrowIfNull(baselineVersion);

        if (string.IsNullOrWhiteSpace(declaredVersion))
        {
            return true;
        }

        SemVerVersion declared = ParseDeclared(declaredVersion);
        int baselineMajor = ComponentOrZero(baselineVersion.Major);
        int baselineMinor = ComponentOrZero(baselineVersion.Minor);
        int baselinePatch = ComponentOrZero(baselineVersion.Build);

        return requiredBump switch
        {
            SemVerBump.Major => declared.Major > baselineMajor ||
                (baselineMajor == 0 && IsMinorIncrease(declared, baselineMajor, baselineMinor)),
            SemVerBump.Minor => IsMinorIncrease(declared, baselineMajor, baselineMinor),
            SemVerBump.Patch => CompareCore(declared, baselineMajor, baselineMinor, baselinePatch) > 0,
            SemVerBump.None => CompareCore(declared, baselineMajor, baselineMinor, baselinePatch) >= 0,
            _ => throw new ArgumentOutOfRangeException(nameof(requiredBump), requiredBump, null),
        };
    }

    /// <summary>
    /// Strips any pre-release or build suffix and parses the <c>Major.Minor.Patch</c> core.
    /// </summary>
    /// <param name="declaredVersion">The non-empty declared version text.</param>
    /// <returns>The parsed core version with no pre-release or build metadata.</returns>
    /// <exception cref="FormatException">The core is not a valid <c>Major.Minor.Patch</c> version.</exception>
    private static SemVerVersion ParseDeclared(string declaredVersion)
    {
        string trimmed = declaredVersion.Trim();
        int suffixStart = trimmed.IndexOfAny(['-', '+']);
        string core = suffixStart < 0 ? trimmed : trimmed[..suffixStart];
        return SemVerVersion.Parse(core);
    }

    /// <summary>
    /// Converts a <see cref="Version"/> component to an integer, mapping the "not set" value <c>-1</c> to zero.
    /// </summary>
    /// <param name="component">The raw component value.</param>
    /// <returns>The component, or zero when it is not set.</returns>
    private static int ComponentOrZero(int component) => Math.Max(0, component);

    /// <summary>
    /// Determines whether the declared version is a major increase, or a minor increase within the same major.
    /// </summary>
    /// <param name="declared">The parsed declared version.</param>
    /// <param name="baselineMajor">The baseline major component.</param>
    /// <param name="baselineMinor">The baseline minor component.</param>
    /// <returns><see langword="true"/> if the declared version is ahead of the baseline by at least a minor bump.</returns>
    private static bool IsMinorIncrease(SemVerVersion declared, int baselineMajor, int baselineMinor) =>
        declared.Major > baselineMajor ||
        (declared.Major == baselineMajor && declared.Minor > baselineMinor);

    /// <summary>
    /// Compares the <c>Major.Minor.Patch</c> core of the declared version with the baseline.
    /// </summary>
    /// <param name="declared">The parsed declared version.</param>
    /// <param name="baselineMajor">The baseline major component.</param>
    /// <param name="baselineMinor">The baseline minor component.</param>
    /// <param name="baselinePatch">The baseline patch component.</param>
    /// <returns>Negative, zero or positive as the declared core is lower, equal or higher than the baseline.</returns>
    private static int CompareCore(SemVerVersion declared, int baselineMajor, int baselineMinor, int baselinePatch)
    {
        int result = declared.Major.CompareTo(baselineMajor);
        if (result != 0)
        {
            return result;
        }

        result = declared.Minor.CompareTo(baselineMinor);
        return result != 0 ? result : declared.Patch.CompareTo(baselinePatch);
    }
}
