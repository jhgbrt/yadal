# Mapping rows to types

This page describes how a row becomes a `T`. There are two mappings:

- **Generated mappers**, used by `AsEnumerable<T>()`, `AsEnumerableAsync<T>()`, `Single<T>()`, `SingleAsync<T>()` and `AsMultiResultSet<...>()`. The [source generator](SOURCE_GENERATOR.md) writes them at compile time for each `partial` type marked `[MapFromDataRecord]`.
- **Reflection**, used by the [CRUD helpers](CRUD.md) (`SelectOne`, `SelectAll` and their async forms), which also turn a `T` into a statement.

## Generated mappers

**A record** is created through its constructor; every constructor parameter needs a column. **A class** is created through its parameterless constructor, and every property is set from its column. A missing column throws the provider's exception for an unknown column name.

```csharp
using Microsoft.Data.Sqlite;
using Net.Code.ADONet;

using var db = new Db("Data Source=:memory:", SqliteFactory.Instance);
db.Execute("CREATE TABLE Customer (Id INTEGER, Name TEXT, Country TEXT)");
db.Execute("INSERT INTO Customer VALUES (1, 'Contoso', 'BE')");

var record = db.Sql("SELECT Id, Name, Country FROM Customer").Single<CustomerRecord>();
Console.WriteLine(record); // CustomerRecord { Id = 1, Name = Contoso, Country = BE }

var customer = db.Sql("SELECT Id, Name, Country FROM Customer").Single<Customer>();
Console.WriteLine($"{customer.Name} {customer.Country}"); // Contoso BE

[MapFromDataRecord]
public partial record CustomerRecord(int Id, string Name, string Country);

[MapFromDataRecord]
public partial class Customer
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Country { get; set; } = "";
}
```

### Column names

A property reads the column with its own name, or the name in `[Column("name")]` (from `System.ComponentModel.DataAnnotations.Schema`). `ColumnNamingConvention` on the attribute turns `UnitPrice` into `unit_price` or `UNIT_PRICE`; see [Generated mappers](SOURCE_GENERATOR.md#column-names). The convention is fixed when the code is compiled, not taken from the `Db`. Providers look up a column name ignoring case when there is no exact match. You can always rename in the SQL instead: `SELECT order_date AS OrderDate`.

### Values

Each column is read with the getter for the property type (`GetInt32`, `GetString`, `GetDateOnly`, ...), and the provider converts the value where it can: SQLite's integers fit an `int` property. Enums are read from a number or, ignoring case, from their name. `DateOnly`, `TimeOnly`, `TimeSpan` and `DateTimeOffset` accept the representations providers return; Npgsql 10 returns `DateOnly` and `TimeOnly` for `date` and `time` columns, most others `DateTime` and `TimeSpan`.

```csharp
using Microsoft.Data.Sqlite;
using Net.Code.ADONet;

using var db = new Db("Data Source=:memory:", SqliteFactory.Instance);
db.Execute("CREATE TABLE Ticket (Id INTEGER, Priority TEXT, Due TEXT, Closed INTEGER)");
db.Execute("INSERT INTO Ticket VALUES (7, 'high', '2026-12-24', NULL)");

var ticket = db.Sql("SELECT * FROM Ticket").Single<Ticket>();
Console.WriteLine($"{ticket.Id} {ticket.Priority} {ticket.Due:yyyy-MM-dd} {ticket.Closed is null}"); // 7 High 2026-12-24 True

public enum Priority { Low, Normal, High }

[MapFromDataRecord]
public partial record Ticket(int Id, Priority Priority, DateTime Due, bool? Closed);
```

**Make a property nullable when its column can be `NULL`.** A nullable property (`int?`, `string?`) reads `NULL` as `null`. A `NULL` for a non-nullable value type (`int`, `bool`, `DateTime`, an enum) throws a `NullReferenceException` that names the column. A `NULL` for a non-nullable `string` or `byte[]` is left to the provider, which throws.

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

[MapFromDataRecord]
public partial record Score(string Player, int Points);

[MapFromDataRecord]
public partial record NullableScore(string Player, int? Points);
```

## Reflection, in the CRUD helpers

The CRUD helpers map any type, without an attribute, through reflection compiled to delegates once per type. They are not safe for trimming or Native AOT.

**A record, or a class with one constructor that takes every property.** When `T` has exactly one public constructor, and its parameters have the same names and types, in the same order, as the public properties, each row is passed to that constructor. Every property must have a column; a missing column throws an `InvalidOperationException` that names it.

**A class with a parameterless constructor.** Otherwise `T` needs a public parameterless constructor. Each column is written to the public settable property with the same name. A column without a property is ignored, and a property without a column keeps its default value.

Column names:

- A column matches a property when the names are equal, or else when they are equal ignoring case. An exact match wins when two properties differ only in case.
- `[Column("name")]` gives a property another column name.
- The database's [mapping convention](PROVIDERS.md#naming-conventions) turns property names into column names: `OrderDate` is matched to `ORDER_DATE` for Oracle and DB2, and to `order_date` for PostgreSQL. The convention applies to the name in `[Column]` too.
- When no column matches that way, the convention's `FromDb` turns the column names back into .NET names, and those are compared with the property names, ignoring case: `ORDER_I_D` still finds `OrderID`.

Values are converted to the property type when they differ: `NULL` becomes `null` for reference types and nullable value types; numbers convert between numeric types (Oracle's `decimal` fits an `int`); enums are read from a number or a name; `DateTime` converts to `DateOnly` and `DateTimeOffset`, `TimeSpan` to `TimeOnly`, and back; anything else goes through `Convert.ChangeType`. A `NULL` for a non-nullable value type throws the same `NullReferenceException` as a generated mapper.

### Which properties take part

Only public instance properties take part: a public getter is needed to write a value to the database, a public setter to read one into the object. Indexers, static properties and non-public accessors (`{ get; private set; }`) are skipped.

### Table names and keys

- The table is named after the type, or after `[Table("name")]`, with the mapping convention applied.
- The key is the property marked `[Key]` (several for a composite key), or else the property named `Id`, or else `{TypeName}Id`.
- A key marked `[DatabaseGenerated(DatabaseGeneratedOption.Identity)]` (or `Computed`) is left out of inserts.
