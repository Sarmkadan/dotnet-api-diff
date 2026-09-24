namespace DotnetApiDiff;

/// <summary>
/// The public API surface of an assembly: a flat, sorted set of member signatures.
/// </summary>
/// <param name="AssemblyName">Simple name of the assembly.</param>
/// <param name="AssemblyVersion">The <c>AssemblyVersion</c> attribute value.</param>
/// <param name="Members">Every public or protected member, keyed by its canonical signature.</param>
public sealed record ApiSurface(
    string AssemblyName,
    Version AssemblyVersion,
    IReadOnlyDictionary<string, ApiMember> Members);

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
