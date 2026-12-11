using DotnetApiDiff;

namespace DotnetApiDiff.Tests;

public sealed class SuppressionFileParseTests
{
    [Fact]
    public void Parse_NullEntry_ThrowsInvalidData()
    {
        InvalidDataException exception = Assert.Throws<InvalidDataException>(
            () => SuppressionFile.Parse("{\"suppressions\":[null]}"));

        Assert.Contains("#0", exception.Message);
    }

    [Fact]
    public void Parse_IntegerKind_ThrowsInvalidData()
    {
        const string json = """
            {
              "suppressions": [
                { "member": "M:A.B()", "kind": 7, "justification": "x" }
              ]
            }
            """;

        Assert.Throws<InvalidDataException>(() => SuppressionFile.Parse(json));
    }

    [Fact]
    public void Parse_UnknownKindName_MessageHasLineNumber()
    {
        const string json = """
            {
              "suppressions": [
                { "member": "M:A.B()", "kind": "Deleted", "justification": "x" }
              ]
            }
            """;

        InvalidDataException exception = Assert.Throws<InvalidDataException>(() => SuppressionFile.Parse(json));

        Assert.Contains("line 3", exception.Message);
    }

    [Fact]
    public void Parse_MissingJustification_NamesEntryIndex()
    {
        const string json = """
            {
              "suppressions": [
                { "member": "M:A.B()", "kind": "Removed", "justification": "ok" },
                { "member": "M:A.C()", "kind": "Removed" }
              ]
            }
            """;

        InvalidDataException exception = Assert.Throws<InvalidDataException>(() => SuppressionFile.Parse(json));

        Assert.Contains("#1", exception.Message);
    }

    [Fact]
    public void Parse_WhitespaceAroundMember_IsTrimmed()
    {
        const string json = """{"suppressions":[{"member":" M:A.B() ","justification":"x"}]}""";

        SuppressionFile file = SuppressionFile.Parse(json);

        Assert.Equal("M:A.B()", file.Entries[0].Member);
    }

    [Fact]
    public void Parse_KindIsCaseInsensitive()
    {
        const string json = """{"suppressions":[{"member":"M:A.B()","kind":"removed","justification":"x"}]}""";

        SuppressionFile file = SuppressionFile.Parse(json);

        Assert.Equal(ApiChangeKind.Removed, file.Entries[0].Kind);
    }

    [Fact]
    public void Parse_KindOmitted_IsNull()
    {
        const string json = """{"suppressions":[{"member":"M:A.B()","justification":"x"}]}""";

        SuppressionFile file = SuppressionFile.Parse(json);

        Assert.Null(file.Entries[0].Kind);
    }

    [Fact]
    public void Parse_CommentsAndTrailingCommas_Accepted()
    {
        const string json = """
            {
              // accepted in 1.4
              "suppressions": [
                { "member": "M:A.B()", "justification": "x", }, /* trailing comma */
              ],
            }
            """;

        SuppressionFile file = SuppressionFile.Parse(json);

        Assert.Single(file.Entries);
    }

    [Fact]
    public void Parse_EmptyObject_ReturnsNoEntries()
    {
        SuppressionFile file = SuppressionFile.Parse("{}");

        Assert.Empty(file.Entries);
    }

    [Fact]
    public void Parse_JsonNullLiteral_ThrowsInvalidData()
    {
        Assert.Throws<InvalidDataException>(() => SuppressionFile.Parse("null"));
    }

    [Fact]
    public void Parse_RootArray_ThrowsInvalidData()
    {
        Assert.Throws<InvalidDataException>(() => SuppressionFile.Parse("[]"));
    }

    [Fact]
    public void Parse_EmptyString_ThrowsInvalidData()
    {
        Assert.Throws<InvalidDataException>(() => SuppressionFile.Parse(string.Empty));
    }

    [Fact]
    public void Parse_NullArgument_ThrowsArgumentNull()
    {
        Assert.Throws<ArgumentNullException>(() => SuppressionFile.Parse(null!));
    }

    [Fact]
    public async Task LoadAsync_MissingFile_ThrowsFileNotFoundWithPath()
    {
        string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "api-diff.suppressions.json");

        FileNotFoundException exception = await Assert.ThrowsAsync<FileNotFoundException>(
            () => SuppressionFile.LoadAsync(path));

        Assert.Equal(path, exception.FileName);
    }
}
