# Transactions

Begin a transaction through the `Db`, and every command the `Db` runs is in it until you commit or roll back. For a transaction you manage yourself there is `InTransaction`, and for work across connections, `TransactionScope`.

## A transaction on the Db

`db.BeginTransaction()` opens the connection if needed and begins a transaction on it. Until the transaction is committed, rolled back or disposed, the `Db` runs every command in it: `Sql`, `StoredProcedure` and `Execute`, the [CRUD helpers](CRUD.md) and [`BulkCopy`](SQL_SERVER.md#bulk-copy), without passing the transaction to each of them:

```csharp
using Microsoft.Data.Sqlite;
using Net.Code.ADONet;

using var db = new Db("Data Source=:memory:", SqliteFactory.Instance);
db.Execute("CREATE TABLE Account (Id INTEGER PRIMARY KEY, Balance INTEGER NOT NULL)");
db.Execute("INSERT INTO Account VALUES (1, 100), (2, 0)");

using (var transaction = db.BeginTransaction())
{
    db.Execute("UPDATE Account SET Balance = Balance - 50 WHERE Id = 1");
    db.Execute("UPDATE Account SET Balance = Balance + 50 WHERE Id = 2");
    transaction.Rollback();
}

Console.WriteLine(db.Sql("SELECT Balance FROM Account WHERE Id = 1").AsScalar<int>()); // 100
```

In async code, use `BeginTransactionAsync`, and `CommitAsync` or `RollbackAsync` on the scope it returns:

```csharp
using System.ComponentModel.DataAnnotations;
using Microsoft.Data.Sqlite;
using Net.Code.ADONet;

await using var db = new Db("Data Source=:memory:", SqliteFactory.Instance);
await db.Sql("CREATE TABLE Item (Id INTEGER PRIMARY KEY, Name TEXT)").AsNonQueryAsync();

await using (var transaction = await db.BeginTransactionAsync())
{
    await db.InsertAsync([new Item(1, "a"), new Item(2, "b")]);
    Console.WriteLine(await db.CountAsync<Item>()); // 2
    await transaction.RollbackAsync();
}

Console.WriteLine(await db.CountAsync<Item>()); // 0

record Item([property: Key] int Id, string Name);
```

`BeginTransaction` returns an `IDbTransactionScope`. Commit or roll back through it, and dispose it: disposing a scope that was neither committed nor rolled back rolls the transaction back. Pass an isolation level to choose one other than the provider's default: `db.BeginTransaction(IsolationLevel.Serializable)`.

`scope.Transaction` is the provider's own transaction (`SqlTransaction`, `NpgsqlTransaction`, ...), for code that works on `db.Connection` directly, such as Dapper or a provider-specific API. Don't commit or roll it back yourself: end the transaction through the scope. Npgsql and MySqlConnector don't show that a transaction committed directly has ended, so the `Db` would keep giving it to commands, and those fail.

A query runs when it executes, not when it is built: a deferred result such as `AsEnumerable()` that is enumerated after the commit reads outside the transaction.

A `Db` has one transaction at a time: `BeginTransaction` throws `InvalidOperationException` while the previous one has not been committed, rolled back or disposed. A command given a different transaction with `InTransaction` (or a CRUD helper given one) throws `InvalidOperationException` too, without running; passing the `Db`'s own transaction is allowed.

## A transaction on the connection

A transaction you start on `db.Connection` yourself is not attached to commands: attach it to each command with `InTransaction`, and pass it to the CRUD helpers and `BulkCopy`:

```csharp
using Microsoft.Data.Sqlite;
using Net.Code.ADONet;

using var db = new Db("Data Source=:memory:", SqliteFactory.Instance);
db.Execute("CREATE TABLE Account (Id INTEGER PRIMARY KEY, Balance INTEGER NOT NULL)");
db.Execute("INSERT INTO Account VALUES (1, 100), (2, 0)");

using (var transaction = db.Connection.BeginTransaction())
{
    db.Sql("UPDATE Account SET Balance = Balance - 50 WHERE Id = 1").InTransaction(transaction).AsNonQuery();
    db.Sql("UPDATE Account SET Balance = Balance + 50 WHERE Id = 2").InTransaction(transaction).AsNonQuery();
    transaction.Rollback();
}

Console.WriteLine(db.Sql("SELECT Balance FROM Account WHERE Id = 1").AsScalar<int>()); // 100
```

**SQL Server and MySQL require every command on the connection to carry the transaction.** A command without it fails, on SQL Server with "ExecuteNonQuery requires the command to have a transaction". So pass the transaction to every command and helper, or begin it through the `Db`. PostgreSQL (Npgsql), Oracle and SQLite run every command on the connection in its transaction, with or without it.

## TransactionScope

For work that spans connections or other resources, use `System.Transactions`. Microsoft.Data.Sqlite does not support it. A connection joins the ambient transaction when it opens. Create the scope before the `Db` runs its first command, and complete it to commit:

```csharp fragment
using System.Transactions;

using var scope = new TransactionScope(TransactionScopeAsyncFlowOption.Enabled);
await using (var db = new Db(connectionString, SqlClientFactory.Instance))
{
    await db.InsertAsync(orders);
    await db.InsertAsync(orderLines);
}
scope.Complete();
```

`TransactionScopeAsyncFlowOption.Enabled` lets the transaction flow across `await`. If the `Db` opened its connection before the scope started, enlist it yourself: `db.Connection.EnlistTransaction(Transaction.Current)`.

A scope that spans two connections becomes a distributed transaction, which SQL Server supports on Windows only and most other databases not at all. Keep one `Db` per scope.
