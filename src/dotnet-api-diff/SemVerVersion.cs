using System.Globalization;
using System.Text.RegularExpressions;

namespace DotnetApiDiff;

/// <summary>
/// A version number following the SemVer 2.0 specification (https://semver.org).
/// </summary>
/// <remarks>
/// Ordering follows SemVer precedence and ignores <see cref="BuildMetadata"/>, so two versions that differ only
/// in build metadata compare equal but are not equal under record equality.
/// </remarks>
/// <param name="Major">Major version; incremented for incompatible changes.</param>
/// <param name="Minor">Minor version; incremented for backward-compatible additions.</param>
/// <param name="Patch">Patch version; incremented for backward-compatible fixes.</param>
/// <param name="PreRelease">Dot-separated pre-release identifiers (e.g. <c>beta.1</c>), or <see langword="null"/> for a release.</param>
/// <param name="BuildMetadata">Dot-separated build metadata identifiers (e.g. <c>sha.abc</c>), or <see langword="null"/> when absent.</param>
public sealed partial record SemVerVersion(
    int Major,
    int Minor,
    int Patch,
    string? PreRelease = null,
    string? BuildMetadata = null) : IComparable<SemVerVersion>
{
    /// <summary>
    /// Tries to parse a SemVer 2.0 version string.
    /// </summary>
    /// <param name="input">The text to parse. Leading or trailing whitespace is not accepted.</param>
    /// <param name="version">When this method returns <see langword="true"/>, the parsed version; otherwise <see langword="null"/>.</param>
    /// <returns><see langword="true"/> if <paramref name="input"/> is a valid SemVer 2.0 version; otherwise <see langword="false"/>.</returns>
    public static bool TryParse(string? input, out SemVerVersion? version)
    {
        version = ParseCore(input);
        return version is not null;
    }

    /// <summary>
    /// Parses a SemVer 2.0 version string.
    /// </summary>
    /// <param name="input">The text to parse, e.g. <c>1.2.3</c>, <c>1.2.3-beta.1</c> or <c>1.2.3-rc.1+build.5</c>.</param>
    /// <returns>The parsed version.</returns>
    /// <exception cref="FormatException"><paramref name="input"/> is not a valid SemVer 2.0 version.</exception>
    public static SemVerVersion Parse(string input) =>
        ParseCore(input) ?? throw new FormatException($"'{input}' is not a valid SemVer 2.0 version.");

    /// <summary>
    /// Compares this version with another by SemVer precedence. Build metadata is ignored.
    /// </summary>
    /// <param name="other">The version to compare with.</param>
    /// <returns>
    /// A negative value if this version has lower precedence, zero if they have equal precedence,
    /// or a positive value if this version has higher precedence. <c>null</c> sorts before any version.
    /// </returns>
    public int CompareTo(SemVerVersion? other)
    {
        if (other is null)
        {
            return 1;
        }

        int result = Major.CompareTo(other.Major);
        if (result != 0)
        {
            return result;
        }

        result = Minor.CompareTo(other.Minor);
        if (result != 0)
        {
            return result;
        }

        result = Patch.CompareTo(other.Patch);
        if (result != 0)
        {
            return result;
        }

        return ComparePreRelease(PreRelease, other.PreRelease);
    }

    /// <summary>
    /// Formats the version as a SemVer 2.0 string that <see cref="Parse(string)"/> accepts back.
    /// </summary>
    /// <returns>The version string, e.g. <c>1.2.3-beta.1+build.5</c>.</returns>
    public override string ToString()
    {
        string preRelease = string.IsNullOrEmpty(PreRelease) ? string.Empty : "-" + PreRelease;
        string buildMetadata = string.IsNullOrEmpty(BuildMetadata) ? string.Empty : "+" + BuildMetadata;
        return $"{Major}.{Minor}.{Patch}{preRelease}{buildMetadata}";
    }

    /// <summary>
    /// Matches the SemVer 2.0 grammar. Groups: 1 major, 2 minor, 3 patch, 4 pre-release, 5 build metadata.
    /// </summary>
    /// <returns>The compiled pattern.</returns>
    [GeneratedRegex(
        @"^(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)" +
        @"(?:-((?:0|[1-9][0-9]*|[0-9]*[a-zA-Z-][0-9a-zA-Z-]*)(?:\.(?:0|[1-9][0-9]*|[0-9]*[a-zA-Z-][0-9a-zA-Z-]*))*))?" +
        @"(?:\+([0-9a-zA-Z-]+(?:\.[0-9a-zA-Z-]+)*))?\z")]
    private static partial Regex SemVerPattern();

    private static SemVerVersion? ParseCore(string? input)
    {
        if (input is null)
        {
            return null;
        }

        Match match = SemVerPattern().Match(input);
        if (!match.Success)
        {
            return null;
        }

        if (!int.TryParse(match.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out int major) ||
            !int.TryParse(match.Groups[2].Value, NumberStyles.None, CultureInfo.InvariantCulture, out int minor) ||
            !int.TryParse(match.Groups[3].Value, NumberStyles.None, CultureInfo.InvariantCulture, out int patch))
        {
            return null;
        }

        string? preRelease = match.Groups[4].Success ? match.Groups[4].Value : null;
        string? buildMetadata = match.Groups[5].Success ? match.Groups[5].Value : null;
        return new SemVerVersion(major, minor, patch, preRelease, buildMetadata);
    }

    private static int ComparePreRelease(string? left, string? right)
    {
        // A release has higher precedence than any pre-release of the same core version.
        if (string.IsNullOrEmpty(left))
        {
            return string.IsNullOrEmpty(right) ? 0 : 1;
        }

        if (string.IsNullOrEmpty(right))
        {
            return -1;
        }

        string[] leftIdentifiers = left.Split('.');
        string[] rightIdentifiers = right.Split('.');
        int common = Math.Min(leftIdentifiers.Length, rightIdentifiers.Length);
        for (int i = 0; i < common; i++)
        {
            int result = CompareIdentifier(leftIdentifiers[i], rightIdentifiers[i]);
            if (result != 0)
            {
                return result;
            }
        }

        // With all shared identifiers equal, the longer set has higher precedence.
        return leftIdentifiers.Length.CompareTo(rightIdentifiers.Length);
    }

    private static int CompareIdentifier(string left, string right)
    {
        bool leftNumeric = IsNumericIdentifier(left);
        bool rightNumeric = IsNumericIdentifier(right);

        if (leftNumeric && rightNumeric)
        {
            // Numeric identifiers have no leading zeros, so length then ordinal equals numeric order without overflow.
            int byLength = left.Length.CompareTo(right.Length);
            return byLength != 0 ? byLength : string.CompareOrdinal(left, right);
        }

        // Numeric identifiers always have lower precedence than alphanumeric ones.
        if (leftNumeric != rightNumeric)
        {
            return leftNumeric ? -1 : 1;
        }

        return string.CompareOrdinal(left, right);
    }

    private static bool IsNumericIdentifier(string identifier) => identifier.All(char.IsAsciiDigit);
}
