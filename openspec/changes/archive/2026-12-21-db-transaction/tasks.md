## 1. Begin a transaction

- [x] 1.1 Unit tests first (SQLite): `BeginTransaction`/`BeginTransactionAsync` open the connection, commit stores and
      rollback discards an insert run without `InTransaction`; a second begin while active throws; after commit,
      rollback or dispose a new one can begin; the requested isolation level reaches the provider
- [x] 1.2 Add `BeginTransaction` and `BeginTransactionAsync` to `IDb` and `Db`; track the active transaction (design D1, D4)

## 2. Attach to commands

- [x] 2.1 Unit tests first (SQLite): `Sql` and `Execute`, sync and async, a command built before the
      begin, and CRUD helpers without a transaction (batched and unbatched paths) all run in the transaction
- [x] 2.2 Attach the active transaction at execution in `CommandBuilder` and in `Db.CreateBatch` (design D2)
- [x] 2.3 Unit tests first: a command or helper with a different transaction throws `InvalidOperationException` and is
      not executed; the same transaction is allowed; a transaction from `db.Connection.BeginTransaction()` is not
      attached when no `Db` transaction is active
- [x] 2.4 Implement the conflict check (design D3)
- [x] 2.5 `BulkCopy`/`BulkCopyAsync` use the active transaction when none is passed

## 3. Integration

- [x] 3.1 Integration tests on SQL Server and MySQL: a unit of work with `Sql`, a CRUD helper and (SQL Server)
      `BulkCopy`, none given the transaction, commits and rolls back
- [x] 3.2 Integration tests on SQL Server, SQLite, PostgreSQL, MySQL and Oracle: after commit, rollback and dispose the
      `Db` no longer attaches the transaction (design D1 risk)
- [x] 3.3 Run all integration tests (`start_databases.cmd`)
- [x] 3.4 Npgsql and MySqlConnector keep `Connection` after completion (first CI run): return an `IDbTransactionScope`
      that ends the transaction for the `Db` (design D1); unit tests with a provider transaction that keeps its
      connection, a scope that ends once, an ended scope that does not end the next transaction, the Db forgetting its
      transaction on dispose, a different transaction on the unbatched path; integration test: commit, then begin again
- [x] 3.5 Docs: the scope in `TRANSACTIONS.md`, `MIGRATING_TO_8.md` and `RELEASE_NOTES.md`; end the transaction through
      the scope; deferred results; `BulkCopy` through an `IDb` wrapper

## 4. Docs

- [x] 4.1 `TRANSACTIONS.md`: lead with `db.BeginTransaction()`; keep the connection transaction with `InTransaction`
      and `TransactionScope` (noting Microsoft.Data.Sqlite does not support it); the conflict rule
- [x] 4.2 `CRUD.md` and `SQL_SERVER.md`: the transaction argument is optional inside a `Db` transaction
- [x] 4.3 `MIGRATING_TO_8.md`: the two new `IDb` members for classes that implement `IDb`
- [x] 4.4 `RELEASE_NOTES.md`: 8.0.0 entry for the feature and the `IDb` addition
- [x] 4.5 `DocumentationSnippetTests` pass for the changed pages

## 5. Validate and archive

- [x] 5.1 `dotnet build` on `Net.Code.ADONet.sln`
- [x] 5.2 `dotnet test` on `Net.Code.ADONet.Tests.Unit` and `Net.Code.ADONet.SourceGenerators.Tests`
- [x] 5.3 `openspec validate --all`; archive this change in the pull request that completes it
