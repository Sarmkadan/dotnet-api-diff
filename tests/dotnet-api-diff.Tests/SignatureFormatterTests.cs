namespace DotnetApiDiff.Tests;

public sealed class SignatureFormatterTests
{
    private const int RandomSeed = 20261211;
    private const int RandomNameCount = 200;
    private const string IdentifierStart = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz_";
    private const string IdentifierPart = IdentifierStart + "0123456789";

    [Fact]
    public void ForType_NonGeneric()
    {
        Assert.Equal("T:System.String", SignatureFormatter.ForType("System", "String"));
    }

    [Fact]
    public void ForType_Generic_AppendsSingleBacktickArity()
    {
        Assert.Equal(
            "T:System.Collections.Generic.Dictionary`2",
            SignatureFormatter.ForType("System.Collections.Generic", "Dictionary", 2));
    }

    [Theory]
    [InlineData(null, "String")]
    [InlineData("", "String")]
    [InlineData(" ", "String")]
    [InlineData("System", null)]
    [InlineData("System", "")]
    [InlineData("System", " ")]
    public void ForType_InvalidArguments_Throw(string? @namespace, string? name)
    {
        Assert.ThrowsAny<ArgumentException>(() => SignatureFormatter.ForType(@namespace!, name!));
    }

    [Fact]
    public void ForType_NegativeArity_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => SignatureFormatter.ForType("System", "String", -1));
    }

    [Fact]
    public void ForMethod_WithParameters()
    {
        Assert.Equal(
            "M:System.String.Join(System.String,System.String[])",
            SignatureFormatter.ForMethod("System.String", "Join", ["System.String", "System.String[]"]));
    }

    [Fact]
    public void ForMethod_NoParameters_OmitsParentheses()
    {
        Assert.Equal("M:Ns.T.Run", SignatureFormatter.ForMethod("Ns.T", "Run", []));
    }

    [Fact]
    public void ForMethod_Generic_AppendsDoubleBacktickArityBeforeParameters()
    {
        Assert.Equal("M:Ns.T.Map``2(!!0)", SignatureFormatter.ForMethod("Ns.T", "Map", ["!!0"], 2));
    }

    [Fact]
    public void ForMethod_CilConstructorName_IsNormalized()
    {
        Assert.Equal("M:Ns.T.#ctor(System.Int32)", SignatureFormatter.ForMethod("Ns.T", ".ctor", ["System.Int32"]));
    }

    [Fact]
    public void ForMethod_AlreadyNormalizedConstructor_Unchanged()
    {
        Assert.Equal("M:Ns.T.#ctor(System.Int32)", SignatureFormatter.ForMethod("Ns.T", "#ctor", ["System.Int32"]));
    }

    [Fact]
    public void ForMethod_StaticConstructorName_NotNormalized()
    {
        Assert.Equal("M:Ns.T..cctor", SignatureFormatter.ForMethod("Ns.T", ".cctor", []));
    }

    [Fact]
    public void ForMethod_NestedDeclaringType_KeepsPlus()
    {
        Assert.Equal("M:Ns.Outer+Inner.Run", SignatureFormatter.ForMethod("Ns.Outer+Inner", "Run", []));
    }

    [Fact]
    public void ForMethod_WhitespaceParameterType_ThrowsWithParamName()
    {
        var exception = Assert.Throws<ArgumentException>(
            () => SignatureFormatter.ForMethod("Ns.T", "Run", ["System.Int32", " "]));

        Assert.Equal("parameterTypes", exception.ParamName);
    }

    [Fact]
    public void ForMethod_NullParameterList_ThrowsArgumentNull()
    {
        Assert.Throws<ArgumentNullException>(() => SignatureFormatter.ForMethod("Ns.T", "Run", null!));
    }

    [Fact]
    public void ForMethod_NegativeArity_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => SignatureFormatter.ForMethod("Ns.T", "Run", [], -1));
    }

    [Fact]
    public void ForProperty_Plain()
    {
        Assert.Equal("P:Ns.T.Name", SignatureFormatter.ForProperty("Ns.T", "Name"));
    }

    [Fact]
    public void ForProperty_Indexer()
    {
        Assert.Equal(
            "P:Ns.T.Item(System.Int32,System.String)",
            SignatureFormatter.ForProperty("Ns.T", "Item", ["System.Int32", "System.String"]));
    }

    [Fact]
    public void ForProperty_EmptyIndexList_SameAsPlain()
    {
        Assert.Equal(
            SignatureFormatter.ForProperty("Ns.T", "Name"),
            SignatureFormatter.ForProperty("Ns.T", "Name", []));
    }

    [Fact]
    public void ForProperty_WhitespaceIndexType_ThrowsWithParamName()
    {
        var exception = Assert.Throws<ArgumentException>(
            () => SignatureFormatter.ForProperty("Ns.T", "Item", ["System.Int32", " "]));

        Assert.Equal("indexParameterTypes", exception.ParamName);
    }

    [Fact]
    public void ForField_Formats()
    {
        Assert.Equal(
            "F:System.Environment.SpecialFolder.Desktop",
            SignatureFormatter.ForField("System.Environment.SpecialFolder", "Desktop"));
    }

    [Fact]
    public void ForEvent_Formats()
    {
        Assert.Equal("E:System.AppDomain.ProcessExit", SignatureFormatter.ForEvent("System.AppDomain", "ProcessExit"));
    }

    [Theory]
    [InlineData("T:x", ApiMemberKind.Type)]
    [InlineData("M:x", ApiMemberKind.Method)]
    [InlineData("P:x", ApiMemberKind.Property)]
    [InlineData("F:x", ApiMemberKind.Field)]
    [InlineData("E:x", ApiMemberKind.Event)]
    public void TryParseKind_ValidPrefixes(string signature, ApiMemberKind expected)
    {
        Assert.True(SignatureFormatter.TryParseKind(signature, out var kind));
        Assert.Equal(expected, kind);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("T")]
    [InlineData("T;x")]
    [InlineData("X:y")]
    [InlineData("t:x")]
    [InlineData(":T")]
    [InlineData(" T:x")]
    public void TryParseKind_Invalid_ReturnsFalseAndDefault(string? signature)
    {
        Assert.False(SignatureFormatter.TryParseKind(signature!, out var kind));
        Assert.Equal(default(ApiMemberKind), kind);
    }

    [Fact]
    public void TryParseKind_PrefixOnly_ReturnsTrue()
    {
        Assert.True(SignatureFormatter.TryParseKind("T:", out var kind));
        Assert.Equal(ApiMemberKind.Type, kind);
    }

    [Fact]
    public void Formatted_Signatures_AreAcceptedByApiMember()
    {
        var signatures = new (string Signature, ApiMemberKind Kind)[]
        {
            (SignatureFormatter.ForType("System", "String"), ApiMemberKind.Type),
            (SignatureFormatter.ForMethod("Ns.T", "Run", []), ApiMemberKind.Method),
            (SignatureFormatter.ForProperty("Ns.T", "Item", ["System.Int32"]), ApiMemberKind.Property),
            (SignatureFormatter.ForField("Ns.T", "Value"), ApiMemberKind.Field),
            (SignatureFormatter.ForEvent("Ns.T", "Changed"), ApiMemberKind.Event),
        };

        foreach (var (signature, expectedKind) in signatures)
        {
            Assert.True(SignatureFormatter.TryParseKind(signature, out var kind), signature);
            Assert.Equal(expectedKind, kind);

            var member = new ApiMember(signature, kind, "Ns.T", false);
            Assert.Equal(signature, member.Signature);
        }
    }

    [Theory]
    [InlineData(ApiMemberKind.Type)]
    [InlineData(ApiMemberKind.Method)]
    [InlineData(ApiMemberKind.Property)]
    [InlineData(ApiMemberKind.Field)]
    [InlineData(ApiMemberKind.Event)]
    public void Formatted_Signatures_RoundTripKind_ForRandomNames(ApiMemberKind expected)
    {
        var random = new Random(RandomSeed);

        for (var i = 0; i < RandomNameCount; i++)
        {
            var signature = FormatRandom(expected, random);

            Assert.True(SignatureFormatter.TryParseKind(signature, out var kind), signature);
            Assert.Equal(expected, kind);
        }
    }

    private static string FormatRandom(ApiMemberKind kind, Random random)
    {
        var declaringType = RandomNamespace(random) + "." + RandomIdentifier(random);
        var name = RandomIdentifier(random);

        return kind switch
        {
            ApiMemberKind.Type => SignatureFormatter.ForType(RandomNamespace(random), name, random.Next(0, 4)),
            ApiMemberKind.Method => SignatureFormatter.ForMethod(
                declaringType, name, RandomTypeNames(random), random.Next(0, 4)),
            ApiMemberKind.Property => SignatureFormatter.ForProperty(
                declaringType, name, random.Next(2) == 0 ? null : RandomTypeNames(random)),
            ApiMemberKind.Field => SignatureFormatter.ForField(declaringType, name),
            ApiMemberKind.Event => SignatureFormatter.ForEvent(declaringType, name),
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unsupported member kind."),
        };
    }

    private static string RandomNamespace(Random random)
    {
        var segments = random.Next(1, 4);
        var parts = new string[segments];
        for (var i = 0; i < segments; i++)
        {
            parts[i] = RandomIdentifier(random);
        }

        return string.Join('.', parts);
    }

    private static IReadOnlyList<string> RandomTypeNames(Random random)
    {
        var count = random.Next(0, 4);
        var names = new string[count];
        for (var i = 0; i < count; i++)
        {
            names[i] = RandomIdentifier(random);
        }

        return names;
    }

    private static string RandomIdentifier(Random random)
    {
        var length = random.Next(1, 16);
        var chars = new char[length];
        chars[0] = IdentifierStart[random.Next(IdentifierStart.Length)];
        for (var i = 1; i < length; i++)
        {
            chars[i] = IdentifierPart[random.Next(IdentifierPart.Length)];
        }

        return new string(chars);
    }
}
