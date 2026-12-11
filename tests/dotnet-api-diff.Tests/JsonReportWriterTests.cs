using System.Text;
using System.Text.Json;
using DotnetApiDiff;

namespace DotnetApiDiff.Tests;

public sealed class JsonReportWriterTests
{
    private const string GenericMember = "M:Acme.Repo`1.Find(System.Collections.Generic.List<System.String>)";
    private const string NonAsciiMember = "T:Acme.Größe";

    private static ApiDiffResult Result(params ApiChange[] changes)
    {
        var baseline = new ApiSurface("Acme.Sdk", new Version(2, 3, 0, 0), Members("T:Acme.Foo", "T:Acme.Bar"));
        var candidate = new ApiSurface("Acme.Sdk", new Version(2, 4, 0, 0), Members("T:Acme.Foo", "T:Acme.Bar", "T:Acme.Baz"));
        return new ApiDiffResult(baseline, candidate, changes, SemVerBump.Major, false);
    }

    private static IReadOnlyDictionary<string, ApiMember> Members(params string[] signatures) =>
        signatures.ToDictionary(s => s, s => new ApiMember(s, ApiMemberKind.Type, "Acme", false));

    private static ApiChange Change(ApiChangeKind kind, string member, ChangeSeverity severity, bool suppressed = false) =>
        new(kind, member, severity, "rationale", suppressed);

    private static async Task<string> WriteAsyncToString(JsonReportWriter writer, ApiDiffResult result)
    {
        using var stream = new MemoryStream();
        await writer.WriteAsync(result, stream);
        return Encoding.UTF8.GetString(stream.ToArray());
    }

    [Fact]
    public void Write_TopLevel_HasExactlyDocumentedProperties()
    {
        using JsonDocument doc = JsonDocument.Parse(new JsonReportWriter().Write(Result()));

        string[] names = doc.RootElement.EnumerateObject().Select(p => p.Name).ToArray();

        Assert.Equal(
            new[] { "baseline", "candidate", "requiredBump", "isCompatibleWithDeclaredVersion", "hasBreakingChanges", "summary", "changes" },
            names);
    }

    [Fact]
    public void Write_Surface_WritesNameFourPartVersionAndMemberCount()
    {
        using JsonDocument doc = JsonDocument.Parse(new JsonReportWriter().Write(Result()));
        JsonElement root = doc.RootElement;

        Assert.Equal("Acme.Sdk", root.GetProperty("baseline").GetProperty("assemblyName").GetString());
        Assert.Equal("2.3.0.0", root.GetProperty("baseline").GetProperty("assemblyVersion").GetString());
        Assert.Equal(2, root.GetProperty("baseline").GetProperty("memberCount").GetInt32());
        Assert.Equal(3, root.GetProperty("candidate").GetProperty("memberCount").GetInt32());
    }

    [Fact]
    public void Write_Enums_AreStrings()
    {
        using JsonDocument doc = JsonDocument.Parse(new JsonReportWriter().Write(
            Result(Change(ApiChangeKind.Removed, "T:Acme.Foo", ChangeSeverity.Breaking))));
        JsonElement root = doc.RootElement;
        JsonElement first = root.GetProperty("changes")[0];

        Assert.Equal("Major", root.GetProperty("requiredBump").GetString());
        Assert.Equal("Removed", first.GetProperty("kind").GetString());
        Assert.Equal("Breaking", first.GetProperty("severity").GetString());
    }

    [Fact]
    public void Write_Changes_SortedByMemberOrdinal()
    {
        using JsonDocument doc = JsonDocument.Parse(new JsonReportWriter().Write(Result(
            Change(ApiChangeKind.Added, "T:b", ChangeSeverity.Additive),
            Change(ApiChangeKind.Added, "T:B", ChangeSeverity.Additive),
            Change(ApiChangeKind.Added, "T:a", ChangeSeverity.Additive))));

        string[] members = doc.RootElement.GetProperty("changes").EnumerateArray()
            .Select(c => c.GetProperty("member").GetString()!)
            .ToArray();

        Assert.Equal(new[] { "T:B", "T:a", "T:b" }, members);
    }

    [Fact]
    public void Write_Summary_BreakingExcludesSuppressed_KindCountsIncludeSuppressed()
    {
        using JsonDocument doc = JsonDocument.Parse(new JsonReportWriter().Write(Result(
            Change(ApiChangeKind.Removed, "T:Acme.A", ChangeSeverity.Breaking),
            Change(ApiChangeKind.Removed, "T:Acme.B", ChangeSeverity.Breaking, suppressed: true),
            Change(ApiChangeKind.Added, "T:Acme.C", ChangeSeverity.Additive),
            Change(ApiChangeKind.Modified, "T:Acme.D", ChangeSeverity.None))));
        JsonElement summary = doc.RootElement.GetProperty("summary");

        Assert.Equal(1, summary.GetProperty("added").GetInt32());
        Assert.Equal(2, summary.GetProperty("removed").GetInt32());
        Assert.Equal(1, summary.GetProperty("modified").GetInt32());
        Assert.Equal(1, summary.GetProperty("breaking").GetInt32());
        Assert.Equal(1, summary.GetProperty("suppressed").GetInt32());
    }

    [Fact]
    public void Write_HasBreakingChanges_FalseWhenAllBreakingSuppressed()
    {
        using JsonDocument doc = JsonDocument.Parse(new JsonReportWriter().Write(Result(
            Change(ApiChangeKind.Removed, "T:Acme.A", ChangeSeverity.Breaking, suppressed: true))));

        Assert.False(doc.RootElement.GetProperty("hasBreakingChanges").GetBoolean());
        Assert.Equal(0, doc.RootElement.GetProperty("summary").GetProperty("breaking").GetInt32());
    }

    [Fact]
    public void Write_NoChanges_EmptyArrayAndZeroSummary()
    {
        using JsonDocument doc = JsonDocument.Parse(new JsonReportWriter().Write(Result()));
        JsonElement root = doc.RootElement;
        JsonElement summary = root.GetProperty("summary");

        Assert.Equal(0, root.GetProperty("changes").GetArrayLength());
        Assert.Equal(0, summary.GetProperty("added").GetInt32());
        Assert.Equal(0, summary.GetProperty("removed").GetInt32());
        Assert.Equal(0, summary.GetProperty("modified").GetInt32());
        Assert.Equal(0, summary.GetProperty("breaking").GetInt32());
        Assert.Equal(0, summary.GetProperty("suppressed").GetInt32());
    }

    [Fact]
    public void Write_GenericSignature_RoundTripsThroughParser()
    {
        using JsonDocument doc = JsonDocument.Parse(new JsonReportWriter().Write(Result(
            Change(ApiChangeKind.Removed, GenericMember, ChangeSeverity.Breaking))));

        string member = doc.RootElement.GetProperty("changes")[0].GetProperty("member").GetString()!;

        Assert.Equal(GenericMember, member);
    }

    [Fact]
    public void Write_RationaleWithQuotesAndNewline_IsValidJson()
    {
        const string rationale = "say \"hi\"\nnext";
        string json = new JsonReportWriter().Write(Result(
            new ApiChange(ApiChangeKind.Removed, "T:Acme.A", ChangeSeverity.Breaking, rationale)));

        using JsonDocument doc = JsonDocument.Parse(json);

        Assert.Equal(rationale, doc.RootElement.GetProperty("changes")[0].GetProperty("rationale").GetString());
    }

    [Fact]
    public void Write_NonAsciiMember_RoundTrips()
    {
        using JsonDocument doc = JsonDocument.Parse(new JsonReportWriter().Write(Result(
            Change(ApiChangeKind.Added, NonAsciiMember, ChangeSeverity.Additive))));

        Assert.Equal(NonAsciiMember, doc.RootElement.GetProperty("changes")[0].GetProperty("member").GetString());
    }

    [Fact]
    public void Write_IsIndented()
    {
        string json = new JsonReportWriter().Write(Result(
            Change(ApiChangeKind.Added, "T:Acme.A", ChangeSeverity.Additive)));

        Assert.Contains("\n  ", json);
    }

    [Fact]
    public void Write_SameResultTwice_IsIdentical()
    {
        var writer = new JsonReportWriter();
        ApiDiffResult result = Result(
            Change(ApiChangeKind.Removed, "T:Acme.A", ChangeSeverity.Breaking),
            Change(ApiChangeKind.Added, "T:Acme.B", ChangeSeverity.Additive));

        Assert.Equal(writer.Write(result), writer.Write(result));
    }

    [Fact]
    public void Write_DoesNotMutateResultOrder()
    {
        ApiDiffResult result = Result(
            Change(ApiChangeKind.Removed, "T:c", ChangeSeverity.Breaking),
            Change(ApiChangeKind.Added, "T:a", ChangeSeverity.Additive),
            Change(ApiChangeKind.Modified, "T:b", ChangeSeverity.None));

        new JsonReportWriter().Write(result);

        Assert.Equal(new[] { "T:c", "T:a", "T:b" }, result.Changes.Select(c => c.Member));
    }

    [Fact]
    public async Task WriteAsync_ProducesSameJsonAsWrite()
    {
        var writer = new JsonReportWriter();
        ApiDiffResult result = Result(
            Change(ApiChangeKind.Removed, "T:Acme.A", ChangeSeverity.Breaking),
            Change(ApiChangeKind.Added, NonAsciiMember, ChangeSeverity.Additive));

        string asyncJson = await WriteAsyncToString(writer, result);

        Assert.Equal(writer.Write(result), asyncJson);
    }

    [Fact]
    public async Task WriteAsync_LeavesStreamOpen()
    {
        using var stream = new MemoryStream();

        await new JsonReportWriter().WriteAsync(Result(), stream);

        Assert.True(stream.CanWrite);
    }

    [Fact]
    public async Task WriteAsync_WritesUtf8WithoutBom()
    {
        using var stream = new MemoryStream();

        await new JsonReportWriter().WriteAsync(Result(), stream);
        byte[] bytes = stream.ToArray();

        Assert.Equal((byte)'{', bytes[0]);
    }

    [Fact]
    public void Write_NullResult_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new JsonReportWriter().Write(null!));
    }

    // The guards throw synchronously; ThrowsAsync captures that and surfaces it when awaited.
    [Fact]
    public async Task WriteAsync_NullResult_Throws()
    {
        await Assert.ThrowsAsync<ArgumentNullException>(() => new JsonReportWriter().WriteAsync(null!, new MemoryStream()));
    }

    [Fact]
    public async Task WriteAsync_NullDestination_Throws()
    {
        await Assert.ThrowsAsync<ArgumentNullException>(() => new JsonReportWriter().WriteAsync(Result(), null!));
    }
}
