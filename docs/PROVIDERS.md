# Databases and providers

Net.Code.ADONet talks to the database through its ADO.NET provider, so it works with any database that has one. A few databases need different settings; a `DbConfig` holds them.

## What a DbConfig sets

- **A naming convention**, which turns property and type names into column and table names for the [CRUD helpers](CRUD.md). [Generated mappers](SOURCE_GENERATOR.md#column-names) do not use it; they take the convention from `[MapFromDataRecord(ColumnNamingConvention = ...)]`.
- **The parameter prefix** the CRUD helpers write in their SQL: `@` or `:`.
- **A command hook**, run on every new command, for provider settings.
- **Whether column types are checked** (`CheckColumnTypes`) before the first row is read; see [Checking the result](MAPPING.md#checking-the-result). On for every configuration except `DbConfig.SQLite`.

## The built-in configurations

`new Db(connectionString, factory)` and `new Db(dataSource)` pick the configuration from the provider's type name:

| Configuration | Chosen for | Table and column names | Prefix | Command hook |
|---|---|---|---|---|
| `DbConfig.Default` | every other provider: SQL Server, MySQL, ... | as in .NET: `OrderLine` | `@` | none |
| `DbConfig.SQLite` | `Microsoft.Data.Sqlite...`, `System.Data.SQLite...` | as in .NET: `OrderLine` | `@` | none; column types are not checked |
| `DbConfig.PostGreSQL` | `Npgsql...` | lower case with underscores: `order_line` | `@` | none |
| `DbConfig.Oracle` | `Oracle...` | upper case with underscores: `ORDER_LINE` | `:` | sets `BindByName = true` |
| `DbConfig.DB2` | `IBM...` | upper case with underscores: `ORDER_LINE` | `@` | none |

`DbConfig.FromProviderFactory(factory)` and `DbConfig.FromProviderName(name)` return the same choice, for when you construct a `Db` from a connection. For a data source that the provider does not implement itself, such as the one `SqliteFactory.Instance.CreateDataSource(...)` returns, `new Db(dataSource)` uses the type of the connection it creates.

## Naming conventions

The convention converts a name at each capital letter: `OrderDate` becomes `ORDER_DATE` for Oracle and `order_date` for PostgreSQL. Reading back, a column is first matched exactly, then ignoring case, so `ORDER_DATE` and `order_date` both find `OrderDate`.

A run of capitals is one word: `OrderID` becomes `ORDER_ID`, and `XMLData` becomes `XML_DATA`. (Before 7.2 it became `ORDER_I_D`; columns named that way are still found, through `FromDb`.)

In your own SQL, the convention plays no part in the names you write; it only applies when the CRUD helpers match a column to a property. With PostgreSQL, `SelectAll<Order>()` fills `OrderDate` from `order_date`. For a generated mapper, set `ColumnNamingConvention = NamingConvention.lowercase` on the attribute.

## Oracle

Oracle's provider binds parameters by position unless the command sets `BindByName`. The Oracle configuration sets it on every command, so named parameters work as with other databases. Write them with a colon in the SQL:

```csharp fragment
var orders = db.Sql("SELECT * FROM ORDERS WHERE CUSTOMER_ID = :customerId")
    .WithParameter("customerId", 42)
    .AsEnumerable<Order>(); // Order: [MapFromDataRecord(ColumnNamingConvention = NamingConvention.UPPERCASE)]
```

Because the hook sets a provider property, the CRUD helpers do not use `DbBatch` with Oracle.

## Your own configuration

Construct a `DbConfig` with a command hook and a `MappingConvention`, and pass it with a connection or a data source:

```csharp
using System.Data;
using Microsoft.Data.Sqlite;
using Net.Code.ADONet;

var config = new DbConfig(
    command => command.CommandTimeout = 120,
    new MappingConvention(
        ToDb: name => name.ToLowerInvariant(),
        FromDb: name => name,
        Escape: '@'));

using var connection = new SqliteConnection("Data Source=:memory:");
using var db = new Db(connection, config);
db.Execute("CREATE TABLE note (text TEXT)");
db.Insert([new Note("hello")]);
Console.WriteLine(db.Count<Note>()); // 1

record Note(string Text);
```

`ToDb` maps a .NET name to a database name. `FromDb` maps a column name back to a .NET name; it is used when a column matches no property through `ToDb`. `Escape` is the parameter prefix.

A configuration of your own checks column types. For SQLite, turn that off, as `DbConfig.SQLite` does: `new DbConfig(hook, convention) { CheckColumnTypes = false }`.

Create a configuration once and reuse it, for example in a static field. Conventions are compared by their delegates, so a new configuration with new lambdas for every `Db` defeats the caches the library keeps per convention.

A configuration with a command hook does not use `DbBatch` for the CRUD helpers; see [batching](CRUD.md#batching).
