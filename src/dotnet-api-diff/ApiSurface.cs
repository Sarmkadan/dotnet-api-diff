namespace DotnetApiDiff;

/// <summary>
/// The public API surface of an assembly: a flat, sorted set of member signatures.
/// </summary>
/// <param name="AssemblyName">Simple name of the assembly. Must not be null, empty or whitespace.</param>
/// <param name="AssemblyVersion">The <c>AssemblyVersion</c> attribute value. Must not be <see langword="null"/>.</param>
/// <param name="Members">Every public or protected member, keyed by its canonical signature. Each key must equal the member's <see cref="ApiMember.Signature"/>.</param>
/// <exception cref="ArgumentException"><paramref name="AssemblyName"/> is empty or whitespace, or a key in <paramref name="Members"/> does not equal its member's signature.</exception>
/// <exception cref="ArgumentNullException"><paramref name="AssemblyVersion"/> or <paramref name="Members"/> is <see langword="null"/>.</exception>
public sealed record ApiSurface(
    string AssemblyName,
    Version AssemblyVersion,
    IReadOnlyDictionary<string, ApiMember> Members)
{
    // Field initializers read the primary-constructor parameters, so construction is validated.
    // The init accessors below validate again, so `with` expressions are validated as well.
    private string _assemblyName = ValidateAssemblyName(AssemblyName);
    private Version _assemblyVersion = ValidateAssemblyVersion(AssemblyVersion);
    private IReadOnlyDictionary<string, ApiMember> _members = ValidateMembers(Members);

    /// <summary>Simple name of the assembly. Never null, empty or whitespace.</summary>
    public string AssemblyName
    {
        get => _assemblyName;
        init => _assemblyName = ValidateAssemblyName(value);
    }

    /// <summary>The <c>AssemblyVersion</c> attribute value. Never <see langword="null"/>.</summary>
    public Version AssemblyVersion
    {
        get => _assemblyVersion;
        init => _assemblyVersion = ValidateAssemblyVersion(value);
    }

    /// <summary>Every public or protected member, keyed by its canonical signature. Never <see langword="null"/>.</summary>
    public IReadOnlyDictionary<string, ApiMember> Members
    {
        get => _members;
        init => _members = ValidateMembers(value);
    }

    private static string ValidateAssemblyName(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, "AssemblyName");
        return value;
    }

    private static Version ValidateAssemblyVersion(Version value)
    {
        ArgumentNullException.ThrowIfNull(value, "AssemblyVersion");
        return value;
    }

    /// <summary>
    /// Ensures <paramref name="members"/> is not null and that every key equals its member's signature.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="members"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">A key does not equal its member's <see cref="ApiMember.Signature"/>; the first such key is named.</exception>
    private static IReadOnlyDictionary<string, ApiMember> ValidateMembers(IReadOnlyDictionary<string, ApiMember> members)
    {
        ArgumentNullException.ThrowIfNull(members, "Members");

        foreach (var (key, member) in members)
        {
            if (!string.Equals(key, member.Signature, StringComparison.Ordinal))
            {
                throw new ArgumentException(
                    $"Member key '{key}' does not match its signature '{member.Signature}'.",
                    "Members");
            }
        }

        return members;
    }
}

/// <summary>A single public member (type, method, property, field or event) of an assembly.</summary>
/// <param name="Signature">Canonical, language-neutral signature used as the identity of the member.</param>
/// <param name="Kind">Which kind of member this is.</param>
/// <param name="DeclaringType">Full name of the declaring type, or the type itself for <see cref="ApiMemberKind.Type"/>.</param>
/// <param name="IsObsolete">Whether the member carries <c>[Obsolete]</c>.</param>
public sealed record ApiMember(
    string Signature,
    ApiMemberKind Kind,
    string DeclaringType,
    bool IsObsolete);

/// <summary>Kinds of public members tracked by the comparer.</summary>
public enum ApiMemberKind
{
    /// <summary>A class, struct, interface, enum or delegate.</summary>
    Type,

    /// <summary>A method or constructor.</summary>
    Method,

    /// <summary>A property or indexer.</summary>
    Property,

    /// <summary>A field or enum member.</summary>
    Field,

    /// <summary>An event.</summary>
    Event,
}
