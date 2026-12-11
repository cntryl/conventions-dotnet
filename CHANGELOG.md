# Changelog

All notable changes to this project are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this project adheres to
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [1.0.6]

### Changed

- Analyzer hot paths reduce unnecessary syntax callbacks, large-body scanning work and repeated
  diagnostic-list allocations.
- Builds and tests target stable .NET 10 while analyzers use Roslyn 5.12.

## [1.0.5]

### Fixed

- `CNTRYL1002` code fixes now insert exactly one blank line at each control-flow boundary,
  including adjacent control-flow statements.
- Malformed declaration parameter lists are ignored and not rewritten.

## [1.0.4]

### Added

- Code fixes for `CNTRYL1001` and `CNTRYL1002`.
- `Cntryl.Conventions.CodeFixes` package containing Fix All support for general declaration
  wrapping and control-flow spacing diagnostics.

## [1.0.3]

### Added

- The general `Cntryl.Conventions.Analyzers` package with `CNTRYL1001` for atomic method and
  constructor parameter wrapping and `CNTRYL1002` for blank lines around control-flow blocks.
- A BenchmarkDotNet project measuring the general, testing and combined analyzer packages on
  representative .NET 11 source.

### Changed

- Package metadata, project names, CI smoke coverage and README guidance now consistently cover
  both general and test-specific conventions.
- Phase-comment matching reads candidate marker text without allocating a string for every
  syntax trivia match.
- Updated direct and transitive NuGet dependencies and central package pins.

## [1.0.2]

### Changed

- Builds and tests use .NET 11, Roslyn 5.12 and xUnit v3 on Microsoft.Testing.Platform.
  The packages require a Roslyn 5.12 or newer compiler or IDE. Restores use central package
  versions without NuGet lock files.
- Naming analysis caches options per source tree and avoids allocating a violation list
  for conforming names. A partial test gets one naming diagnostic at its defining declaration.
- Phase analysis verifies comment candidates against C# syntax. The fixer reuses the analyzer's
  marker information and batches eligible edits per document during Fix All.

### Fixed

- Both rules recognize test frameworks referenced through an extern alias. Naming validation
  reports empty outcomes, preconditions and actions between adjacent clause keywords.
- Naming Fix All handles distinct replacement names, updates references and checks same-type
  member conflicts. The structure fix preserves line endings and indentation and recognizes
  qualified framework assertions.

## [1.0.1]

### Changed

- `CNTRYL0002` now runs as a symbol action and reads the method body through its declaring
  syntax, so it no longer forces a semantic model for every method declaration. Measured on a
  20k-method project, its compile-time cost fell from 0.31 s to 0.04 s. Behaviour is unchanged.
- Phase-marker scanning stops once `// Arrange`, `// Act` and `// Assert` have all been found.

## [1.0.0]

### Added

- `CNTRYL0001` reports test methods that do not read as `Should<Outcome>Given<State>When<Action>`,
  with `Given` required and `When` optional by default. Both clauses are configurable per
  directory through `conventions_test_naming_require_given` and `conventions_test_naming_require_when`.
- `CNTRYL0002` reports test method bodies that do not carry ordered `// Arrange`, `// Act` and
  `// Assert` comments. Markers may carry trailing prose; expression-bodied tests are exempt.
- A code fix for `CNTRYL0002` that inserts the three phase comments, placing `// Assert` at the
  first asserting statement and `// Act` at the statement before it.
- A code fix for `CNTRYL0001` that renames a third-person test name to its `Should` form.
- xUnit, NUnit and MSTest attribute detection. Both analyzers stay inert in projects that
  reference no supported test framework.

[Unreleased]: https://github.com/cntryl/conventions-dotnet/compare/v1.0.6...HEAD
[1.0.6]: https://github.com/cntryl/conventions-dotnet/compare/v1.0.5...v1.0.6
[1.0.5]: https://github.com/cntryl/conventions-dotnet/compare/v1.0.4...v1.0.5
[1.0.4]: https://github.com/cntryl/conventions-dotnet/compare/v1.0.3...v1.0.4
[1.0.3]: https://github.com/cntryl/conventions-dotnet/compare/v1.0.2...v1.0.3
[1.0.2]: https://github.com/cntryl/conventions-dotnet/compare/v1.0.1...v1.0.2
[1.0.1]: https://github.com/cntryl/conventions-dotnet/compare/v1.0.0...v1.0.1
[1.0.0]: https://github.com/cntryl/conventions-dotnet/releases/tag/v1.0.0
