# Commands and parameters

`db.Sql(text)` and `db.StoredProcedure(name)` return a `CommandBuilder`. Its `With...` methods set up the command and return the same builder; its `As...` methods run it. Nothing touches the database until an `As...` method runs.

```csharp
using Microsoft.Data.Sqlite;
using Net.Code.ADONet;

using var db = new Db("Data Source=:memory:", SqliteFactory.Instance);

// Execute is a shortcut for Sql(text).AsNonQuery()
db.Execute("CREATE TABLE Product (Id INTEGER PRIMARY KEY, Name TEXT, Price REAL)");

var inserted = db.Sql("INSERT INTO Product (Name, Price) VALUES (@name, @price), (@name2, @price2)")
    .WithParameters(new { name = "Pen", price = 1.5, name2 = "Ink", price2 = 4.25 })
    .AsNonQuery();
Console.WriteLine(inserted); // 2

var total = db.Sql("SELECT SUM(Price) FROM Product").AsScalar<decimal>();
Console.WriteLine(total); // 5.75
```

## Running a command

| Method | Returns | ADO.NET equivalent |
|---|---|---|
| `AsNonQuery()` | the number of rows affected | `ExecuteNonQuery` |
| `AsScalar<T>()` | the first column of the first row, converted to `T` | `ExecuteScalar` |
| `AsScalar()` | the same, as `object?` | `ExecuteScalar` |
| `AsReader()` | an `IDataReader`; dispose it | `ExecuteReader` |
| `AsEnumerable...`, `Single<T>`, `AsMultiResultSet...` | rows; see [Reading results](READING.md) | `ExecuteReader` |

Each has an async counterpart with the same name plus `Async` (`AsNonQueryAsync`, `AsScalarAsync`, `AsReaderAsync`, `AsEnumerableAsync...`, `SingleAsync<T>`, `AsMultiResultSetAsync...`), with the same parameters and an optional last parameter `CancellationToken cancellationToken = default`.

`AsScalar<T>()` converts the value: a `long` from SQLite to `int`, a `decimal` to `double`, a string or a number to an enum. When the result is `NULL`, or there is no row, it returns `null` for a reference type or a nullable value type. For a non-nullable value type it throws, so ask for `int?` rather than `int` when the result can be `NULL`.

## Parameters

### From an object

`WithParameters(object)` adds a parameter for each public property, with the property name as the parameter name. An anonymous object is the usual choice; any class or record works.

```csharp fragment
db.Sql("SELECT * FROM Product WHERE Price BETWEEN @min AND @max")
    .WithParameters(new { min = 1, max = 10 });
```

### One at a time

`WithParameter(name, value)` adds one parameter, or replaces the value if a parameter with that name is already there. `null` is sent as `DBNull.Value`.

When the provider should not infer the type, give it: `WithParameter(name, value, DbType.String, size: 100)`. A fixed size for strings and binary values also lets SQL Server reuse the query plan for values of different lengths.

For anything else (an output parameter, a provider-specific type) create the parameter yourself and pass it:

```csharp
using System.Data;
using Microsoft.Data.SqlClient;
using Net.Code.ADONet;

await using var db = new Db("Server=.;Database=Shop;Integrated Security=true", SqlClientFactory.Instance);

var newId = new SqlParameter("@id", SqlDbType.Int) { Direction = ParameterDirection.Output };
await db.StoredProcedure("AddProduct")
    .WithParameter("name", "Pencil")
    .WithParameter(newId)
    .AsNonQueryAsync();

Console.WriteLine($"New product {newId.Value}");
```

Name the parameters in the SQL with the prefix of the database: `@name` for SQL Server, PostgreSQL, SQLite, MySQL and DB2, `:name` for Oracle. The names you pass to `WithParameter` can leave the prefix out.

### Table-valued parameters

SQL Server can take a whole list as one parameter. See [SQL Server extras](SQL_SERVER.md#table-valued-parameters).

## Stored procedures

`StoredProcedure(name)` sets the command type to `CommandType.StoredProcedure`; everything else works as with `Sql`.

```csharp fragment
var orders = db.StoredProcedure("GetOrdersForCustomer")
    .WithParameter("customerId", 42)
    .AsEnumerable<Order>();
```

## Timeouts and cancellation

`WithTimeout(TimeSpan)` sets the command timeout. ADO.NET counts in whole seconds, so the timeout is rounded up: 500 ms becomes one second, not zero, which would mean no timeout at all. `TimeSpan.Zero` does mean no timeout.

Every async method takes an optional `CancellationToken` as its last parameter. For the methods that return `IAsyncEnumerable<T>`, you can also pass it with `WithCancellation`:

```csharp fragment
await foreach (var product in db.Sql("SELECT * FROM Product").AsEnumerableAsync<Product>().WithCancellation(token))
{
    // ...
}
```

## Running a command more than once

A `CommandBuilder` keeps its `DbCommand`, so you can change a parameter and run it again. Dispose the builder when you are done with it.

```csharp
using Microsoft.Data.Sqlite;
using Net.Code.ADONet;

using var db = new Db("Data Source=:memory:", SqliteFactory.Instance);
db.Execute("CREATE TABLE Square (N INTEGER, Value INTEGER)");

using (var insert = db.Sql("INSERT INTO Square VALUES (@n, @value)"))
{
    for (var n = 1; n <= 3; n++)
    {
        insert.WithParameter("n", n).WithParameter("value", n * n).AsNonQuery();
    }
}

Console.WriteLine(db.Sql("SELECT SUM(Value) FROM Square").AsScalar<int>()); // 14
```

To insert many objects, the [CRUD helpers](CRUD.md) do this for you, in batches where the provider allows it.

## The underlying command

`CommandBuilder.Command` is the `DbCommand` itself, for settings the builder does not cover. `WithCommandText(text)` and `OfType(CommandType)` change the text and type after the fact.
