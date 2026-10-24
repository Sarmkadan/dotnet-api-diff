namespace DotnetApiDiff;

/// <summary>
/// Removes members declared in internal namespaces from an <see cref="ApiSurface"/> when
/// <see cref="ApiDiffOptions.IgnoreInternalNamespaces"/> is enabled.
/// </summary>
public static class InternalNamespaceFilter
{
    /// <summary>
    /// Returns <paramref name="surface"/> unchanged when <see cref="ApiDiffOptions.IgnoreInternalNamespaces"/> is <see langword="false"/>;
    /// otherwise returns a new <see cref="ApiSurface"/> without the members whose <see cref="ApiMember.DeclaringType"/> is in an internal namespace.
    /// </summary>
    /// <param name="surface">The surface to filter.</param>
    /// <param name="options">The options that control whether filtering happens.</param>
    /// <returns>The original <paramref name="surface"/> instance, or a filtered copy with the same assembly name and version.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="surface"/> or <paramref name="options"/> is <see langword="null"/>.</exception>
    public static ApiSurface Apply(ApiSurface surface, ApiDiffOptions options)
    {
        ArgumentNullException.ThrowIfNull(surface);
        ArgumentNullException.ThrowIfNull(options);

        if (!options.IgnoreInternalNamespaces)
        {
            return surface;
        }

        var members = new Dictionary<string, ApiMember>(StringComparer.Ordinal);
        foreach (var (signature, member) in surface.Members)
        {
            if (!IsInternalNamespace(member.DeclaringType))
            {
                members[signature] = member;
            }
        }

        return new ApiSurface(surface.AssemblyName, surface.AssemblyVersion, members);
    }

    /// <summary>
    /// Determines whether a full type name is declared in an internal namespace.
    /// </summary>
    /// <remarks>
    /// A namespace is internal when it is <c>Internal</c>, ends with <c>.Internal</c>, or contains the segment <c>.Internal.</c>
    /// (for example <c>MyLib.Internal.Helpers.Foo</c>). For nested types (<c>Ns.Outer+Inner</c>), the namespace is taken from
    /// the outermost type.
    /// </remarks>
    /// <param name="fullTypeName">The full name of the type, such as <c>MyLib.Internal.Helpers.Foo</c> or <c>MyLib.Outer+Inner</c>.</param>
    /// <returns><see langword="true"/> if the type lives in an internal namespace; otherwise <see langword="false"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="fullTypeName"/> is <see langword="null"/>.</exception>
    public static bool IsInternalNamespace(string fullTypeName)
    {
        ArgumentNullException.ThrowIfNull(fullTypeName);

        var outermost = fullTypeName;
        var plusIndex = outermost.IndexOf('+', StringComparison.Ordinal);
        if (plusIndex >= 0)
        {
            outermost = outermost[..plusIndex];
        }

        var lastDot = outermost.LastIndexOf('.');
        if (lastDot < 0)
        {
            return false;
        }

        var ns = outermost[..lastDot];
        return ns == "Internal"
            || ns.EndsWith(".Internal", StringComparison.Ordinal)
            || ns.Contains(".Internal.", StringComparison.Ordinal);
    }
}
