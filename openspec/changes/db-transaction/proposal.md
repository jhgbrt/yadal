## Why

On SQL Server and MySQL every command on a connection with an open transaction must carry that transaction, so a
unit of work has to pass it to each `InTransaction` call, CRUD helper and `BulkCopy`; forgetting one fails at run time
with a provider error. `TransactionScope` avoids the bookkeeping but is not an alternative for everyone:
Microsoft.Data.Sqlite does not support System.Transactions, its defaults (Serializable, one-minute timeout, no async
commit) are poor for a single connection, and a second connection escalates it to a distributed transaction.

## What Changes

- `IDb.BeginTransaction(IsolationLevel isolationLevel = IsolationLevel.Unspecified)` and
  `IDb.BeginTransactionAsync(IsolationLevel isolationLevel = IsolationLevel.Unspecified, CancellationToken cancellationToken = default)`
  open the connection if needed, begin a transaction on it and return an `IDbTransactionScope`, which commits, rolls
  back and disposes it, and exposes the provider's transaction as `Transaction`.
- While that transaction is active, the `Db` attaches it to every command it executes: `Sql`, `StoredProcedure`,
  `Execute`, the CRUD helpers and their batches, and `BulkCopy`/`BulkCopyAsync`. It stops when the transaction is
  committed, rolled back or disposed.
- Beginning a second transaction while one is active, or executing a command with `InTransaction` on a different
  transaction, throws `InvalidOperationException`.
- `InTransaction` and the `transaction` parameters of the CRUD helpers and `BulkCopy` stay, unchanged, for transactions
  started on `db.Connection` directly; the `Db` does not track those.
- `TransactionScope` stays the documented alternative for work across connections or resources.

Public API impact: two members added to `IDb` and `Db`. Adding members to an interface breaks classes that implement
`IDb`, so the change ships in 8.0.0 (still in preview); no other signature changes. Providers: SQL Server and MySQL gain
the most; SQLite, PostgreSQL and Oracle already run commands in the connection's transaction, and attaching it there is
harmless. Trimming/AOT: no reflection added; the new members need no annotations. Docs: `TRANSACTIONS.md`, `CRUD.md`,
`SQL_SERVER.md` and release notes. No new package dependency.

Non-goals: nested transactions or savepoints, tracking a transaction started directly on `db.Connection`, any change to
`TransactionScope` behaviour, and a transaction wrapper type of the library's own.

## Capabilities

### New Capabilities
- `transactions`: a transaction begun through the `Db` and attached to the commands it executes, and its interaction
  with explicitly passed transactions.

### Modified Capabilities

## Impact

- `Net.Code.ADONet`: `IDb`, `Db`, `CommandBuilder` (attaching at execution), the batch path used by the CRUD helpers,
  `SqlClient` `BulkCopy`.
- Tests: unit tests on SQLite; integration tests on SQL Server, MySQL, PostgreSQL and Oracle.
- Docs: `docs/TRANSACTIONS.md`, `docs/CRUD.md`, `docs/SQL_SERVER.md`, `docs/MIGRATING_TO_8.md` (`IDb` implementers),
  `docs/RELEASE_NOTES.md`.
