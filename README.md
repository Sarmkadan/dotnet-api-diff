# dotnet-api-diff

Detect breaking API changes between NuGet package versions as a CI gate.

`dotnet-api-diff` loads two versions of an assembly (from a NuGet package or a local `.dll`),
extracts their public API surface, compares them and classifies every difference by
[SemVer](https://semver.org/) impact: **major** (breaking), **minor** (additive) or **none**.
Plug it into your pipeline to fail the build when a "patch" release removes a public method.

## Features

- Extracts the public API surface of an assembly via metadata only (no assembly execution)
- Compares two surfaces and reports added, removed and changed types and members
- Classifies each change as breaking / non-breaking with a rationale
- Computes the minimum SemVer bump required and validates it against the declared version
- Resolves package versions directly from NuGet feeds (`PackageId@Version`) or local files
- Suppression file for intentional breaks (`api-diff.suppressions.json`)
- Machine-readable (JSON) and human-readable (Markdown) reports for CI logs and PR comments
- Non-zero exit code on unaccepted breaking changes - ready to use as a gate

## Quick start

```csharp
using DotnetApiDiff;

var options = new ApiDiffOptions
{
    Baseline = ApiSource.FromNuGet("MyCompany.Sdk", "2.3.0"),
    Candidate = ApiSource.FromFile("artifacts/MyCompany.Sdk.dll"),
    DeclaredVersion = "2.4.0",
    FailOnBreaking = true,
};

IApiDiffEngine engine = new ApiDiffEngine();
ApiDiffResult result = await engine.CompareAsync(options);

Console.WriteLine($"Required bump: {result.RequiredBump}");
foreach (ApiChange change in result.Changes)
{
    Console.WriteLine($"[{change.Severity}] {change.Kind}: {change.Member}");
}

return result.IsCompatibleWithDeclaredVersion ? 0 : 1;
```

## Configuration

All settings live on `ApiDiffOptions`. `Baseline` and `Candidate` are required; every other property has a default.

| Property | Type | Default | Description |
|----------|------|---------|-------------|
| `Baseline` | `ApiSource` | required | The baseline (previously released) assembly. |
| `Candidate` | `ApiSource` | required | The candidate (new) assembly to compare against the baseline. |
| `DeclaredVersion` | `string?` | `null` | The version the candidate claims to be (e.g. `2.4.0`). When set, the result reports whether that version is compatible with the detected changes. |
| `SuppressionsFile` | `string?` | `null` | Path to a JSON suppression file listing accepted breaking changes. |
| `FailOnBreaking` | `bool` | `true` | Whether the engine should treat unaccepted breaking changes as a failure. |
| `AllowRemovingObsoleteMembers` | `bool` | `false` | Whether members marked `[Obsolete]` in the baseline may be removed without a major bump. |
| `IgnoreInternalNamespaces` | `bool` | `true` | Whether types in namespaces ending with `.Internal` are excluded from the comparison. |
| `PackageCacheDirectory` | `string?` | `null` | Optional directory used to cache downloaded NuGet packages. |

### Sources

A source is either a local assembly file or a NuGet package version:

```csharp
// Local file
ApiSource.FromFile("bin/Release/net8.0/Acme.Sdk.dll");

// NuGet package from a custom feed (the feed parameter defaults to nuget.org)
ApiSource.FromNuGet("Acme.Sdk", "2.3.0", "https://pkgs.dev.azure.com/acme/_packaging/feed/nuget/v3/index.json");
```

### Suppressions

Intentional breaking changes can be accepted in a file referenced by `SuppressionsFile`:

```json
{
  "suppressions": [
    {
      "member": "M:Acme.Sdk.Client.Connect(System.String)",
      "kind": "Removed",
      "justification": "Replaced by ConnectAsync; announced in 2.x deprecation notice"
    }
  ]
}
```

Each entry needs a `member` signature and a non-empty `justification`. Suppressed changes stay in `ApiDiffResult.Changes` with `IsSuppressed = true`, but they are excluded from `BreakingChanges` and do not contribute to `RequiredBump`.

## Using as a CI gate

The gate compares a released package version with the candidate assembly you are about to ship, and fails the job when the
changes need a larger SemVer bump than the version you declared.

### Reading `ApiDiffResult`

`ApiDiffEngine.CompareAsync` returns an `ApiDiffResult` (see `src/dotnet-api-diff/ApiDiffResult.cs`):

- `Changes` - every detected `ApiChange`, including suppressed ones (`IsSuppressed = true`). Use it for reporting.
- `BreakingChanges` - only unsuppressed changes with `Severity == ChangeSeverity.Breaking`.
- `HasBreakingChanges` - `true` when `BreakingChanges` is not empty.
- `RequiredBump` - the minimum `SemVerBump` (`None`, `Patch`, `Minor` or `Major`) implied by the unsuppressed changes.
  `None` means there are no unsuppressed changes; changes with `ChangeSeverity.None` alone give `Patch`.
- `IsCompatibleWithDeclaredVersion` - `true` when `ApiDiffOptions.DeclaredVersion` satisfies `RequiredBump`, or when no
  declared version was set. The baseline version is the NuGet package version for NuGet sources and the assembly version for file sources. While the baseline is `0.x`, a `Major` requirement is also satisfied by a minor increase.

Gate on `HasBreakingChanges` and `IsCompatibleWithDeclaredVersion`, not on the number of entries in `Changes`: additive
changes are expected in a minor release.

### What the changes mean

Each `ApiChange` has a `Kind` (`ApiChangeKind`) and a `Severity` (`ChangeSeverity`). `Member` is the canonical signature
with a prefix for the member type (`T:` type, `M:` method or constructor, `P:` property, `F:` field, `E:` event). Method
signatures contain parameter types but not return types, so a `Modified` change is produced when a member's
`[Obsolete]` state or declaring type changes. Adding or removing `[Obsolete]` alone is `None`; any other modification is `Breaking`. A generic method carries a doc-comment-style arity marker (` ``N `, for example `M:Acme.Sdk.Client.Convert``1(System.String)`), and a property with index parameters lists them in parentheses (for example `P:Acme.Sdk.Grid.Item(System.Int32)`); plain properties have no parentheses.

| `Kind` | `Severity` | Example `Member` | Rationale (as reported) |
|--------|------------|------------------|-------------------------|
| `Added` | `Additive` | `M:Acme.Sdk.Client.ConnectAsync(System.String)` | New public member; consumers unaffected. |
| `Removed` | `Breaking` | `P:Acme.Sdk.Client.Timeout` | Public member removed; consumers calling it will fail to compile or load. |
| `Removed` | `None` | `M:Acme.Sdk.Client.Connect(System.String)`, `[Obsolete]` in the baseline, with `AllowRemovingObsoleteMembers` set | Member was [Obsolete] in the baseline; removal allowed by the [Obsolete] policy (AllowRemovingObsoleteMembers). |
| `Modified` | `None` | `T:Acme.Sdk.LegacyClient`, which gained `[Obsolete]` | Member marked obsolete; still callable. |
| `Modified` | `None` | `M:Acme.Sdk.Client.Send(System.String)`, which lost its `[Obsolete]` | Member is no longer marked obsolete; still callable. |

### Console gate

Create a console project at `tools/ApiGate` that references the `dotnet-api-diff` package. The program takes the path of the
candidate assembly as its argument and reads the declared version from the `DECLARED_VERSION` environment variable.

```csharp
using DotnetApiDiff;

// Last released version of the package; the candidate is compared against it.
const string previousVersion = "2.3.0";

// The version the candidate claims to be, e.g. "2.4.0". Unset means no version check.
string? declaredVersion = Environment.GetEnvironmentVariable("DECLARED_VERSION");

var options = new ApiDiffOptions
{
    Baseline = ApiSource.FromNuGet("Acme.Sdk", previousVersion),
    Candidate = ApiSource.FromFile(args[0]),
    DeclaredVersion = declaredVersion,
    FailOnBreaking = true,
};

ApiDiffResult result = await new ApiDiffEngine().CompareAsync(options);

foreach (ApiChange change in result.Changes)
{
    Console.WriteLine($"[{change.Severity}] {change.Kind} {change.Member} - {change.Rationale}");
}

Console.WriteLine($"Required bump: {result.RequiredBump}");

if (result.HasBreakingChanges && options.FailOnBreaking)
{
    return 1;
}

if (!result.IsCompatibleWithDeclaredVersion)
{
    return 2;
}

return 0;
```

`ApiDiffResultExtensions.ToExitCode(result, options)` returns the same codes if you prefer a single call.

### GitHub Actions step

Run the gate after the package has been built into `artifacts/`:

```yaml
      # Exit codes from tools/ApiGate:
      #   0 - no unsuppressed breaking changes, and the declared version satisfies the required SemVer bump
      #   1 - unsuppressed breaking change(s) found
      #   2 - the declared version is lower than the required SemVer bump
      # Any other non-zero code means the gate itself failed. The step fails on every non-zero code.
      - name: API compatibility gate
        env:
          DECLARED_VERSION: 2.4.0
        run: dotnet run --project tools/ApiGate -- artifacts/Acme.Sdk.dll
```

## Installation

```bash
dotnet add package dotnet-api-diff
```

Requires .NET 8.0 or later.

## Building from source

```bash
git clone <repo-url>
cd dotnet-api-diff
dotnet build
dotnet test
```

## Status

Early scaffold. Public API shape is defined; implementation is in progress.

## License

MIT - see [LICENSE](LICENSE).
