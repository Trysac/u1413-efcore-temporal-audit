# Testing

## Running

```sh
dotnet test tests/Library.Tests.csproj
```

The PostgreSQL suite runs only when the environment variable `POSTGRES_URL` is set to a connection string. Otherwise it writes a warning to standard error and returns without asserting.

## Test files

- `tests/AuditSuite.cs`: abstract base class with scenarios shared by every provider. Scenarios: insert writes history with user, time and values; a synchronous save records an update with only the changed properties; a synchronous insert is recorded; a no-op update writes nothing; soft delete hides the entity and records the delete; hard delete of a non-soft entity is recorded, restores to a date and rejects a date before creation; restore rebuilds state after several updates and a soft delete.
- `tests/AuditSuite.cs` also defines `SqliteAuditTests` (in-memory SQLite connection, always runs) and `PostgresAuditTests` (requires `POSTGRES_URL`).
- `tests/AuditTestModel.cs`: test model with `Customer` (soft-deletable), `Note` (hard-deleted), the `TestDb` context and `TestClock`, a `TimeProvider` with a settable time.

## Coverage of the public API

- Exercised: `UseTemporalAudit`, `AddTemporalAudit`, the interceptor's insert, update and delete paths, `GetHistoryAsync`, `GetStateAtAsync`, `RestoreAsync`, `AuditEntry.GetChanges`.
- Not covered by any test in this repository: `Text.Normalize` and `BlankInputException`, the `value_too_large`, `history_too_large` and `corrupt_history` error paths, the `composite_key_unsupported` and `invalid_key` restore paths, and user truncation. There are no FsCheck property tests.

## Status

The test files have not been compiled or run in this snapshot. Results are pending measurement.

## Layout

Tests live in `tests/` in the namespace `Trysac.EfcoreTemporalAudit.Tests`. The test project is `tests/Library.Tests.csproj`, which references `src/Library.csproj`. Fixtures would go in `tests/fixtures/`, which the project copies to the output directory; no fixtures exist yet.
