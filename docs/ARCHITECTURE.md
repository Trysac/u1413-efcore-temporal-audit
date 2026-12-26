# Architecture

## Purpose

`Trysac.EfcoreTemporalAudit` is a .NET library on top of EF Core that records a change history for entities saved through a `DbContext`, supports soft delete, and restores an entity to its state at a date. Its only dependencies are the EF Core packages listed in the README.

## Shape

```text
caller code --> DbContext (AddTemporalAudit / UseTemporalAudit)
                    |
                    +-- AuditInterceptor (SaveChangesInterceptor): writes AuditEntry rows
                    +-- AuditReader extensions: GetHistoryAsync, GetStateAtAsync, RestoreAsync
                    +-- AuditEntry (table AuditEntries), AuditOperation, PropertyChange
                    +-- AuditInternals (internal helpers), AuditLimits (constants)
```

- **Public API**: the `public` types and members of `src/`. `AuditInternals` is `internal`.
- **Errors**: `AuditException` carries a stable `Code`. `BlankInputException` derives from `ArgumentException`. Null arguments throw `ArgumentNullException`. The library does not write to the console.
- **Write path**: `SavingChanges` captures added, modified and deleted entries and their values. Updates and deletes are written as `AuditEntry` objects in the same save. Soft deletes change `IsDeleted` and `DeletedAtUtc` to a modified state. Inserts are recorded in `SavedChanges`, after the store generates keys, through a second `SaveChanges`. An insert and its history row are therefore not in one transaction.
- **Read path**: history is read with `AsNoTracking` from the `AuditEntries` set. State at a date replays the change sets in order.
- **Failure path**: `SaveChangesFailed` discards pending inserts for the context.

## Decisions

- [0001: record architecture decisions](decisions/0001-record-architecture-decisions.md)
- [0002: audit in a SaveChanges interceptor](decisions/0002-audit-in-a-save-changes-interceptor.md)
