# Security notes

## Threat model

`Trysac.EfcoreTemporalAudit` performs no network or file I/O itself; it writes history rows through the DbContext you provide.

Defended:

- **Corrupt stored history**: change sets are parsed with `System.Text.Json`; invalid JSON raises `AuditException` with code `corrupt_history`. Stored values are read back only into the property CLR types of the model.
- **Oversized values and histories**: a property value above 1,048,576 characters raises `value_too_large` when written; loading more than 10,000 history entries for one entity raises `history_too_large`.
- **Oversized user identifiers**: values above 256 characters are truncated before storage.
- **Unsafe deserialization**: the library does not use `BinaryFormatter` or type-name-based deserialization.
- **Invalid restore input**: unknown types, composite keys, keys of the wrong type and dates before creation raise explicit `AuditException` codes.

Not defended:

- **Tampering with history**: `AuditEntries` is an ordinary table. Anyone with write access to the database can alter or delete rows. There is no hash chain or signature.
- **Trust in the user provider**: the library records whatever the `userProvider` returns. It does not authenticate users. A null or blank value is recorded as `anonymous`.
- **Sensitive data in history**: old and new values are stored in full as JSON. There is no redaction or encryption, so personal or secret properties are copied into the history table.
- **Atomicity of inserts**: inserted entities are recorded in a second `SaveChanges`. If that second save fails, the entity exists without its insert history row.
- **Access control on reads**: `GetHistoryAsync` and `GetStateAtAsync` do not check permissions. Callers must enforce them.
- **Soft-deleted rows**: the global filter hides soft-deleted rows from ordinary queries, but `IgnoreQueryFilters` returns them. The filter is not an access control.
- **Supply chain**: dependencies are pinned in `packages.lock.json` for the library and the tests. No further scanning tooling is configured in this snapshot.

## Publishing

Releases are git tags. Publishing to nuget.org needs an account and an API key, which are never stored in the repository.

To report a vulnerability, see [SECURITY.md](../SECURITY.md).
