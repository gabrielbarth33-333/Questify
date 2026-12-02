# Phase 3 final review fixes — R2

Data: 2026-12-01

## Corrections

- Updated Login and user-profile integration expectations to the current
  contract: rate-limit responses use the generic PT-BR detail
  `Limite de requisições excedido.` and unknown JSON properties on protected
  profile updates return `400 validation_error`.
- Standardized optimistic-concurrency failures on the documented code
  `concurrency_conflict` in `UnitOfWork` and integration coverage.
- Enforced the ActivityEvaluation boundary invariant that `input_hash` is
  exactly 64 lowercase hexadecimal characters. The hash calculator already
  emits canonical lowercase hexadecimal.

## TDD and focused evidence

- RED: `CreateEvaluation_RejectsUppercaseHash` failed against the previous
  `Uri.IsHexDigit` validation because uppercase hexadecimal was accepted.
- GREEN: `ActivityEvaluationTests` — 20 passed, 0 failed.
- Focused integration tests (`LoginTests|UserProfileTests`) — 15 passed,
  0 failed.
- Full integration suite — 55 passed, 0 failed.

## Validation

- UnitTests Release: **470 passed, 0 failed, 0 skipped**.
- `Questify.Infrastructure` Release build: **0 warnings, 0 errors**.
- `Questify.API` Release build: **0 warnings, 0 errors**.
- `git diff --check`: **PASS**.
- Migration SQL inspection with `dotnet ef ... --no-build`: emitted the
  existing `Jwt:Secret` design-time warning and produced SQL. Migration
  generation/restore validation remains explicitly blocked by the private
  Azure Artifacts feed (`NU1900`); no successful generation with restore is
  claimed.

## Self-review

- Production behavior was not weakened: strict unknown-property rejection
  remains enabled, and canonical lowercase hashes are now rejected at the
  domain boundary when non-canonical input is supplied.
- Documentation and tests agree on `concurrency_conflict`.
- Existing unrelated working-tree report changes were preserved.
