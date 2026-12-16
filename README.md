# efcore-temporal-audit

[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)
[![CI](https://github.com/Trysac/u1413-efcore-temporal-audit/actions/workflows/ci.yml/badge.svg)](https://github.com/Trysac/u1413-efcore-temporal-audit/actions/workflows/ci.yml)

Change history for EF Core: who, when and what changed, soft delete and restoring an entity to a date

## Problem

SaaS applications need to know who changed a record, when, and what the values were before, and sometimes they need to return a record to an earlier state. Without this library, each team writes its own audit tables and triggers, or stores no history at all. This library hooks into EF Core `SaveChanges` and writes one history row per inserted, updated or deleted entity, with the user, the UTC time and the old and new property values as JSON. Entities implementing `ISoftDeletable` are soft deleted and hidden by a global query filter. `RestoreAsync` rebuilds an entity's state at a given date by replaying its history.

## Install

NuGet package `Trysac.EfcoreTemporalAudit`. Until it is published to nuget.org, build it from a release tag with `dotnet pack src/Library.csproj`, then reference the package:

```xml
<PackageReference Include="Trysac.EfcoreTemporalAudit" Version="0.1.0" />
```

Requires .NET 10 or newer. The package depends on `Microsoft.EntityFrameworkCore` 10.0.16, `Microsoft.EntityFrameworkCore.Sqlite` 10.0.16 and `Npgsql.EntityFrameworkCore.PostgreSQL` 10.0.4. The library itself does not open connections; you choose the provider.

## Usage

```csharp
using Microsoft.EntityFrameworkCore;
using Trysac.EfcoreTemporalAudit;
var options = new DbContextOptionsBuilder<AppDb>().UseSqlite("Data Source=app.db").AddTemporalAudit(() => currentUser).Options;
await using var db = new AppDb(options); // AppDb.OnModelCreating calls modelBuilder.UseTemporalAudit();
var customer = await db.Customers.SingleAsync(c => c.Id == customerId);
db.Customers.Remove(customer); // soft delete when Customer implements ISoftDeletable
await db.SaveChangesAsync();
var history = await db.GetHistoryAsync<Customer>(customerId);
var restored = await db.RestoreAsync<Customer>(customerId, DateTime.UtcNow.AddDays(-1));
await db.SaveChangesAsync();
```

## API

- `ModelBuilder.UseTemporalAudit()`: maps the `AuditEntries` table and adds a query filter hiding soft-deleted `ISoftDeletable` root entities. Call it at the end of `OnModelCreating`.
- `DbContextOptionsBuilder.AddTemporalAudit(Func<string?> userProvider, TimeProvider? clock = null)`: registers the `AuditInterceptor`. A null or blank user becomes `anonymous`; user identifiers longer than 256 characters are truncated.
- `DbContext.GetHistoryAsync<T>(object key, CancellationToken)`: returns `AuditEntry` rows for one entity, ordered by time then id.
- `DbContext.GetStateAtAsync<T>(object key, DateTime atUtc, CancellationToken)`: returns property name to value at that date, or null if the entity did not exist.
- `DbContext.RestoreAsync<T>(object key, DateTime atUtc, CancellationToken)`: sets a tracked entity back to its state at that date (re-adds it if missing). The caller calls `SaveChangesAsync`, which records the restore as a normal change.
- `AuditEntry.GetChanges()`: parses the JSON change set into `PropertyChange` records (`Old`, `New`, JSON text, `"null"` when absent).
- Errors: `AuditException` with a stable `Code`: `corrupt_history`, `value_too_large`, `history_too_large`, `keyless_entity`, `unknown_entity_type`, `composite_key_unsupported`, `invalid_key`, `not_existing_at_date`. `BlankInputException` is thrown by `Text.Normalize` for blank input.
- Limits (constants in `AuditLimits`): JSON of one property value at most 1,048,576 characters; at most 10,000 history entries loaded per entity; user identifier at most 256 characters.
- Options: the user provider and the optional `TimeProvider` clock. Restore supports entities with a single-column primary key and a parameterless constructor.

## Documentation

- [Architecture](docs/ARCHITECTURE.md)
- [Testing](docs/TESTING.md) and [security](docs/SECURITY.md)
- [Project record](docs/PROJECT.md) and [stack](docs/STACK.md)

## License

[MIT](LICENSE) (c) 2026 Miguel Gomez
