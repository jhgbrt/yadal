## Context

See proposal.md for the motivation. `Db` wraps one connection, opened on the first command. `CommandBuilder` holds an
`Owner` (`Db`) and funnels every execution, sync and async, through `BeginEntry`, which the command recording already
uses. The CRUD helpers execute either through `Sql(...)` or, when the provider supports `DbBatch`, through
`Db.CreateBatch`, which takes the transaction as an argument. SQL Server `BulkCopy` takes a `SqlTransaction?`.
The library targets `net8.0` only.

## Goals / Non-Goals

**Goals:**
- One place decides which transaction a command runs in, for commands, batches and bulk copy.
- The `Db` knows exactly when its transaction ends, on every provider.
- The provider's own transaction stays reachable, so code that takes a `DbTransaction` or `SqlTransaction` (Dapper,
  provider APIs) keeps working with it.

**Non-Goals:**
- Thread safety: a `Db` is not thread-safe, and this adds no locking.

## Decisions

**D1. Return a scope the `Db` owns, with the provider's transaction on it.** `BeginTransaction` returns an
`IDbTransactionScope`: `Commit`, `Rollback`, their async forms, `Dispose`/`DisposeAsync`, `IsCompleted`, and
`Transaction`, the provider's object. Ending the transaction through the scope tells the `Db`, which then stops
attaching it. Commit and rollback also dispose the provider transaction; disposing an open scope disposes it, which
rolls back.

The first version returned the provider's `DbTransaction` and treated it as active while `transaction.Connection`
was not null, as ADO.NET documents. The integration tests showed that Npgsql and MySqlConnector keep `Connection`
after commit and rollback (MySqlConnector also after dispose), so the `Db` kept attaching a completed transaction and
refused the next one. Rejected alternatives:
- a `DbTransaction` subclass that delegates and reports completion: providers cast the transaction they are given
  (`NpgsqlCommand`, `SqlBulkCopy`, Dapper on `db.Connection`), so the wrapper breaks every use outside the `Db`;
- reading provider internals (Npgsql's internal `IsCompleted`) by reflection: fragile across versions, and not
  trim/AOT-safe;
- `db.Commit()`/`db.Rollback()` alone: `using` and a direct `Dispose` would still go unnoticed.

The `Connection` check stays as a second signal: on SqlClient, Oracle and SQLite it also notices a transaction
committed directly on `scope.Transaction` (System.Data.SQLite and Npgsql throw `ObjectDisposedException` from a
disposed transaction's `Connection`, which counts as ended). On Npgsql and MySqlConnector a transaction committed
directly is not noticed: the next command fails in the provider, and `BeginTransaction` throws until the scope is
disposed. The docs say to end the transaction through the scope.

The `Db` identifies its transaction by the scope, not by the provider object: Npgsql reuses one transaction object per
connection, so an ended scope's object can be the next transaction's. Ending a scope clears the `Db`'s transaction
only when it is still that scope. Disposing the `Db` forgets the transaction.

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
  Keeps `DbTransaction.Connection` after commit, rollback and dispose (D1).
- **PostgreSQL (Npgsql):** keeps `Connection` after commit and rollback, throws `ObjectDisposedException` after dispose,
  refuses a completed transaction on a command, and reuses the transaction object for the connection's next
  transaction (D1).
- **SQLite, PostgreSQL, Oracle:** run commands in the connection's transaction regardless; attaching it changes
  nothing observable. Microsoft.Data.Sqlite also sets it on new commands itself (D2); System.Data.SQLite needs the
  disposal check (D1). Microsoft.Data.Sqlite is where the unit tests run.

## Risks / Trade-offs

- [A transaction committed directly on `scope.Transaction`, on Npgsql or MySqlConnector] → the `Db` keeps attaching it
  and the next command fails in the provider; no command runs silently outside it. Documented: end it through the
  scope.
- [A deferred result (`AsEnumerable`) enumerated after the commit] → it runs outside the transaction, because the
  transaction is attached at execution (D2). Documented.
- [`BulkCopy` through an `IDb` that is not a `Db`] → it cannot see the active transaction; a wrapper passes
  `scope.Transaction`. Documented.
- [A user disposes the `Db` with a transaction still open] → the provider rolls back when the connection closes, as
  today. Documented.
- [`IDb` implementers break] → acceptable in 8.0; listed in the migration page.
