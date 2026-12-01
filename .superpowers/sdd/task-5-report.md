# Task 5 Report — UserProgress XP and Activity Streaks

## Scope

Implemented only the Phase 2 domain-core behavior requested for `UserProgress`:

- Added `ProgressUpdateResult` in `Questify.Domain.Services`.
- Added `UserProgress.AddXp(int amount, DateTimeOffset now)`.
- Added `UserProgress.RegisterActivityDay(DateOnly activityDate)`.
- Extended `UserProgressTests` with focused XP and streak behavior coverage.

No API, Application, Infrastructure, persistence mapping, migration, or unrelated entity changes were made.

## Behavior implemented

### AddXp

- Rejects negative amounts with `ArgumentOutOfRangeException`.
- Detects `long` overflow before mutation and throws `OverflowException`.
- Captures previous XP and level in the result.
- Adds XP and recalculates the level through `LevelCalculator`.
- Preserves an existing higher level, including level 100, so XP updates never lower the level.
- Updates `UpdatedAt` from `now.UtcDateTime`.
- Returns previous/current totals and levels plus `LeveledUp`.

### RegisterActivityDay

- Ignores dates older than or equal to `LastActiveDate`.
- Starts a first activity at streak 1.
- Increments only when the date is exactly consecutive.
- Resets the current streak to 1 after a gap.
- Updates `LongestStreak` and `LastActiveDate` for accepted dates.
- Leaves all state unchanged for repeated or older dates.

## Test-first evidence

The focused test command was run before production changes. It failed at compilation because `AddXp` and `RegisterActivityDay` did not exist. After the implementation, the focused suite passed.

## Validation

- Focused `UserProgressTests`: 13 passed.
- Domain-filtered unit suite: 150 passed.
- Full `Questify.UnitTests` suite: 212 passed.
- `git diff --check`: passed for the task changes.

## Worktree concerns

The worktree contained pre-existing modifications to earlier task reports:

- `.superpowers/sdd/delivery2-task-1-report.md`
- `.superpowers/sdd/task-1-report.md`
- `.superpowers/sdd/task-2-report.md`
- `.superpowers/sdd/task-4-report.md`

They were preserved and not staged.
