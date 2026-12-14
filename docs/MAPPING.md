# Mapping rows to types

This page describes how `AsEnumerable<T>()`, `AsEnumerableAsync<T>()`, `Single<T>()` and `AsMultiResultSet<...>()` turn a row into a `T`, and how the [CRUD helpers](CRUD.md) turn a `T` into a statement. The mapping uses reflection, compiled to delegates once per type. For code that is trimmed or compiled ahead of time, use a [generated mapper](SOURCE_GENERATOR.md) instead.

## Two shapes of type

**A record, or a class with one constructor that takes every property.** When `T` has exactly one public constructor, and its parameters have the same names and types, in the same order, as the public properties, each row is passed to that constructor. A positional record is the typical case. Every property must have a column in the result; a missing column throws an `InvalidOperationException` that names it.

**A class with a parameterless constructor.** Otherwise `T` needs a public parameterless constructor. Each column is written to the public settable property with the same name. A column without a property is ignored, and a property without a column keeps its default value.

```csharp
using Microsoft.Data.Sqlite;
using Net.Code.ADONet;

using var db = new Db("Data Source=:memory:", SqliteFactory.Instance);
db.Execute("CREATE TABLE Customer (Id INTEGER, Name TEXT, Country TEXT)");
db.Execute("INSERT INTO Customer VALUES (1, 'Contoso', 'BE')");

// a record: every property needs a column
var record = db.Sql("SELECT Id, Name, Country FROM Customer").Single<CustomerRecord>();
Console.WriteLine(record); // CustomerRecord { Id = 1, Name = Contoso, Country = BE }

// a class: only the columns in the query are set
var customer = db.Sql("SELECT Id, Name FROM Customer").Single<Customer>();
Console.WriteLine($"{customer.Name} {customer.Country}"); // Contoso (unknown)

record CustomerRecord(int Id, string Name, string Country);

class Customer
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Country { get; set; } = "(unknown)";
}
```

## Column names

A column matches a property when the names are equal, or else when they are equal ignoring case. An exact match wins when two properties differ only in case.

- `[Column("name")]` (from `System.ComponentModel.DataAnnotations.Schema`) gives a property another column name.
- The database's [mapping convention](PROVIDERS.md#naming-conventions) turns property names into column names: `OrderDate` is matched to `ORDER_DATE` for Oracle and DB2, and to `order_date` for PostgreSQL. The convention applies to the name in `[Column]` too.
- When no column matches that way, the convention's `FromDb` turns the column names back into .NET names, and those are compared with the property names, ignoring case: `ORDER_I_D` still finds `OrderID`.
- You can always rename in the SQL instead: `SELECT order_date AS OrderDate`.

## Values

Values are converted to the property type when they differ:

- `NULL` becomes `null` for reference types and nullable value types.
- Numbers convert between numeric types: SQLite's `long` fits an `int` property, Oracle's `decimal` an `int` or a `long`.
- Enums are read from a number or, ignoring case, from their name.
- `DateTime` converts to `DateOnly` and `DateTimeOffset`, `TimeSpan` to `TimeOnly`, and back. Npgsql 10 returns `DateOnly` and `TimeOnly` for `date` and `time` columns; a `DateTime` or `TimeSpan` property still works.
- Anything else goes through `Convert.ChangeType`.

```csharp
using Microsoft.Data.Sqlite;
using Net.Code.ADONet;

using var db = new Db("Data Source=:memory:", SqliteFactory.Instance);
db.Execute("CREATE TABLE Ticket (Id INTEGER, Priority TEXT, Due TEXT, Closed INTEGER)");
db.Execute("INSERT INTO Ticket VALUES (7, 'high', '2026-12-24', NULL)");

var ticket = db.Sql("SELECT * FROM Ticket").Single<Ticket>();
Console.WriteLine($"{ticket.Id} {ticket.Priority} {ticket.Due:yyyy-MM-dd} {ticket.Closed is null}"); // 7 High 2026-12-24 True

enum Priority { Low, Normal, High }
record Ticket(int Id, Priority Priority, DateTime Due, bool? Closed);
```

**Make a property nullable when its column can be `NULL`.** A `NULL` for a non-nullable value type (`int`, `bool`, `DateTime`, an enum) throws a `NullReferenceException` that names the column, whether the value goes through a constructor, a property setter or a [generated mapper](SOURCE_GENERATOR.md). A `NULL` for a reference type, such as `string`, becomes `null`.

```csharp
using Microsoft.Data.Sqlite;
using Net.Code.ADONet;

using var db = new Db("Data Source=:memory:", SqliteFactory.Instance);
db.Execute("CREATE TABLE Score (Player TEXT, Points INTEGER)");
db.Execute("INSERT INTO Score VALUES ('Ann', NULL)");

try
{
    db.Sql("SELECT * FROM Score").Single<Score>();
}
catch (NullReferenceException e)
{
    Console.WriteLine(e.Message.Split('.')[0]); // Column 'Points' is NULL, but the Score member it maps to is a non-nullable value type
}

Console.WriteLine(db.Sql("SELECT * FROM Score").Single<NullableScore>().Points is null); // True

record Score(string Player, int Points);
record NullableScore(string Player, int? Points);
```

## Which properties take part

Only public instance properties take part: a public getter is needed to write a value to the database, a public setter to read one into the object. Indexers, static properties and non-public accessors (`{ get; private set; }`) are skipped.

## Table names and keys

The [CRUD helpers](CRUD.md) also need a table and a key:

- The table is named after the type, or after `[Table("name")]`, with the mapping convention applied.
- The key is the property marked `[Key]` (several for a composite key), or else the property named `Id`, or else `{TypeName}Id`.
- A key marked `[DatabaseGenerated(DatabaseGeneratedOption.Identity)]` (or `Computed`) is left out of inserts.
