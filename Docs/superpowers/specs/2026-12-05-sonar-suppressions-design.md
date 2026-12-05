# Remove Sonar Integration

## Goal

Remove the Sonar integration from the project while preserving the built-in
.NET code-analysis rules and their existing behavior.

## Scope

The cleanup covers:

- `SonarAnalyzer.CSharp` package references in production projects.
- `SonarLint.xml` additional-file references and the configuration file.
- Sonar rule entries (`Sxxx`) in `.editorconfig`.
- Sonar-specific documentation and `Sxxx` suppression attributes.

The built-in .NET analyzer configuration and suppressions, including `CA1502`
and `CA1506`, remain unchanged.

## Design

1. Remove `SonarAnalyzer.CSharp` and `SonarLint.xml` references from the four
   production project files.
2. Delete `SonarLint.xml` and remove its `Sxxx` entries from `.editorconfig`.
3. Remove only `Sxxx` suppression attributes from source files.
4. Update architecture documentation so it no longer claims Sonar is part of
   the active quality configuration.
5. Do not refactor methods, change public contracts, alter runtime behavior, or
   change unrelated analyzer severities.

## Validation

- Search projects, configuration, source, and documentation to confirm no
  active Sonar references remain.
- Build all four production projects.
- Run the unit test suite and the focused integration suite.
- Run `git diff --check`.
- Confirm built-in .NET analyzer configuration and suppressions remain present.

## Out of Scope

- Refactoring methods to eliminate existing code-quality findings.
- Removing all `SuppressMessage` attributes.
- Removing or changing built-in .NET analyzers and `CodeMetricsConfig.txt`.
- Modifying historical reports or unrelated pre-existing worktree changes.
