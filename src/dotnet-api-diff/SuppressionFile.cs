using System.Text.Json;
using System.Text.Json.Serialization;

namespace DotnetApiDiff;

/// <summary>
/// A single accepted breaking change listed in a suppression file.
/// </summary>
/// <param name="Member">Canonical signature of the member, e.g. <c>M:Foo.Bar.Baz()</c>.</param>
/// <param name="Kind">The kind of change to accept, or <see langword="null"/> to accept any kind for <paramref name="Member"/>.</param>
/// <param name="Justification">Why the change is acceptable. Required so every suppression is documented.</param>
public sealed record SuppressionEntry(string Member, ApiChangeKind? Kind, string Justification);

/// <summary>
/// The parsed contents of an <c>api-diff.suppressions.json</c> file: the set of accepted breaking changes.
/// </summary>
/// <remarks>
/// Expected shape:
/// <code>
/// {
///   "suppressions": [
///     { "member": "M:Foo.Bar.Baz()", "kind": "Removed", "justification": "Deprecated in 1.4, removed in 2.0" }
///   ]
/// }
/// </code>
/// Property names are case-insensitive, comments are skipped and trailing commas are allowed.
/// </remarks>
public sealed class SuppressionFile
{
    private static readonly JsonSerializerOptions SerializerOptions = CreateSerializerOptions();

    /// <summary>Initializes a new instance of the <see cref="SuppressionFile"/> class with the given entries.</summary>
    /// <param name="entries">The suppression entries. They are copied, so later changes to the source collection do not affect this instance.</param>
    private SuppressionFile(IEnumerable<SuppressionEntry> entries)
    {
        Entries = entries.ToArray();
    }

    /// <summary>Gets a suppression file with no entries. Used when no suppression file is configured.</summary>
    public static SuppressionFile Empty { get; } = new(Array.Empty<SuppressionEntry>());

    /// <summary>Gets the accepted breaking changes, in the order they appear in the file.</summary>
    public IReadOnlyList<SuppressionEntry> Entries { get; }

    /// <summary>
    /// Reads and parses a suppression file from disk.
    /// </summary>
    /// <param name="path">Path to the suppression JSON file.</param>
    /// <param name="cancellationToken">A token to cancel the read.</param>
    /// <returns>The parsed suppression file.</returns>
    /// <exception cref="ArgumentException"><paramref name="path"/> is <see langword="null"/>, empty or whitespace.</exception>
    /// <exception cref="FileNotFoundException">No file exists at <paramref name="path"/>.</exception>
    /// <exception cref="InvalidDataException">The file is not valid JSON of the expected shape, or an entry is missing its <c>member</c> or <c>justification</c>.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled.</exception>
    public static async Task<SuppressionFile> LoadAsync(string path, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        if (!File.Exists(path))
        {
            throw new FileNotFoundException("Suppression file was not found.", path);
        }

        string json = await File.ReadAllTextAsync(path, cancellationToken).ConfigureAwait(false);
        return Parse(json);
    }

    /// <summary>
    /// Parses suppression JSON that has already been read into memory.
    /// </summary>
    /// <param name="json">The JSON text of a suppression file.</param>
    /// <returns>The parsed suppression file.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="json"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">The JSON is malformed, does not match the expected shape, or an entry is missing its <c>member</c> or <c>justification</c>.</exception>
    public static SuppressionFile Parse(string json)
    {
        ArgumentNullException.ThrowIfNull(json);

        SuppressionDocument? document;
        try
        {
            document = JsonSerializer.Deserialize<SuppressionDocument>(json, SerializerOptions);
        }
        catch (JsonException exception)
        {
            string message = exception.LineNumber is long line && exception.Path is string path
                ? $"Suppression file is not valid JSON of the expected shape (line {line + 1}, path '{path}'): {exception.Message}"
                : "Suppression file is not valid JSON of the expected shape.";
            throw new InvalidDataException(message, exception);
        }

        if (document is null)
        {
            throw new InvalidDataException("Suppression file must contain a JSON object.");
        }

        List<SuppressionDto> items = document.Suppressions ?? [];
        var entries = new List<SuppressionEntry>(items.Count);
        for (int index = 0; index < items.Count; index++)
        {
            SuppressionDto? dto = items[index];
            if (dto is null)
            {
                throw new InvalidDataException($"Suppression entry #{index} must be a JSON object.");
            }

            string? member = dto.Member?.Trim();
            if (string.IsNullOrEmpty(member))
            {
                throw new InvalidDataException($"Suppression entry #{index} must have a non-empty 'member'.");
            }

            string? justification = dto.Justification?.Trim();
            if (string.IsNullOrEmpty(justification))
            {
                throw new InvalidDataException($"Suppression entry #{index} for '{member}' must have a non-empty 'justification'.");
            }

            entries.Add(new SuppressionEntry(member, dto.Kind, justification));
        }

        return new SuppressionFile(entries);
    }

    private static JsonSerializerOptions CreateSerializerOptions()
    {
        var options = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
        };

        options.Converters.Add(new JsonStringEnumConverter(namingPolicy: null, allowIntegerValues: false));
        return options;
    }

    /// <summary>Root JSON object of a suppression file.</summary>
    private sealed class SuppressionDocument
    {
        /// <summary>Gets or sets the list of suppressions. Missing or <see langword="null"/> means none.</summary>
        public List<SuppressionDto>? Suppressions { get; set; }
    }

    /// <summary>One suppression as written in JSON, before validation.</summary>
    private sealed class SuppressionDto
    {
        /// <summary>Gets or sets the member signature.</summary>
        public string? Member { get; set; }

        /// <summary>Gets or sets the change kind, or <see langword="null"/> for any kind.</summary>
        public ApiChangeKind? Kind { get; set; }

        /// <summary>Gets or sets the justification.</summary>
        public string? Justification { get; set; }
    }
}
