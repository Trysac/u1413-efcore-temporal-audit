# Project record

## Objective

SaaS applications need to know who changed a record and when, and sometimes need to return a record to an earlier state. This library records a history row per change with user and time, supports soft delete, and restores an entity to its state at a given date.

## Scope

- In scope: a SaveChanges interceptor that writes one history entry per insert, update and delete with user, UTC time and changed property values; soft delete of `ISoftDeletable` entities with a global query filter; reader extensions `GetHistoryAsync`, `GetStateAtAsync` and `RestoreAsync` that rebuild an entity's state at a date by replaying its history. Verified on SQLite and on PostgreSQL when a connection string is provided.
- Out of scope: tamper-evident or signed history; redaction of sensitive values; composite-key restore; history for owned or keyless entities; transactional atomicity of insert history; dependencies beyond the EF Core packages listed in the README.

## Timeline

| Date | Event |
|---|---|
| 2026 | Repository created from the factory utility template. |

## Effort metrics

Measured values only; a value that has not been measured stays "pending measurement".

| Metric | Value |
|---|---|
| Tokens (input / output) | 503695 / 259016 |
| Hours (human) | pending measurement |
| Cost (USD) | 1.5104 |

## Factory run u1413 (measured from API usage)

| Date (UTC) | Phase | Model | Batch | Input | Output | Cache write | Cache read | Cost (USD) |
|---|---|---|---|---|---|---|---|---|
| 2026-12-15 | generation | claude-sonnet-5-5 | yes | 929 | 74367 | 6299 | 0 | 0.3854 |
| 2026-12-16 | generation | claude-sonnet-5-5 | yes | 1138 | 128000 | 6299 | 0 | 0.6537 |
| 2026-12-16 | generation | claude-sonnet-5-5 | yes | 1138 | 42585 | 0 | 6299 | 0.2144 |
| 2026-12-16 | fix-1 | claude-sonnet-5-5 | yes | 14 | 1212 | 27305 | 92104 | 0.0653 |
| 2026-12-16 | fix-2 | claude-sonnet-5-5 | yes | 18 | 1898 | 7694 | 163662 | 0.0331 |
| 2026-12-16 | fix-1 | claude-sonnet-5-5 | yes | 18 | 3080 | 34214 | 201264 | 0.0939 |
| 2026-12-16 | audit | claude-sonnet-5-5 | yes | 4 | 115 | 30155 | 0 | 0.0609 |
| 2026-12-16 | docs | claude-haiku-5-5 | yes | 37107 | 7759 | 0 | 0 | 0.0038 |

Total: $1.5104. Prices: Anthropic list prices. Providers serve the current version of each model id, so the date tells which version answered; versions, launch stages and price sources per line are in the factory's model register (docs/MODELS.md).

### Run summary

| Field | Value |
|---|---|
| Configuration | config-1 |
| Generation model | claude-sonnet-5-5 |
| Generation effort | medium |
| Fix rounds | 1 |
| Elapsed (queue to ready) | 476.0 min |

| Round | Gate results |
|---|---|
| 0 | format failed, format failed |
| 1 | format failed, format ok, lint ok, semgrep ok, tests ok, docs ok, secrets ok, audit ok, osv ok |
| 2 | format failed |
