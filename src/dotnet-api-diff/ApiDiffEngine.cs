using System.Collections.Immutable;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;

namespace DotnetApiDiff;

/// <summary>
/// Default <see cref="IApiDiffEngine"/> that wires together an extractor, a comparer and a classifier.
/// </summary>
public sealed class ApiDiffEngine : IApiDiffEngine
{
    private readonly IApiSurfaceExtractor _extractor;
    private readonly IApiComparer _comparer;
    private readonly IBreakingChangeClassifier _classifier;

    /// <summary>Initializes a new instance with the default metadata-based extractor, comparer and SemVer classifier.</summary>
    public ApiDiffEngine()
        : this(new MetadataApiSurfaceExtractor(), new ApiComparer(), new SemVerBreakingChangeClassifier())
    {
    }

    /// <summary>Initializes a new instance with custom pipeline components.</summary>
    public ApiDiffEngine(IApiSurfaceExtractor extractor, IApiComparer comparer, IBreakingChangeClassifier classifier)
    {
        _extractor = extractor ?? throw new ArgumentNullException(nameof(extractor));
        _comparer = comparer ?? throw new ArgumentNullException(nameof(comparer));
        _classifier = classifier ?? throw new ArgumentNullException(nameof(classifier));
    }

    /// <inheritdoc />
    public async Task<ApiDiffResult> CompareAsync(ApiDiffOptions options, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);

        var surfaces = await Task.WhenAll(
            _extractor.ExtractAsync(options.Baseline, options, cancellationToken),
            _extractor.ExtractAsync(options.Candidate, options, cancellationToken)).ConfigureAwait(false);
        var baseline = surfaces[0];
        var candidate = surfaces[1];

        var rawChanges = _comparer.Compare(baseline, candidate);
        IReadOnlyList<ApiChange> changes = rawChanges
            .Select(change => _classifier.Classify(change, baseline, candidate, options))
            .ToList();

        if (options.SuppressionsFile is not null)
        {
            var suppressions = await SuppressionFile.LoadAsync(options.SuppressionsFile, cancellationToken).ConfigureAwait(false);
            changes = new SuppressionMatcher(suppressions).Apply(changes);
        }

        var requiredBump = _classifier.ComputeRequiredBump(changes.Where(change => !change.IsSuppressed));
        var isCompatible = DeclaredVersionValidator.IsCompatible(
            ResolveBaselineVersion(options.Baseline, baseline), options.DeclaredVersion, requiredBump);

        return new ApiDiffResult(baseline, candidate, changes, requiredBump, isCompatible);
    }

    /// <summary>
    /// Chooses the version the declared version is checked against. For NuGet baselines this is the package version
    /// (pre-release suffix dropped), because packages often pin the assembly version to the major only.
    /// Otherwise, or when the package version is not valid SemVer, it is the assembly version from metadata.
    /// </summary>
    private static Version ResolveBaselineVersion(ApiSource baselineSource, ApiSurface baseline)
    {
        if (baselineSource.Kind == ApiSourceKind.NuGet &&
            SemVerVersion.TryParse(baselineSource.Version, out SemVerVersion? packageVersion) &&
            packageVersion is not null)
        {
            return new Version(packageVersion.Major, packageVersion.Minor, packageVersion.Patch);
        }

        return baseline.AssemblyVersion;
    }
}

/// <summary>Reads a public API surface using <c>System.Reflection.Metadata</c> without loading the assembly.</summary>
public sealed class MetadataApiSurfaceExtractor : IApiSurfaceExtractor
{
    /// <inheritdoc />
    public Task<ApiSurface> ExtractAsync(ApiSource source, ApiDiffOptions options, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(options);

        if (source.Kind == ApiSourceKind.NuGet)
        {
            throw new NotSupportedException("NuGet sources require a package resolver");
        }

        if (!File.Exists(source.Path))
        {
            throw new FileNotFoundException($"Assembly file not found: {source.Path}", source.Path);
        }

        using var stream = new FileStream(source.Path, FileMode.Open, FileAccess.Read, FileShare.Read);
        using var peReader = new PEReader(stream);

        if (!peReader.HasMetadata)
        {
            throw new BadImageFormatException($"The file '{source.Path}' does not contain CLI metadata.");
        }

        var reader = peReader.GetMetadataReader();

        var assemblyDef = reader.GetAssemblyDefinition();
        var assemblyName = reader.GetString(assemblyDef.Name);
        var assemblyVersion = assemblyDef.Version;

        var typeProvider = new MinimalSignatureTypeProvider(reader);
        var members = new SortedDictionary<string, ApiMember>(StringComparer.Ordinal);

        foreach (var typeDefHandle in reader.TypeDefinitions)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var typeDef = reader.GetTypeDefinition(typeDefHandle);
            var typeName = reader.GetString(typeDef.Name);
            var typeNamespace = reader.GetString(typeDef.Namespace);

            // Skip <Module> and compiler-generated types.
            if (typeName == "<Module>" || typeName.Contains('<'))
            {
                continue;
            }

            // Check visibility, including every enclosing type.
            if (!IsEffectivelyVisible(reader, typeDef))
            {
                continue;
            }

            // Build full type name.
            var fullTypeName = string.IsNullOrEmpty(typeNamespace)
                ? typeName
                : $"{typeNamespace}.{typeName}";

            // For nested types, prepend the declaring type name.
            if (typeDef.IsNested)
            {
                fullTypeName = GetFullNestedTypeName(reader, typeDef);
            }

            // IgnoreInternalNamespaces: skip types declared in an internal namespace.
            if (options.IgnoreInternalNamespaces && InternalNamespaceFilter.IsInternalNamespace(fullTypeName))
            {
                continue;
            }

            var typeSignature = $"T:{fullTypeName}";
            var typeIsObsolete = HasObsoleteAttribute(reader, typeDef.GetCustomAttributes());
            members[typeSignature] = new ApiMember(typeSignature, ApiMemberKind.Type, fullTypeName, typeIsObsolete);

            // Methods (including constructors).
            foreach (var methodHandle in typeDef.GetMethods())
            {
                var methodDef = reader.GetMethodDefinition(methodHandle);
                var methodAttrs = methodDef.Attributes;

                if (!IsPublicOrProtectedMember(methodAttrs))
                {
                    continue;
                }

                // Skip property/event accessors and compiler-generated methods.
                var methodName = reader.GetString(methodDef.Name);
                if (methodName.Contains('<'))
                {
                    continue;
                }

                var parameterTypes = DecodeMethodParameterTypes(reader, methodDef, typeProvider);
                var genericArity = methodDef.GetGenericParameters().Count;
                var arityMarker = genericArity > 0 ? $"``{genericArity}" : string.Empty;
                var methodSig = $"M:{fullTypeName}.{methodName}{arityMarker}({string.Join(",", parameterTypes)})";
                var methodObsolete = HasObsoleteAttribute(reader, methodDef.GetCustomAttributes());
                members[methodSig] = new ApiMember(methodSig, ApiMemberKind.Method, fullTypeName, methodObsolete);
            }

            // Properties.
            foreach (var propHandle in typeDef.GetProperties())
            {
                var propDef = reader.GetPropertyDefinition(propHandle);
                var propName = reader.GetString(propDef.Name);
                var accessors = propDef.GetAccessors();

                // A property is public/protected if any of its accessors is.
                bool hasVisibleAccessor = false;
                if (!accessors.Getter.IsNil)
                {
                    var getter = reader.GetMethodDefinition(accessors.Getter);
                    if (IsPublicOrProtectedMember(getter.Attributes))
                    {
                        hasVisibleAccessor = true;
                    }
                }

                if (!hasVisibleAccessor && !accessors.Setter.IsNil)
                {
                    var setter = reader.GetMethodDefinition(accessors.Setter);
                    if (IsPublicOrProtectedMember(setter.Attributes))
                    {
                        hasVisibleAccessor = true;
                    }
                }

                if (!hasVisibleAccessor)
                {
                    continue;
                }

                var propParameterTypes = propDef.DecodeSignature(typeProvider, genericContext: null).ParameterTypes;
                var propSig = propParameterTypes.Length > 0
                    ? $"P:{fullTypeName}.{propName}({string.Join(",", propParameterTypes)})"
                    : $"P:{fullTypeName}.{propName}";
                var propObsolete = HasObsoleteAttribute(reader, propDef.GetCustomAttributes());
                members[propSig] = new ApiMember(propSig, ApiMemberKind.Property, fullTypeName, propObsolete);
            }

            // Fields.
            foreach (var fieldHandle in typeDef.GetFields())
            {
                var fieldDef = reader.GetFieldDefinition(fieldHandle);
                var fieldAttrs = fieldDef.Attributes;

                if (!IsPublicOrProtectedField(fieldAttrs))
                {
                    continue;
                }

                var fieldName = reader.GetString(fieldDef.Name);
                if (fieldName.Contains('<'))
                {
                    continue;
                }

                var fieldSig = $"F:{fullTypeName}.{fieldName}";
                var fieldObsolete = HasObsoleteAttribute(reader, fieldDef.GetCustomAttributes());
                members[fieldSig] = new ApiMember(fieldSig, ApiMemberKind.Field, fullTypeName, fieldObsolete);
            }

            // Events.
            foreach (var eventHandle in typeDef.GetEvents())
            {
                var eventDef = reader.GetEventDefinition(eventHandle);
                var eventName = reader.GetString(eventDef.Name);
                var eventAccessors = eventDef.GetAccessors();

                bool hasVisibleEventAccessor = false;
                if (!eventAccessors.Adder.IsNil)
                {
                    var adder = reader.GetMethodDefinition(eventAccessors.Adder);
                    if (IsPublicOrProtectedMember(adder.Attributes))
                    {
                        hasVisibleEventAccessor = true;
                    }
                }

                if (!hasVisibleEventAccessor && !eventAccessors.Remover.IsNil)
                {
                    var remover = reader.GetMethodDefinition(eventAccessors.Remover);
                    if (IsPublicOrProtectedMember(remover.Attributes))
                    {
                        hasVisibleEventAccessor = true;
                    }
                }

                if (!hasVisibleEventAccessor)
                {
                    continue;
                }

                var eventSig = $"E:{fullTypeName}.{eventName}";
                var eventObsolete = HasObsoleteAttribute(reader, eventDef.GetCustomAttributes());
                members[eventSig] = new ApiMember(eventSig, ApiMemberKind.Event, fullTypeName, eventObsolete);
            }
        }

        var surface = new ApiSurface(assemblyName, assemblyVersion, members);
        return Task.FromResult(surface);
    }

    private static bool IsPubliclyVisible(TypeAttributes attributes)
    {
        var visibility = attributes & TypeAttributes.VisibilityMask;
        return visibility == TypeAttributes.Public
            || visibility == TypeAttributes.NestedPublic
            || visibility == TypeAttributes.NestedFamily
            || visibility == TypeAttributes.NestedFamORAssem;
    }

    private static bool IsEffectivelyVisible(MetadataReader reader, TypeDefinition typeDef)
    {
        var current = typeDef;
        while (true)
        {
            if (!IsPubliclyVisible(current.Attributes))
            {
                return false;
            }

            if (!current.IsNested)
            {
                return true;
            }

            current = reader.GetTypeDefinition(current.GetDeclaringType());
        }
    }

    private static bool IsPublicOrProtectedMember(MethodAttributes attributes)
    {
        var access = attributes & MethodAttributes.MemberAccessMask;
        return access == MethodAttributes.Public
            || access == MethodAttributes.Family
            || access == MethodAttributes.FamORAssem;
    }

    private static bool IsPublicOrProtectedField(FieldAttributes attributes)
    {
        var access = attributes & FieldAttributes.FieldAccessMask;
        return access == FieldAttributes.Public
            || access == FieldAttributes.Family
            || access == FieldAttributes.FamORAssem;
    }

    private static bool HasObsoleteAttribute(MetadataReader reader, CustomAttributeHandleCollection customAttributes)
    {
        foreach (var attrHandle in customAttributes)
        {
            var attr = reader.GetCustomAttribute(attrHandle);
            if (attr.Constructor.Kind == HandleKind.MemberReference)
            {
                var memberRef = reader.GetMemberReference((MemberReferenceHandle)attr.Constructor);
                if (memberRef.Parent.Kind == HandleKind.TypeReference)
                {
                    var typeRef = reader.GetTypeReference((TypeReferenceHandle)memberRef.Parent);
                    var name = reader.GetString(typeRef.Name);
                    var ns = reader.GetString(typeRef.Namespace);
                    if (name == "ObsoleteAttribute" && ns == "System")
                    {
                        return true;
                    }
                }
            }
            else if (attr.Constructor.Kind == HandleKind.MethodDefinition)
            {
                var methodDef = reader.GetMethodDefinition((MethodDefinitionHandle)attr.Constructor);
                var declaringType = reader.GetTypeDefinition(methodDef.GetDeclaringType());
                var name = reader.GetString(declaringType.Name);
                var ns = reader.GetString(declaringType.Namespace);
                if (name == "ObsoleteAttribute" && ns == "System")
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static string GetFullNestedTypeName(MetadataReader reader, TypeDefinition typeDef)
    {
        var parts = new Stack<string>();
        parts.Push(reader.GetString(typeDef.Name));

        var current = typeDef;
        while (current.IsNested)
        {
            var declaringHandle = current.GetDeclaringType();
            current = reader.GetTypeDefinition(declaringHandle);
            parts.Push(reader.GetString(current.Name));
        }

        var ns = reader.GetString(current.Namespace);
        var fullName = string.Join("+", parts);
        return string.IsNullOrEmpty(ns) ? fullName : $"{ns}.{fullName}";
    }

    private static IReadOnlyList<string> DecodeMethodParameterTypes(
        MetadataReader reader,
        MethodDefinition methodDef,
        MinimalSignatureTypeProvider typeProvider)
    {
        var signature = methodDef.DecodeSignature(typeProvider, genericContext: null);
        return signature.ParameterTypes;
    }
}

/// <summary>
/// Minimal <see cref="ISignatureTypeProvider{TType, TGenericContext}"/> that produces full type name strings
/// from metadata signatures. Used by <see cref="MetadataApiSurfaceExtractor"/> to decode method parameter types.
/// </summary>
internal sealed class MinimalSignatureTypeProvider : ISignatureTypeProvider<string, object?>
{
    private readonly MetadataReader _reader;

    /// <summary>Initializes a new instance wrapping the given metadata reader.</summary>
    public MinimalSignatureTypeProvider(MetadataReader reader)
    {
        _reader = reader;
    }

    /// <inheritdoc />
    public string GetPrimitiveType(PrimitiveTypeCode typeCode) => typeCode switch
    {
        PrimitiveTypeCode.Void => "System.Void",
        PrimitiveTypeCode.Boolean => "System.Boolean",
        PrimitiveTypeCode.Char => "System.Char",
        PrimitiveTypeCode.SByte => "System.SByte",
        PrimitiveTypeCode.Byte => "System.Byte",
        PrimitiveTypeCode.Int16 => "System.Int16",
        PrimitiveTypeCode.UInt16 => "System.UInt16",
        PrimitiveTypeCode.Int32 => "System.Int32",
        PrimitiveTypeCode.UInt32 => "System.UInt32",
        PrimitiveTypeCode.Int64 => "System.Int64",
        PrimitiveTypeCode.UInt64 => "System.UInt64",
        PrimitiveTypeCode.Single => "System.Single",
        PrimitiveTypeCode.Double => "System.Double",
        PrimitiveTypeCode.String => "System.String",
        PrimitiveTypeCode.Object => "System.Object",
        PrimitiveTypeCode.IntPtr => "System.IntPtr",
        PrimitiveTypeCode.UIntPtr => "System.UIntPtr",
        PrimitiveTypeCode.TypedReference => "System.TypedReference",
        _ => typeCode.ToString(),
    };

    /// <inheritdoc />
    public string GetTypeFromDefinition(MetadataReader reader, TypeDefinitionHandle handle, byte rawTypeKind)
    {
        const int maxNestingDepth = 64;
        var typeDef = reader.GetTypeDefinition(handle);
        var name = reader.GetString(typeDef.Name);
        if (!typeDef.IsNested)
        {
            var ns = reader.GetString(typeDef.Namespace);
            return string.IsNullOrEmpty(ns) ? name : $"{ns}.{name}";
        }

        // Nested types have an empty namespace in metadata; rebuild Ns.Outer+Inner from the enclosing chain.
        var parts = new Stack<string>();
        parts.Push(name);
        var current = typeDef;
        while (current.IsNested)
        {
            if (parts.Count >= maxNestingDepth)
            {
                throw new BadImageFormatException("Nested type chain exceeds the maximum supported depth.");
            }

            current = reader.GetTypeDefinition(current.GetDeclaringType());
            parts.Push(reader.GetString(current.Name));
        }

        var outerNs = reader.GetString(current.Namespace);
        var fullName = string.Join("+", parts);
        return string.IsNullOrEmpty(outerNs) ? fullName : $"{outerNs}.{fullName}";
    }

    /// <inheritdoc />
    public string GetTypeFromReference(MetadataReader reader, TypeReferenceHandle handle, byte rawTypeKind)
    {
        const int maxNestingDepth = 64;
        // A TypeRef whose resolution scope is another TypeRef is a nested type; its namespace lives on the outermost ref.
        var parts = new Stack<string>();
        var currentHandle = handle;
        string ns;
        while (true)
        {
            if (parts.Count >= maxNestingDepth)
            {
                throw new BadImageFormatException("Nested type reference chain exceeds the maximum supported depth.");
            }

            var typeRef = reader.GetTypeReference(currentHandle);
            parts.Push(reader.GetString(typeRef.Name));
            if (typeRef.ResolutionScope.Kind != HandleKind.TypeReference)
            {
                ns = reader.GetString(typeRef.Namespace);
                break;
            }

            currentHandle = (TypeReferenceHandle)typeRef.ResolutionScope;
        }

        var fullName = string.Join("+", parts);
        return string.IsNullOrEmpty(ns) ? fullName : $"{ns}.{fullName}";
    }

    /// <inheritdoc />
    public string GetTypeFromSpecification(MetadataReader reader, object? genericContext, TypeSpecificationHandle handle, byte rawTypeKind)
    {
        var typeSpec = reader.GetTypeSpecification(handle);
        return typeSpec.DecodeSignature(this, genericContext);
    }

    /// <inheritdoc />
    public string GetSZArrayType(string elementType) => $"{elementType}[]";

    /// <inheritdoc />
    public string GetArrayType(string elementType, ArrayShape shape) => $"{elementType}[{new string(',', shape.Rank - 1)}]";

    /// <inheritdoc />
    public string GetByReferenceType(string elementType) => $"{elementType}&";

    /// <inheritdoc />
    public string GetPointerType(string elementType) => $"{elementType}*";

    /// <inheritdoc />
    public string GetGenericInstantiation(string genericType, ImmutableArray<string> typeArguments) =>
        $"{genericType}<{string.Join(",", typeArguments)}>";

    /// <inheritdoc />
    public string GetGenericMethodParameter(object? genericContext, int index) => $"!!{index}";

    /// <inheritdoc />
    public string GetGenericTypeParameter(object? genericContext, int index) => $"!{index}";

    /// <inheritdoc />
    public string GetFunctionPointerType(MethodSignature<string> signature) => "delegate*";

    /// <inheritdoc />
    public string GetModifiedType(string modifier, string unmodifiedType, bool isRequired) => unmodifiedType;

    /// <inheritdoc />
    public string GetPinnedType(string elementType) => elementType;

    /// <inheritdoc />
    public string GetTypeFromSerializedName(string name) => name;
}

/// <summary>Default signature-keyed comparer.</summary>
public sealed class ApiComparer : IApiComparer
{
    /// <inheritdoc />
    public IReadOnlyList<ApiChange> Compare(ApiSurface baseline, ApiSurface candidate)
    {
        ArgumentNullException.ThrowIfNull(baseline);
        ArgumentNullException.ThrowIfNull(candidate);

        // SortedSet keeps the union of keys in ordinal order, so the output is deterministic.
        var signatures = new SortedSet<string>(baseline.Members.Keys, StringComparer.Ordinal);
        signatures.UnionWith(candidate.Members.Keys);

        var changes = new List<ApiChange>();
        foreach (var signature in signatures)
        {
            var inBaseline = baseline.Members.TryGetValue(signature, out var before);
            var inCandidate = candidate.Members.TryGetValue(signature, out var after);

            if (!inBaseline)
            {
                changes.Add(new ApiChange(ApiChangeKind.Added, signature, ChangeSeverity.None, string.Empty));
            }
            else if (!inCandidate)
            {
                changes.Add(new ApiChange(ApiChangeKind.Removed, signature, ChangeSeverity.None, string.Empty));
            }
            else if (!HasSameShape(before!, after!))
            {
                changes.Add(new ApiChange(ApiChangeKind.Modified, signature, ChangeSeverity.None, string.Empty));
            }
        }

        return changes;
    }

    private static bool HasSameShape(ApiMember before, ApiMember after) =>
        before.Kind == after.Kind
        && before.IsObsolete == after.IsObsolete
        && string.Equals(before.DeclaringType, after.DeclaringType, StringComparison.Ordinal);
}

/// <summary>Classifier implementing SemVer 2.0 rules for .NET public APIs.</summary>
public sealed class SemVerBreakingChangeClassifier : IBreakingChangeClassifier
{
    /// <inheritdoc />
    public ApiChange Classify(ApiChange change, ApiSurface baseline, ApiSurface candidate, ApiDiffOptions options)
    {
        ArgumentNullException.ThrowIfNull(change);
        ArgumentNullException.ThrowIfNull(baseline);
        ArgumentNullException.ThrowIfNull(candidate);
        ArgumentNullException.ThrowIfNull(options);

        return change.Kind switch
        {
            ApiChangeKind.Added => change with
            {
                Severity = ChangeSeverity.Additive,
                Rationale = "New public member; consumers unaffected.",
            },
            ApiChangeKind.Removed => ClassifyRemoval(change, baseline, options),
            ApiChangeKind.Modified => ClassifyModification(change, baseline, candidate),
            _ => throw new ArgumentOutOfRangeException(nameof(change), change.Kind, "Unknown change kind."),
        };
    }

    private static ApiChange ClassifyRemoval(ApiChange change, ApiSurface baseline, ApiDiffOptions options)
    {
        if (options.AllowRemovingObsoleteMembers && baseline.Members[change.Member].IsObsolete)
        {
            return change with
            {
                Severity = ChangeSeverity.None,
                Rationale = "Member was [Obsolete] in the baseline; removal allowed by the [Obsolete] policy (AllowRemovingObsoleteMembers).",
            };
        }

        return change with
        {
            Severity = ChangeSeverity.Breaking,
            Rationale = "Public member removed; consumers calling it will fail to compile or load.",
        };
    }

    private static ApiChange ClassifyModification(ApiChange change, ApiSurface baseline, ApiSurface candidate)
    {
        if (!baseline.Members.TryGetValue(change.Member, out var before)
            || !candidate.Members.TryGetValue(change.Member, out var after))
        {
            throw new ArgumentException($"Modified change '{change.Member}' must exist in both surfaces.", nameof(change));
        }

        var sameKindAndType = before.Kind == after.Kind
            && string.Equals(before.DeclaringType, after.DeclaringType, StringComparison.Ordinal);

        // Adding or removing [Obsolete] alone leaves the member callable with the same signature.
        if (sameKindAndType && !before.IsObsolete && after.IsObsolete)
        {
            return change with
            {
                Severity = ChangeSeverity.None,
                Rationale = "Member marked obsolete; still callable.",
            };
        }

        if (sameKindAndType && before.IsObsolete && !after.IsObsolete)
        {
            return change with
            {
                Severity = ChangeSeverity.None,
                Rationale = "Member is no longer marked obsolete; still callable.",
            };
        }

        return change with
        {
            Severity = ChangeSeverity.Breaking,
            Rationale = "Signature or shape changed.",
        };
    }

    /// <inheritdoc />
    public SemVerBump ComputeRequiredBump(IEnumerable<ApiChange> changes)
    {
        ArgumentNullException.ThrowIfNull(changes);

        // Materialize once so the input sequence is enumerated a single time.
        var active = changes.Where(change => !change.IsSuppressed).ToList();
        if (active.Count == 0)
        {
            return SemVerBump.None;
        }

        if (active.Any(change => change.Severity == ChangeSeverity.Breaking))
        {
            return SemVerBump.Major;
        }

        if (active.Any(change => change.Severity == ChangeSeverity.Additive))
        {
            return SemVerBump.Minor;
        }

        return SemVerBump.Patch;
    }
}
