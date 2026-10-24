using System.Text;

namespace DotnetApiDiff;

/// <summary>
/// Builds and parses the canonical, language-neutral member signatures used as <see cref="ApiMember.Signature"/> values.
/// The format follows the documentation-comment ID convention: <c>T:</c>, <c>M:</c>, <c>P:</c>, <c>F:</c> and <c>E:</c>
/// prefixes, a dot between the declaring type and the member name, and <c>System.String</c>-style type names.
/// </summary>
public static class SignatureFormatter
{
    private const string CilConstructorName = ".ctor";
    private const string ConstructorName = "#ctor";

    /// <summary>Formats the signature of a type, e.g. <c>T:System.Collections.Generic.List`1</c>.</summary>
    /// <param name="namespace">Namespace of the type. For nested types pass the outermost namespace.</param>
    /// <param name="name">Name of the type. Nested types use <c>+</c> between outer and inner names, matching <see cref="Type.FullName"/>.</param>
    /// <param name="genericArity">Number of generic parameters declared by the type; zero for non-generic types.</param>
    /// <returns>The canonical type signature.</returns>
    /// <exception cref="ArgumentException"><paramref name="namespace"/> or <paramref name="name"/> is null, empty or white space.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="genericArity"/> is negative.</exception>
    public static string ForType(string @namespace, string name, int genericArity = 0)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(@namespace);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentOutOfRangeException.ThrowIfNegative(genericArity);

        var builder = new StringBuilder("T:").Append(@namespace).Append('.').Append(name);
        AppendGenericArity(builder, genericArity, backticks: 1);
        return builder.ToString();
    }

    /// <summary>
    /// Formats the signature of a method or constructor, e.g. <c>M:System.String.Substring(System.Int32,System.Int32)</c>.
    /// </summary>
    /// <param name="declaringTypeFullName">Full name of the declaring type, e.g. <c>Ns.Outer+Inner</c>.</param>
    /// <param name="name">Method name. Constructors may be passed as <c>.ctor</c> or <c>#ctor</c>; both produce <c>#ctor</c>.</param>
    /// <param name="parameterTypes">Canonical type names of the parameters, in declaration order. Empty for no parameters.</param>
    /// <param name="genericArity">Number of generic parameters declared by the method; zero for non-generic methods.</param>
    /// <returns>The canonical method signature. Parentheses are omitted when there are no parameters.</returns>
    /// <exception cref="ArgumentException"><paramref name="declaringTypeFullName"/>, <paramref name="name"/> or a parameter type is null, empty or white space.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="parameterTypes"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="genericArity"/> is negative.</exception>
    public static string ForMethod(
        string declaringTypeFullName,
        string name,
        IReadOnlyList<string> parameterTypes,
        int genericArity = 0)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(declaringTypeFullName);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(parameterTypes);
        ArgumentOutOfRangeException.ThrowIfNegative(genericArity);

        var builder = new StringBuilder("M:")
            .Append(declaringTypeFullName)
            .Append('.')
            .Append(NormalizeMethodName(name));
        AppendGenericArity(builder, genericArity, backticks: 2);
        builder.Append(FormatParameterList(parameterTypes, nameof(parameterTypes)));
        return builder.ToString();
    }

    /// <summary>
    /// Formats the signature of a property or indexer, e.g. <c>P:System.Collections.Generic.List`1.Item(System.Int32)</c>.
    /// </summary>
    /// <param name="declaringTypeFullName">Full name of the declaring type, e.g. <c>Ns.Outer+Inner</c>.</param>
    /// <param name="name">Property name. Indexers are conventionally named <c>Item</c>.</param>
    /// <param name="indexParameterTypes">Canonical type names of the index parameters; <see langword="null"/> or empty for ordinary properties.</param>
    /// <returns>The canonical property signature.</returns>
    /// <exception cref="ArgumentException"><paramref name="declaringTypeFullName"/>, <paramref name="name"/> or an index parameter type is null, empty or white space.</exception>
    public static string ForProperty(
        string declaringTypeFullName,
        string name,
        IReadOnlyList<string>? indexParameterTypes = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(declaringTypeFullName);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        var builder = new StringBuilder("P:")
            .Append(declaringTypeFullName)
            .Append('.')
            .Append(name);
        if (indexParameterTypes is not null)
        {
            builder.Append(FormatParameterList(indexParameterTypes, nameof(indexParameterTypes)));
        }

        return builder.ToString();
    }

    /// <summary>Formats the signature of a field or enum member, e.g. <c>F:System.Environment.SpecialFolder.Desktop</c>.</summary>
    /// <param name="declaringTypeFullName">Full name of the declaring type, e.g. <c>Ns.Outer+Inner</c>.</param>
    /// <param name="name">Field name.</param>
    /// <returns>The canonical field signature.</returns>
    /// <exception cref="ArgumentException"><paramref name="declaringTypeFullName"/> or <paramref name="name"/> is null, empty or white space.</exception>
    public static string ForField(string declaringTypeFullName, string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(declaringTypeFullName);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        return new StringBuilder("F:").Append(declaringTypeFullName).Append('.').Append(name).ToString();
    }

    /// <summary>Formats the signature of an event, e.g. <c>E:System.AppDomain.ProcessExit</c>.</summary>
    /// <param name="declaringTypeFullName">Full name of the declaring type, e.g. <c>Ns.Outer+Inner</c>.</param>
    /// <param name="name">Event name.</param>
    /// <returns>The canonical event signature.</returns>
    /// <exception cref="ArgumentException"><paramref name="declaringTypeFullName"/> or <paramref name="name"/> is null, empty or white space.</exception>
    public static string ForEvent(string declaringTypeFullName, string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(declaringTypeFullName);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        return new StringBuilder("E:").Append(declaringTypeFullName).Append('.').Append(name).ToString();
    }

    /// <summary>Determines the member kind encoded by the prefix of a canonical signature.</summary>
    /// <param name="signature">A signature produced by this class, e.g. <c>M:Ns.Type.Name()</c>.</param>
    /// <param name="kind">When this method returns <see langword="true"/>, the kind encoded by the prefix; otherwise the default value.</param>
    /// <returns><see langword="true"/> if the prefix is one of <c>T</c>, <c>M</c>, <c>P</c>, <c>F</c> or <c>E</c>; otherwise <see langword="false"/>.</returns>
    public static bool TryParseKind(string signature, out ApiMemberKind kind)
    {
        if (string.IsNullOrEmpty(signature) || signature.Length < 2 || signature[1] != ':')
        {
            kind = default;
            return false;
        }

        switch (signature[0])
        {
            case 'T':
                kind = ApiMemberKind.Type;
                return true;
            case 'M':
                kind = ApiMemberKind.Method;
                return true;
            case 'P':
                kind = ApiMemberKind.Property;
                return true;
            case 'F':
                kind = ApiMemberKind.Field;
                return true;
            case 'E':
                kind = ApiMemberKind.Event;
                return true;
            default:
                kind = default;
                return false;
        }
    }

    private static string NormalizeMethodName(string name)
    {
        return name is CilConstructorName or ConstructorName ? ConstructorName : name;
    }

    private static void AppendGenericArity(StringBuilder builder, int genericArity, int backticks)
    {
        if (genericArity == 0)
        {
            return;
        }

        builder.Append('`', backticks).Append(genericArity);
    }

    private static string FormatParameterList(IReadOnlyList<string> parameterTypes, string paramName)
    {
        if (parameterTypes.Count == 0)
        {
            return string.Empty;
        }

        foreach (var parameterType in parameterTypes)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(parameterType, paramName);
        }

        return $"({string.Join(",", parameterTypes)})";
    }
}
