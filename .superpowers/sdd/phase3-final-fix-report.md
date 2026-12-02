# Phase 3 final review fixes

Data: 2026-12-01

## Corrections

- Anthropic retry now separates caller cancellation, per-attempt timeout and
  the overall configured timeout budget. The budget is shared by the attempt,
  backoff and one retry; a real per-attempt timeout retries once, while caller
  cancellation does not retry.
- `ai_evaluation_unavailable` is mapped by the API middleware to the generic
  detail `O avaliador de atividades está indisponível.`. Provider messages and
  secrets are not returned or logged.
- `Docs\04_API.md` no longer claims that `GET /activities` is paginated or
  documents pagination inputs for that endpoint.

## TDD and focused evidence

- RED: with the pre-fix evaluator, `EvaluateAsync_RetriesWhenPerAttemptTimeoutCancelsRequest`
  failed after the configured timeout with `ExternalServiceUnavailableException`
  and only one request.
- GREEN: `AnthropicActivityEvaluatorTests` — 22 passed, 0 failed, including
  caller-cancellation and per-attempt-timeout retry coverage.
- API contract test — 1 passed:
  `HealthTests.AiEvaluationUnavailable_MapsToGenericPortugueseDetailWithoutProviderMessage`.

## Validation

- UnitTests Release: **470 passed, 0 failed, 0 skipped**.
- IntegrationTests Release: **55 passed, 0 failed, 0 skipped**.
- `Questify.Infrastructure` Release build: **0 warnings, 0 errors**.
- `Questify.API` Release build: **0 warnings, 0 errors**.
- `git diff --check`: **PASS**.
- Documentation scan: no remaining pagination claim for `GET /activities`;
  no new TODO/TBD/placeholder or secret.

The migration SQL validation remains blocked by the unavailable private Azure
Artifacts feed (`NU1900`); no successful migration SQL validation is claimed.
The existing unrelated integration failures and pre-existing working-tree
report changes remain unchanged.
