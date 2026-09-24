# dotnet-api-diff

Library that detects breaking public-API changes between two versions of a .NET assembly
(NuGet package or local dll) and classifies them by SemVer impact, for use as a CI gate.

## Commands

```bash
dotnet build                              # build everything (TreatWarningsAsErrors on)
dotnet test                               # run xunit tests
dotnet test --filter "FullyQualifiedName~ApiDiffEngine"
dotnet pack src/dotnet-api-diff -c Release -o artifacts
```

## Layout

```
dotnet-api-diff.slnx
Directory.Build.props        # shared: Nullable, LangVersion latest, TreatWarningsAsErrors
src/dotnet-api-diff/         # the library (namespace DotnetApiDiff, PackageId dotnet-api-diff)
tests/dotnet-api-diff.Tests/ # xunit tests
```

## Architecture

Pipeline: `ApiSource` -> `IApiSurfaceExtractor` -> `ApiSurface` (x2) -> `IApiComparer` -> `ApiChange[]`
-> `IBreakingChangeClassifier` -> severities -> `ApiDiffResult`.

- `IApiSurfaceExtractor` - reads the public surface of an assembly (metadata-only, no loading into the runtime).
- `IApiComparer` - structural diff of two `ApiSurface` instances; produces raw `ApiChange` records.
- `IBreakingChangeClassifier` - assigns `ChangeSeverity` (Breaking / Additive / None) using SemVer rules.
- `IApiDiffEngine` / `ApiDiffEngine` - orchestrates the pipeline; the single entry point for consumers.
- `ApiDiffOptions` - all knobs: sources, declared version, suppressions, fail policy.

## Conventions

- File-scoped namespaces, braces required, `_camelCase` private fields (enforced by `.editorconfig`).
- XML doc comments on all public members.
- No reflection-based assembly loading in the extractor: use `System.Reflection.Metadata`.
- Pure functions where possible; the engine is the only place with I/O.
- Tests: one class per production type, `Method_Scenario_Expectation` naming.
