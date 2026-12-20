## Context

See proposal.md for the motivation. `Db` wraps one connection, opened on the first command. `CommandBuilder` holds an
`Owner` (`Db`) and funnels every execution, sync and async, through `BeginEntry`, which the command recording already
uses. The CRUD helpers execute either through `Sql(...)` or, when the provider supports `DbBatch`, through
`Db.CreateBatch`, which takes the transaction as an argument. SQL Server `BulkCopy` takes a `SqlTransaction?`.
The library targets `net8.0` only.

## Goals / Non-Goals

**Goals:**
- One place decides which transaction a command runs in, for commands, batches and bulk copy.
- The returned object is the provider's own transaction, so existing code that takes a `DbTransaction` or
  `SqlTransaction` keeps working with it.

**Non-Goals:**
- Thread safety: a `Db` is not thread-safe, and this adds no locking.

## Decisions

**D1. Return the provider's `DbTransaction`, not a wrapper.** A wrapper type could report commit and rollback to the
`Db` exactly, but it is a second transaction API to learn, it cannot be passed where a `SqlTransaction` is expected,
and a `DbTransaction` subclass that delegates would break provider casts (`BulkCopy`'s `SqlTransaction`). Instead the
`Db` keeps a reference and treats the transaction as active while `transaction.Connection` is not null. ADO.NET
documents `DbTransaction.Connection` as null once the transaction is no longer valid. System.Data.SQLite instead
throws `ObjectDisposedException` from `Connection` once the transaction is disposed (found by the integration tests);
the `Db` treats that as completed too. Integration tests check commit, rollback and dispose on each provider. The
reference is cleared on the next check after completion, so the exception is caught at most once per transaction and
a completed transaction is not kept alive past the next command.

**D2. Attach at execution, not at creation.** `CommandBuilder.BeginEntry` (and the batch and bulk copy paths) ask the
owner for its active transaction and set `Command.Transaction` when it is null. Attaching in `CreateCommand` would miss
a command built before `BeginTransaction`, the same case the command recording already handles. The builder
remembers the transaction it attached, so that after completion it removes that one but keeps one set with
`InTransaction`. Microsoft.Data.Sqlite gives a new command the connection's open transaction when it is created;
when that is the `Db`'s transaction, `CreateCommand` records it as attached, not as set explicitly. Cost: one field read
and a null check per execution; nothing in the per-row mapping path changes, and generated and reflection mappers are
unaffected.

**D3. A conflicting explicit transaction throws.** When `Command.Transaction` (or a helper's argument) is a different
transaction than the active one, execution throws `InvalidOperationException` before the provider is called. Silently
preferring either would run work outside the transaction the caller believes it is in; the provider would usually fail
anyway, with a less clear message. The same check covers a transaction started on `db.Connection` while a `Db`
transaction is active.

**D4. One active transaction per `Db`.** `BeginTransaction` throws while one is active. Every supported provider
rejects parallel transactions on a connection; nesting would need savepoints, which are out of scope.

**D5. Add to `IDb` in 8.0.** `IDb` is the documented abstraction for tests and decorators; a feature only on `Db`
would push users back to the concrete type. Adding interface members breaks implementers, which 8.0 already allows;
a default interface implementation cannot begin a transaction without access to the `Db`'s state. The migration page
lists the two members for implementers.

**D6. External connections.** A `Db` on an external connection begins and tracks the transaction the same way; it
still never disposes the connection. A transaction the caller began on that connection before or outside the `Db` is
not tracked (D3 applies only while a `Db` transaction is active).

## Providers

- **SQL Server:** requires the transaction on every command; this is the main beneficiary. `BulkCopy` receives the
  active transaction cast to `SqlTransaction`.
- **MySQL (MySqlConnector):** also requires the command's transaction to match the connection's; same benefit.
- **SQLite, PostgreSQL, Oracle:** run commands in the connection's transaction regardless; attaching it changes
  nothing observable. Microsoft.Data.Sqlite also sets it on new commands itself (D2); System.Data.SQLite needs the
  disposal check (D1). Microsoft.Data.Sqlite is where the unit tests run.

## Risks / Trade-offs

- [A provider keeps `Connection` non-null after completion] → the `Db` would attach a completed transaction and the
  provider would throw. Mitigation: integration tests for commit, rollback and dispose on every provider; if one
  fails, wrap only that path (D1 alternative) before release.
- [A user disposes the `Db` with a transaction still open] → the provider rolls back when the connection closes, as
  today. Documented.
- [`IDb` implementers break] → acceptable in 8.0; listed in the migration page.
