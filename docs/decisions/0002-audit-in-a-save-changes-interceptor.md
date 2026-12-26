# 2. Audit in a SaveChanges interceptor

- Status: accepted
- Date: 2026

## Context

Every insert, update and delete saved through a context must leave a history entry, without asking
callers to change their entities or their save calls. Store-generated keys are only known after the
database has accepted an insert.

## Decision

`AuditInterceptor` extends `SaveChangesInterceptor` and stores one `AuditEntry` per changed entity, with
the changed values as JSON.

- Updates and deletes are captured before the save and written in the same save.
- Inserts are captured before the save and recorded by a second save right after it, when the
  generated keys are known.
- Deletes of `ISoftDeletable` entities become updates of `IsDeleted` and `DeletedAtUtc`.
- `AuditReader` rebuilds past states by replaying the entries in order.

## Consequences

- Any EF Core provider can be used; no database triggers or temporal tables are required.
- An insert and its history entry are not atomic unless the caller wraps the save in a transaction.
- Changes that bypass the change tracker, such as `ExecuteUpdate` or raw SQL, are not audited.
- Entities without a primary key are rejected.
