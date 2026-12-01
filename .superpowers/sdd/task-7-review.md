# Task 7 — Whole-branch review

## Scope and method

Reviewed the complete branch range `57c5249..HEAD`, including the domain
implementation, its unit tests, and the Task 7 documentation commit. This
artifact is a review narrative, not a diff dump. No separate raw-diff package
was present beside the former artifact.

## Findings

| Area | Status | Evidence |
|---|---|---|
| Value-object invariants and equality | **PASS** | `Difficulty` and `Weight` restrict values to 1–5 (`src/Questify.Domain/ValueObjects/Difficulty.cs:9-16`, `Weight.cs:9-16`). `RecurrenceRule.Create` validates the enum, date ordering, type-specific parameters, weekly uniqueness, and monthly day range before normalizing days (`src/Questify.Domain/ValueObjects/RecurrenceRule.cs:42-55,93-179`). Its equality and hash code include all fields, including sequence contents (`RecurrenceRule.cs:57-80`). Focused tests were added in `tests/Questify.UnitTests/Domain/ValueObjects/{Difficulty,Weight}Tests.cs` by commit `41e6099`, in `tests/Questify.UnitTests/Domain/ValueObjects/RecurrenceRuleTests.cs` by commit `66e2100`, and recurrence strategy tests in `tests/Questify.UnitTests/Domain/RecurrenceStrategyTests.cs` by commit `e7cdec1`. |
| Recurrence dates and limits | **PASS** | Daily, weekly, and monthly strategies enforce start/end bounds (`src/Questify.Domain/Services/DailyRecurrenceStrategy.cs:9-12`, `WeeklyRecurrenceStrategy.cs:9-13`, `MonthlyRecurrenceStrategy.cs:9-15`). Monthly dates clamp to the calendar’s last day (`MonthlyRecurrenceStrategy.cs:11-12`); interval evaluation is inclusive and capped at 62 days (`src/Questify.Domain/Services/NoneRecurrenceStrategy.cs:39-68`). Tests cover end dates, February/leap-year and short-month behavior, inclusive ranges, reversed ranges, and the 62-day limit (`tests/Questify.UnitTests/Domain/RecurrenceStrategyTests.cs:64-151`). |
| XP calculation and rounding | **PASS** | `XpCalculator` uses decimal arithmetic, strategy-specific recurrence factors, and `MidpointRounding.AwayFromZero` (`src/Questify.Domain/Services/XpCalculator.cs:9-34`). Tests cover documented factors, midpoint cases, the 6–100 range, and monotonicity for weight and difficulty (`tests/Questify.UnitTests/Domain/XpCalculatorTests.cs:10-106`). The rounding correction is recorded in commit `4782b32`; the calculator and progression work are in `f94cdb0` and `969a1e3`. |
| `UserProgress` mutations | **PASS** | Creation rejects an empty user ID and initializes level, XP, streaks, and UTC timestamp (`src/Questify.Domain/Entities/UserProgress.cs:22-49`). `AddXp` rejects negatives, guards `long` overflow, recalculates without lowering an existing level, and updates the timestamp (`UserProgress.cs:53-77`). `RegisterActivityDay` ignores non-increasing dates, increments consecutive streaks, resets after gaps, and preserves the longest streak (`UserProgress.cs:80-101`). Tests exercise these mutation and overflow cases (`tests/Questify.UnitTests/Domain/UserProgressTests.cs:39-173`). |
| Time zones and DST | **PASS** | `LocalDateCalculator` converts the injected UTC instant through `TimeZoneInfo`, accepts native IDs, and bridges IANA/Windows IDs in both directions (`src/Questify.Domain/Services/LocalDateCalculator.cs:7-40,68-82`). It rejects missing and invalid IDs (`LocalDateCalculator.cs:10-14,41-65`). Tests cover UTC day-boundary crossings in São Paulo, Tokyo, and Auckland, New York daylight-saving offset, Windows ID resolution, and invalid input (`tests/Questify.UnitTests/Domain/LocalDateCalculatorTests.cs:8-75`). This behavior was introduced in `a199b72`. |
| Quality rules | **PASS** | The architecture tests discover all production assemblies and enforce constructor/method parameter limits (`tests/Questify.UnitTests/Architecture/QualityRulesTests.cs:12-59`). The new value objects and services remain within the approved rules; explicit suppressions document intentional factory/value-object signatures (`src/Questify.Domain/ValueObjects/RecurrenceRule.cs:9-20,35-40`). |
| Dependency scope and external dependencies | **PASS** | The branch’s production changes are confined to `src/Questify.Domain` plus corresponding unit tests; the remaining range changes are documentation/SDD artifacts. Dependency tests prohibit Domain references to Application, Infrastructure, API, EF Core, ASP.NET Core, and FluentValidation (`tests/Questify.UnitTests/Architecture/ProjectDependencyTests.cs:35-48`) and prohibit production references to test assemblies (`ProjectDependencyTests.cs:67-84`). No migration, package reference, secret, `bin`, or `obj` file was added in `57c5249..HEAD`. |

## Conclusion

All requested review areas **PASS**. The implementation and focused tests
provide evidence for the stated invariants and boundary behavior, and the
branch remains within the intended domain/test/documentation scope. The only
validation concern is environmental: the private NuGet feed was unavailable
during the Task 7 restore, as documented in the Task 7 report; it is not a
finding against the reviewed code.
