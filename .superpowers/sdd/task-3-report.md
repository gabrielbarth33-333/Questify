# Task 3 Report — Recurrence Strategies

## Status
Implemented Task 3 on the current branch without changing unrelated worktree files.

## Changes
- Added `IRecurrenceStrategy` with occurrence evaluation, inclusive range enumeration, and XP factor contracts.
- Added stateless `None`, `Daily`, `Weekly`, and `Monthly` strategies.
- Added shared validation for strategy/rule type matching and inclusive intervals capped at 62 calendar days.
- Added `RecurrenceStrategyResolver`, including explicit rejection of undefined enum values.
- Added focused tests covering date boundaries, end dates, weekly selections, monthly clamping and leap years, interval validation, XP factors, resolver behavior, and mismatched rule types.

## Behavioral details
- Occurrences are inclusive of both range endpoints.
- Dates before a rule start or after its end do not occur.
- Monthly days 29–31 clamp to the final day of the target month.
- Monthly leap-day behavior follows `DateTime.DaysInMonth`.
- XP factors implemented for the four defined strategy types: None `1.00`, Daily `0.60`, Weekly depends on selected days (1 = `0.90`, 2–3 = `0.80`, 4–6 = `0.70`, 7 = `0.60`), Monthly `1.00`.

## TDD and verification
Focused strategy tests:
```text
dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --configuration Release --no-restore --filter "FullyQualifiedName~RecurrenceStrategyTests"
Passed: 26, Failed: 0
```

All recurrence tests:
```text
dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --configuration Release --no-restore --filter "FullyQualifiedName~Recurrence"
Passed: 40, Failed: 0
```

Full unit suite:
```text
dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --configuration Release --no-restore
Passed: 168, Failed: 0
```

## Self-review
- No XP calculator, level/progress changes, API changes, or persistence changes were made.
- Existing analyzer and architecture checks pass through the full unit suite.
- Unrelated modified report files were not staged.

## Concerns
- The brief lists five XP factor values (`1.00`, `0.90`, `0.80`, `0.70`, `0.60`) but defines only four recurrence strategy types and provides no mapping for `0.60`; the implementation uses the monotonic four-type mapping above.
- The existing `RecurrenceRule` contract rejects `RecurrenceType.None`, although the brief requests a `None` strategy and resolver entry. The strategy and resolver are implemented, but a valid `None` rule cannot currently be created without changing Task 2's contract; that contract was intentionally left untouched.
- The existing rule contract also rejects `EndDate` for daily recurrence, so daily end-date behavior is supported defensively by the strategy but cannot be produced through the current factory.

## Important findings fix report

The Task 3 review findings were fixed in the shared recurrence contract and strategy implementations:

- `None` is now a valid `RecurrenceRule` type, while `EndDate`, `DaysOfWeek`, and `DayOfMonth` remain explicitly rejected for `None`.
- Daily rules now accept an optional `EndDate` and still reject weekly/monthly-only parameters.
- XP factors now match the approved contract: `None = 1.00`, `Daily = 0.60`, `Monthly = 1.00`, and Weekly selected-day cardinalities `1 = 0.90`, `2–3 = 0.80`, `4–6 = 0.70`, `7 = 0.60`.
- Added focused coverage for None occurrence and range behavior, daily end dates, weekly cardinalities 1/2/3/4/6/7, monthly configured days 29/30/31, and exact factors.

### Verification commands and outputs

TDD red phase:
```text
dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --configuration Release --no-restore --filter "FullyQualifiedName~Recurrence"
Failed: 13, Passed: 40, Total: 53
Expected failures covered the old None rejection, daily EndDate rejection, and outdated XP factors.
```

Focused recurrence tests:
```text
dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --configuration Release --no-restore --filter "FullyQualifiedName~Recurrence"
Failed: 0, Passed: 57, Total: 57
```

Full unit suite:
```text
dotnet test tests\Questify.UnitTests\Questify.UnitTests.csproj --configuration Release --no-restore
Failed: 0, Passed: 185, Total: 185
```

### Remaining concerns

- The earlier concerns above describe the pre-fix state and are superseded by this section: the shared `RecurrenceRule` contract now supports valid `None` rules and daily end dates, and the approved XP mapping is implemented.
- No API, infrastructure, persistence, or unrelated files were changed.
