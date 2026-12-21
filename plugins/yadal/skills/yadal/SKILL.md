---
name: yadal
description: "Use when writing, reviewing or fixing C# code that uses the Net.Code.ADONet library (yadal): code that references Net.Code.ADONet, IDb, Db, db.Sql(, db.StoredProcedure(, [MapFromDataRecord], AsEnumerable, the CRUD helpers or StartRecording, or a build with an ADONET001 to ADONET005 diagnostic or a MappingException. Gives the 8.0 call for each task, the rules to follow, and the fix for each error."
---

<!-- Generated from docs/FOR_AGENTS.md by: dotnet run --project Net.Code.ADONet.Site -- docs --skill plugins/yadal/skills/yadal/SKILL.md --guide Net.Code.ADONet/AgentGuide.md. Do not edit. -->

# For agents

How to write data access code with Net.Code.ADONet 8.0: the call for each task, the rules to follow, and the fix for each error.

This page is for coding agents, and for people who review their code. The tests of the library compile every C# example on it and run those that do not need SQL Server. The other pages of this site give the details; the links lead to them.

## The call for each task

| Task | Call |
|---|---|
| Connect | `await using var db = new Db(connectionString, SqlClientFactory.Instance);` one `Db` per unit of work; with dependency injection, `AddScoped<IDb>(...)`. See [Connections](https://co-creative.github.io/netdata/CONNECTIONS.md). |
| Read rows into a type | `db.Sql(sql).WithParameters(...).AsEnumerableAsync<T>(cancellationToken)`, where `T` is a `public partial` type marked `[MapFromDataRecord]`. See [Reading results](https://co-creative.github.io/netdata/READING.md). |
| Read one row | `SingleAsync<T>(cancellationToken)`; it throws when there is no row or more than one. |
| Read a type you cannot annotate | `AsEnumerableAsync(r => new Point(r.GetInt32(0), r.GetInt32(1)), cancellationToken)` |
| Read one value | `AsScalarAsync<int>(cancellationToken)`; ask for `int?` when the value can be `NULL`. |
| Run an insert, update or delete | `AsNonQueryAsync(cancellationToken)`, which returns the rows affected. |
| Pass parameters | `WithParameters(new { id, name })`; one at a time, or one with an explicit `DbType`: `WithParameter("name", name, DbType.String, size: 100)`. |
| Call a stored procedure | `db.StoredProcedure(name)`, then as above. |
| Use a transaction | `await using var transaction = await db.BeginTransactionAsync(cancellationToken: cancellationToken)`; every command and helper of the `Db` runs in it; then `CommitAsync`. See [Transactions](https://co-creative.github.io/netdata/TRANSACTIONS.md). |
| Read several result sets | `AsMultiResultSetAsync<Order, OrderLine>(cancellationToken)` (two to five types). |
| Insert, update, delete or select whole rows of one table | `InsertAsync(items, cancellationToken)`, `UpdateAsync`, `DeleteAsync`, `SelectOneAsync<T>(key, cancellationToken)`, `SelectAllAsync<T>`, `CountAsync<T>`. See [CRUD helpers](https://co-creative.github.io/netdata/CRUD.md). |
| Load many rows into SQL Server | `BulkCopyAsync(items, cancellationToken)`, from `Net.Code.ADONet.Extensions.SqlClient`. See [SQL Server extras](https://co-creative.github.io/netdata/SQL_SERVER.md). |
| Log the commands | Pass an `ILogger` to the constructor: `new Db(connectionString, factory, logger)`. See [Logging](https://co-creative.github.io/netdata/LOGGING.md). |
| Show which commands a change runs | `using var recording = db.StartRecording();` and compare `recording.ToText()` with an approved file. See [below](#show-what-a-change-does-to-the-database). |

Each async method has a synchronous form with the same name without `Async`. Use the async forms in async code.

This program does most of these tasks against an in-memory SQLite database:

```csharp
using System.ComponentModel.DataAnnotations;
using Microsoft.Data.Sqlite;
using Net.Code.ADONet;

var cancellationToken = CancellationToken.None;
await using var db = new Db("Data Source=:memory:", SqliteFactory.Instance);
await db.Sql("CREATE TABLE Product (Id INTEGER PRIMARY KEY, Name TEXT NOT NULL, Price REAL NOT NULL, Note TEXT)")
    .AsNonQueryAsync(cancellationToken);

// whole rows of one table: the CRUD helpers
await db.InsertAsync([new Product(1, "Pen", 1.5, null), new Product(2, "Ink", 4.25, "blue")], cancellationToken);

// rows into a generated type, with parameters from an object
var cheap = await db.Sql("SELECT Id, Name, Price, Note FROM Product WHERE Price < @max ORDER BY Id")
    .WithParameters(new { max = 2 })
    .AsEnumerableAsync<Product>(cancellationToken)
    .ToListAsync(cancellationToken);
Console.WriteLine(cheap.Single()); // Product { Id = 1, Name = Pen, Price = 1.5, Note =  }

// one row, one value, one statement
var ink = await db.Sql("SELECT Id, Name, Price, Note FROM Product WHERE Id = @id")
    .WithParameter("id", 2)
    .SingleAsync<Product>(cancellationToken);
var count = await db.Sql("SELECT COUNT(*) FROM Product").AsScalarAsync<int>(cancellationToken);
var changed = await db.Sql("UPDATE Product SET Price = Price * 2 WHERE Id = @id")
    .WithParameter("id", 1)
    .AsNonQueryAsync(cancellationToken);
Console.WriteLine($"{ink.Name} {count} {changed}"); // Ink 2 1

// a transaction: every command of the Db runs in it
await using (var transaction = await db.BeginTransactionAsync(cancellationToken: cancellationToken))
{
    await db.Sql("DELETE FROM Product WHERE Id = @id")
        .WithParameter("id", 2)
        .AsNonQueryAsync(cancellationToken);
    await transaction.RollbackAsync(cancellationToken);
}

// two result sets
var (products, totals) = await db
    .Sql("SELECT Id, Name, Price, Note FROM Product; SELECT COUNT(*) AS Products, SUM(Price) AS Value FROM Product")
    .AsMultiResultSetAsync<Product, Totals>(cancellationToken);
Console.WriteLine($"{products.Count} {totals.Single()}"); // 2 Totals { Products = 2, Value = 7.25 }

[MapFromDataRecord]
public partial record Product([property: Key] int Id, string Name, double Price, string? Note);

[MapFromDataRecord]
public partial record Totals(int Products, double Value);
```

Bulk copy and logging need SQL Server and a logger, so this example is compiled but not run:

```csharp
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;
using Net.Code.ADONet;
using Net.Code.ADONet.Extensions.SqlClient;

static async Task Load(string connectionString, ILogger<Db> logger, IEnumerable<Product> products, CancellationToken cancellationToken)
{
    await using var db = new Db(connectionString, SqlClientFactory.Instance, logger);
    await db.BulkCopyAsync(products, cancellationToken);
}

public record Product(int Id, string Name, decimal Price);
```

## Rules

1. **Create one `Db` per unit of work** (a request, a job, a method) and dispose it: `await using var db = ...`. A `Db` holds one connection and is not thread-safe. Do not keep it in a static field or a singleton. The connection pool makes a new `Db` cheap.
2. **Do not open the connection.** The first command, or `BeginTransactionAsync`, opens it.
3. **Put values in parameters**, never in the SQL text: no string concatenation, no interpolation. Write the parameter with the prefix of the database, `@name` (`:name` for Oracle).
4. **Write the SQL as a constant** in the `db.Sql(...)` call, with the whole chain in one expression. The analyzer then checks the parameters and the `SELECT` list at compile time (ADONET003 to ADONET005).
5. **Read rows into a `public partial` record marked `[MapFromDataRecord]`**, with one property per column, named as the column. Rename in SQL with `AS` when the names differ. Make a property nullable (`int?`, `string?`) when its column can be `NULL`.
6. **Pass the `CancellationToken`** to every async call. It is always the last parameter.
7. **Use the library's API, not another's.** There is no `Query<T>`, `QueryAsync<T>` or `Execute(sql, parameters)` as in Dapper (`db.Execute(sql)` without parameters does exist), no `dynamic` rows, no `Select` on a command and no `Logger.Log`; the last three no longer exist in 8.0. See [Migrating to 8.0](https://co-creative.github.io/netdata/MIGRATING_TO_8.md).
8. **For trimming and Native AOT**, add parameters with `WithParameter` and read into generated types. `WithParameters(object)`, the CRUD helpers and the SQL Server extras use reflection. See [Trimming and Native AOT](https://co-creative.github.io/netdata/SOURCE_GENERATOR.md#trimming-and-native-aot).
9. **Fix a diagnostic instead of suppressing it.** Suppress ADONET003 to ADONET005 only where the analyzer is wrong, with a comment that says why.

## Errors and their fixes

At compile time:

| Error | Cause | Fix |
|---|---|---|
| CS0311, CS0315 on `AsEnumerable<T>()` or `Single<T>()` | `T` has no generated mapper. | Mark `T` `[MapFromDataRecord]` and declare it `public partial`, or pass a mapping function: `AsEnumerable(r => ...)`. |
| [ADONET001](https://co-creative.github.io/netdata/ANALYZERS.md#adonet001-unsupported-property-type) | A property has a type the generator cannot read. | Use a [supported type](https://co-creative.github.io/netdata/SOURCE_GENERATOR.md#supported-property-types), or a mapping function. |
| [ADONET002](https://co-creative.github.io/netdata/ANALYZERS.md#adonet002-type-is-not-partial) | The type, or a type that contains it, is not `partial`. | Declare each of them `partial`. |
| [ADONET003](https://co-creative.github.io/netdata/ANALYZERS.md#adonet003-sql-parameter-is-not-supplied) | The SQL uses a parameter that the call does not supply. | Supply it, or remove it from the SQL. |
| [ADONET004](https://co-creative.github.io/netdata/ANALYZERS.md#adonet004-supplied-parameter-is-not-used) | The call supplies a parameter that the SQL does not use. | Remove it, or use it in the SQL. |
| [ADONET005](https://co-creative.github.io/netdata/ANALYZERS.md#adonet005-mapped-column-is-not-selected) | The `SELECT` list does not return a column that the type maps. | Select the column, or remove the property. |

At run time:

| Exception | Cause | Fix |
|---|---|---|
| `MappingException` | Before the first row: a mapped column is missing from the result, or its type does not fit the property. The message lists every problem, the unmapped columns and the SQL. | Rename in the SQL with `AS`, set `ColumnNamingConvention` (see below), or correct the property type. See [Checking the result](https://co-creative.github.io/netdata/MAPPING.md#checking-the-result). |
| `NullReferenceException`: "Column 'X' is NULL, but ..." | A `NULL` for a non-nullable value-type property. | Make the property nullable, or use `COALESCE` in the SQL. |
| `NullReferenceException`: "Value is DbNull (NULL) ..." | `AsScalar<int>()` read `NULL` or no row. | Ask for `int?`. |
| `InvalidOperationException` from `Single<T>()` | No row, or more than one. | Use `AsEnumerable<T>().SingleOrDefault()` when the row can be missing. |
| SqlClient: "ExecuteNonQuery requires the command to have a transaction" | A command without the active transaction. | Begin it with `db.BeginTransactionAsync()`, so every command gets it; or pass it to every command (`InTransaction`) and helper (`InsertAsync(items, transaction, cancellationToken)`). |
| `InvalidOperationException` from `StartRecording()` | A recording is already active on this `Db`. | Dispose the first recording. |

## Databases

| Database | What to do |
|---|---|
| SQL Server | `SqlClientFactory.Instance`. Inside a transaction, pass it to every command. Bulk copy and table-valued parameters: [SQL Server extras](https://co-creative.github.io/netdata/SQL_SERVER.md). |
| PostgreSQL | `new Db(dataSource)` with an `NpgsqlDataSource`, or `NpgsqlFactory.Instance`. Columns are lower case: `[MapFromDataRecord(ColumnNamingConvention = NamingConvention.lowercase)]` reads `UnitPrice` from `unit_price`. |
| Oracle | Parameters are `:name` in the SQL. Columns are upper case: `[MapFromDataRecord(ColumnNamingConvention = NamingConvention.UPPERCASE)]` reads `UnitPrice` from `UNIT_PRICE`. |
| DB2 | Columns are upper case, as for Oracle. |
| SQLite | `SqliteFactory.Instance`. Only column names are checked, not types. A `DbConfig` of your own needs `CheckColumnTypes = false`. |
| MySQL | `@name` parameters. A user variable (`SELECT @rownum`) is reported as ADONET003; suppress the warning on that line. |

The CRUD helpers apply the naming convention of the database themselves; a generated mapper takes it only from the attribute. The CRUD helpers send batches only where the provider supports `DbBatch` (SqlClient, Npgsql), and never for Oracle; for SQLite and Oracle they send one command per row. See [Batching](https://co-creative.github.io/netdata/CRUD.md#batching) and [Databases and providers](https://co-creative.github.io/netdata/PROVIDERS.md).

## Show what a change does to the database

When you change data access code, add or update an approval test that records the commands, so that the person who reviews the change sees its effect on the database in the diff. `StartRecording()` records every command the `Db` runs until it is disposed; `ToText()` gives stable text:

```csharp
using System.Data;
using Microsoft.Data.Sqlite;
using Net.Code.ADONet;

using var db = new Db("Data Source=:memory:", SqliteFactory.Instance);
db.Execute("CREATE TABLE Product (Id INTEGER PRIMARY KEY, Name TEXT NOT NULL)");
db.Execute("INSERT INTO Product (Id, Name) VALUES (1, 'Pen')");

using (var recording = db.StartRecording())
{
    RenameProduct(db, 1, "Fountain pen");
    Console.Write(recording.ToText());
}
// #1 non-query Text: rows affected 1
// UPDATE Product SET Name = @name WHERE Id = @id
//   name (String, Input) = 'Fountain pen'
//   id (Int32, Input) = 1

static void RenameProduct(IDb db, int id, string name)
    => db.Sql("UPDATE Product SET Name = @name WHERE Id = @id")
        .WithParameter("name", name, DbType.String)
        .WithParameter("id", id, DbType.Int32)
        .AsNonQuery();
```

In a test, compare the text with a checked-in `.approved.txt` file, or pass it to Verify or ApprovalTests. Give parameters a `DbType` so the recording shows it, and replace generated keys and timestamps with `RecordingOptions.ReplaceValue`. [Testing: recording commands](https://co-creative.github.io/netdata/TESTING.md) has the format and a file compare without a library.
