# Contributing

## Build and test

```bash
dotnet restore
dotnet build            # warnings are errors
dotnet test
```

## Conventions

- C# with file-scoped namespaces, braces always, 4-space indentation (see `.editorconfig`).
- `Nullable` is enabled and warnings are treated as errors - the build must be clean.
- Every public type and member has an XML doc comment.
- One feature or fix per pull request; add or update tests in `tests/dotnet-api-diff.Tests`.

## Pull requests

1. Branch from `main` (`feat/...`, `fix/...`).
2. Keep commits focused; use conventional commit prefixes (`feat:`, `fix:`, `docs:`, `test:`, `refactor:`).
3. Make sure `dotnet build` and `dotnet test` pass locally.
4. Describe *what* changed and *why* in the PR description. Reference related issues.
