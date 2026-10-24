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
