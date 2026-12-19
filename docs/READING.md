# Reading results

There are three ways to get rows out of a query. They all read the rows as you enumerate them, one at a time, and close the data reader when you stop.

| You want | Use | Trimming and AOT |
|---|---|---|
| Your own type, with a generated mapper | `AsEnumerable<T>()`, `AsEnumerableAsync<T>()`, `Single<T>()`, `SingleAsync<T>()` | yes |
| A type you cannot annotate, or full control | `AsEnumerable(Func<IDataRecord, T>)`, `AsEnumerableAsync(Func<IDataRecord, T>)` | yes |
| The raw data reader | `AsReader()`, `AsReaderAsync()` | yes |

Each read method has an async form with the same name plus `Async`, and the same parameters plus an optional `CancellationToken`.

The examples on this page use this database:

```csharp fragment
using var db = new Db("Data Source=:memory:", SqliteFactory.Instance);
db.Execute("""
    CREATE TABLE Person (Id INTEGER PRIMARY KEY, Name TEXT NOT NULL, Email TEXT);
    INSERT INTO Person VALUES (1, 'Jane', 'jane@example.com'), (2, 'John', NULL);
    """);
```

## Into your own type

Mark the type with `[MapFromDataRecord]` and declare it `partial`. The source generator then writes its mapper at compile time, and `AsEnumerable<T>()` uses it: no reflection, safe for trimming and Native AOT. [Generated mappers](SOURCE_GENERATOR.md) explains what is generated, and [Mapping rows to types](MAPPING.md) gives the rules.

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

[MapFromDataRecord]
public partial record Person(int Id, string Name, string? Email);
```

`Single<T>()` and `SingleAsync<T>()` throw when the query returns no row or more than one, like LINQ's `Single`.

A type without `[MapFromDataRecord]`, or one that is not `partial`, does not compile with these methods (error CS0311). Add the attribute and `partial`, or pass a mapping function, as below.

The async version returns an `IAsyncEnumerable<T>`. Use `await foreach`, or the async LINQ operators (built into .NET 10 and later):

```csharp fragment
var people = await db.Sql("SELECT * FROM Person").AsEnumerableAsync<Person>().ToListAsync();
```

## With your own mapping function

Pass a function from `IDataRecord` to `T` and you decide how each row is read. Use it for types from another assembly, for a single column, or for any shape that has no type of its own. It needs no reflection.

```csharp
using Microsoft.Data.Sqlite;
using Net.Code.ADONet;

using var db = new Db("Data Source=:memory:", SqliteFactory.Instance);
db.Execute("""
    CREATE TABLE Person (Id INTEGER PRIMARY KEY, Name TEXT NOT NULL, Email TEXT);
    INSERT INTO Person VALUES (1, 'Jane', 'jane@example.com'), (2, 'John', NULL);
    """);

var names = db.Sql("SELECT Id, Name FROM Person ORDER BY Id")
    .AsEnumerable(record => $"{record.GetInt32(0)}. {record.GetString(1)}");

foreach (var name in names)
{
    Console.WriteLine(name);
}
// 1. Jane
// 2. John

var pairs = db.Sql("SELECT Id, Name FROM Person ORDER BY Id")
    .AsEnumerable(record => KeyValuePair.Create(record.GetInt32(0), record.GetString(1)));
Console.WriteLine(pairs.First()); // [1, Jane]
```

A generated mapper is such a function too: `AsEnumerable(PersonMapper.ToPerson)` does the same as `AsEnumerable<Person>()`.

`IDataRecord` has getters for the common types. The library adds a few that it lacks, or that providers implement differently: `GetDateOnly`, `GetTimeOnly`, `GetTimeSpan`, `GetDateTimeOffset`, `GetByteArray` and `GetEnum<TEnum>`. Each accepts the representations providers actually return: `GetDateOnly` reads both a `DateOnly` (Npgsql 10) and a `DateTime` (most others). `Get<T>(name)` reads a column by name, converts it to `T` and turns `NULL` into `null`.

## Multiple result sets

A query that returns several result sets can be read in one go. `AsMultiResultSet<T1, T2>()` (up to five types) returns a tuple of collections, one per result set, each mapped with its generated mapper. `AsMultiResultSetAsync<T1, T2>()` is the async form.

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

[MapFromDataRecord]
public partial record Person(int Id, string Name, string? Email);

[MapFromDataRecord]
public partial record Totals(int People, int WithEmail);
```

For types without a generated mapper, pass one mapping function per result set, in order:

```csharp
using Microsoft.Data.Sqlite;
using Net.Code.ADONet;

using var db = new Db("Data Source=:memory:", SqliteFactory.Instance);
db.Execute("""
    CREATE TABLE Person (Id INTEGER PRIMARY KEY, Name TEXT NOT NULL, Email TEXT);
    INSERT INTO Person VALUES (1, 'Jane', 'jane@example.com'), (2, 'John', NULL);
    """);

var (names, count) = await db
    .Sql("SELECT Name FROM Person ORDER BY Id; SELECT COUNT(*) FROM Person")
    .AsMultiResultSetAsync(r => r.GetString(0), r => r.GetInt32(0));

Console.WriteLine(string.Join(", ", names)); // Jane, John
Console.WriteLine(count.Single()); // 2
```

## The data reader

`AsReader()` returns the provider's data reader, and `AsReaderAsync()` a `DbDataReader`. You dispose it. Use it to read large or unusual results field by field, or to hand the rows to an API that takes an `IDataReader`, such as `DataTable.Load` or `SqlBulkCopy`.

```csharp fragment
using var reader = db.Sql("SELECT Id, Name FROM Person").AsReader();
var table = new DataTable();
table.Load(reader);
```
