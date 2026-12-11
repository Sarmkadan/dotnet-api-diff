using DotnetApiDiff;
using DotnetApiDiff.Tests.ExtractorFixtures;

namespace DotnetApiDiff.Tests;

/// <summary>Holds the test assembly path and its extracted surface, so the file is read once for the whole class.</summary>
public sealed class ExtractorSurfaceFixture
{
    /// <summary>Initializes the fixture by extracting the surface of the test assembly with default options.</summary>
    public ExtractorSurfaceFixture()
    {
        AssemblyPath = typeof(Widget).Assembly.Location;
        var source = ApiSource.FromFile(AssemblyPath);
        var options = new ApiDiffOptions { Baseline = source, Candidate = source };
        Surface = new MetadataApiSurfaceExtractor().ExtractAsync(source, options).GetAwaiter().GetResult();
    }

    /// <summary>Gets the path of the test assembly on disk.</summary>
    public string AssemblyPath { get; }

    /// <summary>Gets the surface extracted with default options.</summary>
    public ApiSurface Surface { get; }
}

public sealed class MetadataApiSurfaceExtractorTests : IClassFixture<ExtractorSurfaceFixture>
{
    private const string P = "DotnetApiDiff.Tests.ExtractorFixtures.";

    private readonly ExtractorSurfaceFixture _fixture;

    public MetadataApiSurfaceExtractorTests(ExtractorSurfaceFixture fixture)
    {
        _fixture = fixture;
    }

    private IReadOnlyDictionary<string, ApiMember> Members => _fixture.Surface.Members;

    [Fact]
    public void ExtractAsync_AssemblyIdentity_ReadFromMetadata()
    {
        var assemblyName = typeof(Widget).Assembly.GetName();

        Assert.Equal(assemblyName.Name, _fixture.Surface.AssemblyName);
        Assert.Equal(assemblyName.Version, _fixture.Surface.AssemblyVersion);
    }

    [Fact]
    public void ExtractAsync_PublicTypes_Present()
    {
        Assert.True(Members.ContainsKey($"T:{P}Widget"));
        Assert.True(Members.ContainsKey($"T:{P}IShape"));
        Assert.True(Members.ContainsKey($"T:{P}Color"));
        Assert.True(Members.ContainsKey($"T:{P}Point"));
        Assert.True(Members.ContainsKey($"T:{P}Extensions"));
        Assert.True(Members.ContainsKey($"T:{P}OldWidget"));
    }

    [Fact]
    public void ExtractAsync_InternalAndPrivateTypes_Absent()
    {
        Assert.DoesNotContain(Members.Keys, key => key.Contains("NotApi", StringComparison.Ordinal));
        Assert.DoesNotContain(Members.Keys, key => key.Contains("Widget+Impl", StringComparison.Ordinal));
    }

    [Fact]
    public void ExtractAsync_NestedPublicType_UsesPlus()
    {
        Assert.True(Members.ContainsKey($"T:{P}Widget+Options"));
    }

    [Fact]
    public void ExtractAsync_Constructors_UseCilName()
    {
        Assert.True(Members.ContainsKey($"M:{P}Widget..ctor()"));
        Assert.True(Members.ContainsKey($"M:{P}Widget..ctor(System.Int32)"));
    }

    [Fact]
    public void ExtractAsync_Method_ParameterTypesAreFullNames()
    {
        Assert.True(Members.ContainsKey($"M:{P}Widget.Run(System.String,System.Int32)"));
    }

    [Fact]
    public void ExtractAsync_ArrayRefAndOutParameters()
    {
        Assert.True(Members.ContainsKey($"M:{P}Widget.Fill(System.Int32[],System.Int32&,System.Boolean&)"));
    }

    [Fact]
    public void ExtractAsync_ProtectedAndProtectedInternal_Present()
    {
        Assert.True(Members.ContainsKey($"M:{P}Widget.OnRun()"));
        Assert.True(Members.ContainsKey($"M:{P}Widget.Shared()"));
        Assert.True(Members.ContainsKey($"F:{P}Widget.Reserved"));
    }

    [Fact]
    public void ExtractAsync_InternalPrivateAndPrivateProtected_Absent()
    {
        Assert.False(Members.ContainsKey($"M:{P}Widget.Inside()"));
        Assert.False(Members.ContainsKey($"M:{P}Widget.Secret()"));
        Assert.False(Members.ContainsKey($"M:{P}Widget.Narrow()"));
        Assert.False(Members.ContainsKey($"F:{P}Widget.Hidden"));
        Assert.False(Members.ContainsKey($"F:{P}Widget._secret"));
    }

    [Fact]
    public void ExtractAsync_Property_PresentWithAccessors()
    {
        Assert.True(Members.ContainsKey($"P:{P}Widget.Name"));
        Assert.True(Members.ContainsKey($"M:{P}Widget.get_Name()"));
        Assert.True(Members.ContainsKey($"M:{P}Widget.set_Name(System.String)"));
    }

    [Fact]
    public void ExtractAsync_Event_Present()
    {
        Assert.True(Members.ContainsKey($"E:{P}Widget.Changed"));
    }

    [Fact]
    public void ExtractAsync_EnumMembers_AreFields()
    {
        Assert.True(Members.ContainsKey($"F:{P}Color.Red"));
        Assert.Equal(ApiMemberKind.Field, Members[$"F:{P}Color.Red"].Kind);
    }

    [Fact]
    public void ExtractAsync_ExtensionMethod_IsPlainStaticMethod()
    {
        Assert.True(Members.ContainsKey($"M:{P}Extensions.Twice(System.Int32)"));
    }

    [Fact]
    public void ExtractAsync_ObsoleteMethodAndType_Flagged()
    {
        Assert.True(Members[$"M:{P}Widget.Legacy()"].IsObsolete);
        Assert.True(Members[$"T:{P}OldWidget"].IsObsolete);
        Assert.False(Members[$"M:{P}Widget.Run(System.String,System.Int32)"].IsObsolete);
    }

    [Fact]
    public void ExtractAsync_MemberMetadata_KindAndDeclaringType()
    {
        var run = Members[$"M:{P}Widget.Run(System.String,System.Int32)"];

        Assert.Equal(ApiMemberKind.Method, run.Kind);
        Assert.Equal($"{P}Widget", run.DeclaringType);
    }

    [Fact]
    public async Task ExtractAsync_InternalNamespace_ExcludedByDefault()
    {
        var surface = await ExtractAsync(_fixture.AssemblyPath, new ApiDiffOptions
        {
            Baseline = ApiSource.FromFile(_fixture.AssemblyPath),
            Candidate = ApiSource.FromFile(_fixture.AssemblyPath),
        });

        Assert.False(surface.Members.ContainsKey($"T:{P}Internal.Plumbing"));
    }

    [Fact]
    public async Task ExtractAsync_InternalNamespace_IncludedWhenOptionOff()
    {
        var surface = await ExtractAsync(_fixture.AssemblyPath, new ApiDiffOptions
        {
            Baseline = ApiSource.FromFile(_fixture.AssemblyPath),
            Candidate = ApiSource.FromFile(_fixture.AssemblyPath),
            IgnoreInternalNamespaces = false,
        });

        Assert.True(surface.Members.ContainsKey($"T:{P}Internal.Plumbing"));
    }

    [Fact]
    public void ExtractAsync_Keys_EqualMemberSignatures_AndSortedOrdinally()
    {
        var keys = Members.Keys.ToList();

        Assert.All(Members, pair => Assert.Equal(pair.Key, pair.Value.Signature));
        Assert.Equal(keys.OrderBy(key => key, StringComparer.Ordinal), keys);
    }

    [Fact]
    public void ExtractAsync_NoCompilerGeneratedNames()
    {
        Assert.DoesNotContain(Members.Keys, key => key.Contains('<'));
    }

    [Fact]
    public async Task ExtractAsync_TwiceOnSameFile_EqualKeySets()
    {
        var source = ApiSource.FromFile(_fixture.AssemblyPath);
        var options = new ApiDiffOptions { Baseline = source, Candidate = source };

        var first = await new MetadataApiSurfaceExtractor().ExtractAsync(source, options);
        var second = await new MetadataApiSurfaceExtractor().ExtractAsync(source, options);

        Assert.Equal(first.Members.Keys.ToList(), second.Members.Keys.ToList());
    }

    [Fact]
    public async Task ExtractAsync_NuGetSource_ThrowsNotSupported()
    {
        var source = ApiSource.FromNuGet("Some.Package", "1.0.0");
        var options = new ApiDiffOptions { Baseline = source, Candidate = source };

        var ex = await Assert.ThrowsAsync<NotSupportedException>(() =>
            new MetadataApiSurfaceExtractor().ExtractAsync(source, options));

        Assert.Equal("NuGet sources require a package resolver", ex.Message);
    }

    [Fact]
    public async Task ExtractAsync_MissingFile_ThrowsFileNotFoundWithFileName()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "missing.dll");
        var source = ApiSource.FromFile(path);
        var options = new ApiDiffOptions { Baseline = source, Candidate = source };

        var ex = await Assert.ThrowsAsync<FileNotFoundException>(() =>
            new MetadataApiSurfaceExtractor().ExtractAsync(source, options));

        Assert.Equal(path, ex.FileName);
        Assert.Contains(path, ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ExtractAsync_NotAPeFile_ThrowsBadImageFormat()
    {
        var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, "x.dll");
            await File.WriteAllTextAsync(path, "not a dll");
            var source = ApiSource.FromFile(path);
            var options = new ApiDiffOptions { Baseline = source, Candidate = source };

            await Assert.ThrowsAsync<BadImageFormatException>(() =>
                new MetadataApiSurfaceExtractor().ExtractAsync(source, options));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task ExtractAsync_CancelledToken_ThrowsOperationCanceled()
    {
        var source = ApiSource.FromFile(_fixture.AssemblyPath);
        var options = new ApiDiffOptions { Baseline = source, Candidate = source };
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            new MetadataApiSurfaceExtractor().ExtractAsync(source, options, cts.Token));
    }

    [Fact]
    public async Task ExtractAsync_NullSource_Throws()
    {
        var options = new ApiDiffOptions
        {
            Baseline = ApiSource.FromFile(_fixture.AssemblyPath),
            Candidate = ApiSource.FromFile(_fixture.AssemblyPath),
        };

        await Assert.ThrowsAsync<ArgumentNullException>(() =>
            new MetadataApiSurfaceExtractor().ExtractAsync(null!, options));
    }

    [Fact]
    public async Task ExtractAsync_NullOptions_Throws()
    {
        var source = ApiSource.FromFile(_fixture.AssemblyPath);

        await Assert.ThrowsAsync<ArgumentNullException>(() =>
            new MetadataApiSurfaceExtractor().ExtractAsync(source, null!));
    }

    private static Task<ApiSurface> ExtractAsync(string path, ApiDiffOptions options) =>
        new MetadataApiSurfaceExtractor().ExtractAsync(ApiSource.FromFile(path), options);
}
