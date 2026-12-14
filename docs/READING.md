# Reading results

There are four ways to get rows out of a query. They all read the rows as you enumerate them, one at a time, and close the data reader when you stop.

| You want | Use | Trimming and AOT |
|---|---|---|
| Your own type, mapped by column name | `AsEnumerable<T>()`, `AsEnumerableAsync<T>()` | no; see [generated mappers](SOURCE_GENERATOR.md) |
| Full control over the mapping | `AsEnumerable(Func<IDataRecord, T>)`, `AsEnumerableAsync(Func<IDataRecord, T>)` | yes |
| A quick look, without a type | `AsEnumerable()`, `AsEnumerableAsync()`, returning `dynamic` | no |
| The raw data reader | `AsReader()`, `AsReaderAsync()` | yes |

The examples on this page use this database:

```csharp fragment
using var db = new Db("Data Source=:memory:", SqliteFactory.Instance);
db.Execute("""
    CREATE TABLE Person (Id INTEGER PRIMARY KEY, Name TEXT NOT NULL, Email TEXT);
    INSERT INTO Person VALUES (1, 'Jane', 'jane@example.com'), (2, 'John', NULL);
    """);
```

## Into your own type

`AsEnumerable<T>()` maps each row to a `T` by column name. `T` can be a record or a class with a constructor that takes every property, or a class with a parameterless constructor and settable properties. [Mapping rows to types](MAPPING.md) gives the exact rules.

```csharp
using Microsoft.Data.Sqlite;
using Net.Code.ADONet;

using var db = new Db("Data Source=:memory:", SqliteFactory.Instance);
db.Execute("""
    CREATE TABLE Person (Id INTEGER PRIMARY KEY, Name TEXT NOT NULL, Email TEXT);
    INSERT INTO Person VALUES (1, 'Jane', 'jane@example.com'), (2, 'John', NULL);
    """);

foreach (var person in db.Sql("SELECT * FROM Person").AsEnumerable<Person>())
{
    Console.WriteLine($"{person.Name}: {person.Email ?? "no email"}");
}
// Jane: jane@example.com
// John: no email

var jane = db.Sql("SELECT * FROM Person WHERE Id = @id").WithParameter("id", 1).Single<Person>();
Console.WriteLine(jane.Email); // jane@example.com

record Person(int Id, string Name, string? Email);
```

`Single<T>()` and `SingleAsync<T>()` throw when the query returns no row or more than one, like LINQ's `Single`.

The async version returns an `IAsyncEnumerable<T>`. Use `await foreach`, or the async LINQ operators (built into .NET 10 and later):

```csharp fragment
var people = await db.Sql("SELECT * FROM Person").AsEnumerableAsync<Person>().ToListAsync();
```

## With your own mapping function

Pass a function from `IDataRecord` to `T` and you decide how each row is read. This is the fastest way to read rows and needs no reflection. A [generated mapper](SOURCE_GENERATOR.md) is such a function, written for you.

```csharp
using System.Data;
using Microsoft.Data.Sqlite;
using Net.Code.ADONet;

using var db = new Db("Data Source=:memory:", SqliteFactory.Instance);
db.Execute("""
    CREATE TABLE Person (Id INTEGER PRIMARY KEY, Name TEXT NOT NULL, Email TEXT);
    INSERT INTO Person VALUES (1, 'Jane', 'jane@example.com'), (2, 'John', NULL);
    """);

var names = db.Sql("SELECT Id, Name FROM Person ORDER BY Id")
    .AsEnumerable((IDataRecord record) => $"{record.GetInt32(0)}. {record.GetString(1)}");

foreach (var name in names)
{
    Console.WriteLine(name);
}
// 1. Jane
// 2. John
```

**Give the lambda's parameter its type**, `(IDataRecord record) => ...`, as above. An untyped lambda, `record => ...`, binds to the overload that takes a `dynamic` row: it still runs, but through `dynamic`, without type checking, and not in AOT code. A method group such as a [generated mapper](SOURCE_GENERATOR.md) needs no type.

`IDataRecord` has getters for the common types. The library adds a few that it lacks, or that providers implement differently: `GetDateOnly`, `GetTimeOnly`, `GetTimeSpan`, `GetDateTimeOffset`, `GetByteArray` and `GetEnum<TEnum>`. Each accepts the representations providers actually return: `GetDateOnly` reads both a `DateOnly` (Npgsql 10) and a `DateTime` (most others).

## As dynamic

Without a type, each row is a `dynamic` object with a property per column. `NULL` reads as `null`. Handy for scripts and quick checks; the column names are only checked when the code runs.

```csharp
using Microsoft.Data.Sqlite;
using Net.Code.ADONet;

using var db = new Db("Data Source=:memory:", SqliteFactory.Instance);
db.Execute("""
    CREATE TABLE Person (Id INTEGER PRIMARY KEY, Name TEXT NOT NULL, Email TEXT);
    INSERT INTO Person VALUES (1, 'Jane', 'jane@example.com'), (2, 'John', NULL);
    """);

foreach (var row in db.Sql("SELECT Name, Email FROM Person").AsEnumerable())
{
    Console.WriteLine($"{row.Name} {row.Email ?? "-"}");
}
// Jane jane@example.com
// John -
```

`CommandBuilder` has a `Select` method, so LINQ query syntax works on it, with a `dynamic` row:

```csharp fragment
var names = from row in db.Sql("SELECT Name FROM Person") select (string)row.Name;
```

## Multiple result sets

A query that returns several result sets can be read in one go. `AsMultiResultSet<T1, T2>()` (up to five types) returns a tuple of lists; `AsMultiResultSet()` returns a list of `dynamic` rows per result set.

```csharp
using Microsoft.Data.Sqlite;
using Net.Code.ADONet;

using var db = new Db("Data Source=:memory:", SqliteFactory.Instance);
db.Execute("""
    CREATE TABLE Person (Id INTEGER PRIMARY KEY, Name TEXT NOT NULL, Email TEXT);
    INSERT INTO Person VALUES (1, 'Jane', 'jane@example.com'), (2, 'John', NULL);
    """);

var (people, totals) = db
    .Sql("SELECT * FROM Person; SELECT COUNT(*) AS People, COUNT(Email) AS WithEmail FROM Person")
    .AsMultiResultSet<Person, Totals>();

Console.WriteLine(people.Count); // 2
Console.WriteLine(totals.Single()); // Totals { People = 2, WithEmail = 1 }

record Person(int Id, string Name, string? Email);
record Totals(int People, int WithEmail);
```

## The data reader

`AsReader()` returns the provider's data reader, and `AsReaderAsync()` a `DbDataReader`. You dispose it. Use it to read large or unusual results field by field, or to hand the rows to an API that takes an `IDataReader`, such as `DataTable.Load` or `SqlBulkCopy`.

```csharp fragment
using var reader = db.Sql("SELECT Id, Name FROM Person").AsReader();
var table = new DataTable();
table.Load(reader);
```
