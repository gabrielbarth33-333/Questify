# Non-blocking Sonar Suppression Cleanup

## Goal

Remove selected Sonar/code-smell `SuppressMessage` attributes without making
those diagnostics impediments to project builds or delivery.

## Scope

The cleanup covers source annotations suppressing:

- `S107` — excessive method or constructor parameters
- `S138` — methods that are too long
- `CA1502` — excessive complexity
- `CA1506` — excessive class coupling

Suppressions for .NET analyzer decisions such as globalization, platform
compatibility, enum design, and test-framework behavior remain unchanged.

## Design

1. Remove only the selected code-smell suppression attributes from production
   and test source files.
2. Keep the existing Sonar and code-metrics configuration so diagnostics remain
   enabled and visible.
3. Update `Directory.Build.props` so the selected diagnostic IDs are excluded
   from `TreatWarningsAsErrors`. They remain analyzer warnings and therefore
   visible in builds and IDEs, but do not prevent compilation or delivery.
4. Do not refactor methods, change public contracts, alter runtime behavior, or
   change unrelated analyzer severities.

## Validation

- Search source files to confirm no selected `SuppressMessage` attributes
  remain.
- Build all four production projects.
- Run the unit test suite and the focused integration suite.
- Run `git diff --check`.
- Confirm non-selected suppressions remain present.

## Out of Scope

- Refactoring methods to eliminate the underlying code-smell findings.
- Removing all `SuppressMessage` attributes.
- Changing Sonar thresholds or disabling the analyzers.
- Modifying historical reports or unrelated pre-existing worktree changes.
