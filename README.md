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
