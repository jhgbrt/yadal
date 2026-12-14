# Transactions

The library has no transaction API of its own. Use the ones ADO.NET gives you: a transaction on the connection, or a `TransactionScope`.

## A transaction on the connection

Start the transaction on `db.Connection` and attach it to each command with `InTransaction`:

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

Use `await db.Connection.BeginTransactionAsync()` in async code, after `await db.ConnectAsync()` so the connection is opened asynchronously.

**SQL Server requires every command on the connection to carry the transaction.** A command without it fails with "ExecuteNonQuery requires the command to have a transaction". The [CRUD helpers](CRUD.md) take no transaction, so with SQL Server, run them in a `TransactionScope` instead. `BulkCopy` takes the transaction as an argument; see [SQL Server extras](SQL_SERVER.md#bulk-copy). PostgreSQL (Npgsql) and SQLite run every command on the connection in its transaction, with or without `InTransaction`.

## TransactionScope

A connection joins the ambient transaction when it opens. Create the scope before the `Db` runs its first command, and complete it to commit:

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
