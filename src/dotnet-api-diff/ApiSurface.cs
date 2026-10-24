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
/// <exception cref="ArgumentNullException"><paramref name="Signature"/> or <paramref name="DeclaringType"/> is <see langword="null"/>.</exception>
/// <exception cref="ArgumentException"><paramref name="Signature"/> or <paramref name="DeclaringType"/> is whitespace, <paramref name="Kind"/> is not a defined value, or <paramref name="Signature"/> does not start with the prefix for <paramref name="Kind"/>.</exception>
public sealed record ApiMember(
    string Signature,
    ApiMemberKind Kind,
    string DeclaringType,
    bool IsObsolete)
{
    // Field initializers read the primary-constructor parameters, so construction is validated.
    // The init accessors validate again, so `with` expressions are validated as well.
    private string _signature = ValidateSignature(Signature, Kind);
    private ApiMemberKind _kind = ValidateKind(Kind);
    private string _declaringType = ValidateDeclaringType(DeclaringType);

    /// <summary>
    /// Canonical, language-neutral signature used as the identity of the member. Never null, empty or whitespace,
    /// and always starts with the prefix for <see cref="Kind"/> (<c>T:</c>, <c>M:</c>, <c>P:</c>, <c>F:</c> or <c>E:</c>).
    /// </summary>
    /// <remarks>
    /// Setting it through <c>with</c> is checked against the current <see cref="Kind"/>; setting <see cref="Kind"/> through <c>with</c> is checked against the current <see cref="Signature"/>.
    /// A <c>with</c> expression that changes both at once must therefore keep the old value compatible with the new one, or be split into two steps.
    /// </remarks>
    public string Signature
    {
        get => _signature;
        init => _signature = ValidateSignature(value, _kind);
    }

    /// <summary>Which kind of member this is. Always a defined <see cref="ApiMemberKind"/> value.</summary>
    /// <remarks>Setting it through <c>with</c> also checks that the current <see cref="Signature"/> carries the prefix for the new kind.</remarks>
    public ApiMemberKind Kind
    {
        get => _kind;
        init
        {
            ValidateSignature(_signature, value);
            _kind = value;
        }
    }

    /// <summary>Full name of the declaring type, or the type itself for <see cref="ApiMemberKind.Type"/>. Never null, empty or whitespace.</summary>
    public string DeclaringType
    {
        get => _declaringType;
        init => _declaringType = ValidateDeclaringType(value);
    }

    private static string ValidateSignature(string value, ApiMemberKind kind)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, "Signature");

        var expectedPrefix = PrefixFor(ValidateKind(kind));
        if (!value.StartsWith(expectedPrefix, StringComparison.Ordinal))
        {
            throw new ArgumentException(
                $"Signature '{value}' must start with '{expectedPrefix}' for kind {kind}.",
                "Signature");
        }

        return value;
    }

    private static ApiMemberKind ValidateKind(ApiMemberKind value)
    {
        if (!Enum.IsDefined(value))
        {
            throw new ArgumentException($"Value {(int)value} is not a defined {nameof(ApiMemberKind)} value.", "Kind");
        }

        return value;
    }

    private static string ValidateDeclaringType(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, "DeclaringType");
        return value;
    }

    private static string PrefixFor(ApiMemberKind kind) => kind switch
    {
        ApiMemberKind.Type => "T:",
        ApiMemberKind.Method => "M:",
        ApiMemberKind.Property => "P:",
        ApiMemberKind.Field => "F:",
        ApiMemberKind.Event => "E:",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unsupported member kind."),
    };
}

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
