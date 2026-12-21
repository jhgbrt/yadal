[![CI](https://github.com/co-creative/netdata/actions/workflows/ci.yml/badge.svg)](https://github.com/co-creative/netdata/actions/workflows/ci.yml)
[![Docs](https://github.com/co-creative/netdata/actions/workflows/pages.yml/badge.svg)](https://co-creative.github.io/netdata/)
[![NuGet](https://img.shields.io/nuget/v/Net.Code.ADONet.svg)](https://www.nuget.org/packages/Net.Code.ADONet)
[![Downloads](https://img.shields.io/nuget/dt/Net.Code.ADONet.svg)](https://www.nuget.org/packages/Net.Code.ADONet)

# YaDal - yet another data access layer

In a nutshell, this library is
- a light-weight Fluent API for ADO.Net
- small enough
- designed to help you get rid of the DBNull.Value mess, as well as the overall ADO.Net cruft
- NOT an ORM

Install it from NuGet: `dotnet add package Net.Code.ADONet`

## Quick start

```csharp
// from a connection string and provider factory...
await using var db = new Db(connectionString, SqlClientFactory.Instance);
// ...or (.NET 8+) from a DbDataSource; the Db does not own the data source, so dispose it yourself
// (typically it is a singleton): await using var dataSource = NpgsqlDataSource.Create(connectionString);
//                                 await using var db = new Db(dataSource);

// map rows to objects, with a mapper the source generator writes for [MapFromDataRecord] partial types
var adults = await db.Sql("SELECT * FROM Person WHERE Age >= @age")
    .WithParameters(new { age = 18 })
    .AsEnumerableAsync<Person>(cancellationToken)
    .ToListAsync(cancellationToken);

// scalars, non-queries, explicit parameter types, timeouts
var count = await db.Sql("SELECT COUNT(*) FROM Person").AsScalarAsync<int>(cancellationToken);
await db.Sql("UPDATE Person SET Name = @name WHERE Id = @id")
    .WithParameter("name", "Jane", DbType.String, size: 100)
    .WithParameter("id", 42)
    .WithTimeout(TimeSpan.FromSeconds(30))
    .AsNonQueryAsync(cancellationToken);

// simple CRUD (table/column names follow the database's mapping convention);
// sent in batches when the provider supports DbBatch (e.g. SqlClient, Npgsql; not with Oracle)
await db.InsertAsync(people, cancellationToken);
var person = await db.SelectOneAsync<Person>(42, cancellationToken);
```

All async methods take an optional `CancellationToken` as their last parameter. A `Db` wraps a single connection that is opened when the
first command executes; it is not thread-safe, so create one per unit of work and rely on connection pooling.

## Source generated mappers (AOT-friendly)

`AsEnumerable<T>()`, `Single<T>()`, `AsMultiResultSet<...>()` and their async forms read types that the source
generator maps. Mark the type with `[MapFromDataRecord]` and declare it `partial`:

```csharp
[MapFromDataRecord]
public partial record Product(int Id, string Name, decimal Price);

var products = db.Sql("SELECT Id, Name, Price FROM Product").AsEnumerable<Product>().ToList();

// any other type: pass a mapping function
var points = db.Sql("SELECT X, Y FROM Point").AsEnumerable(r => new Point(r.GetInt32(0), r.GetInt32(1))).ToList();
```

These read methods need no reflection and are safe for trimming and Native AOT. `WithParameters(object)` and the CRUD
helpers use reflection and are annotated as not trimming/AOT compatible.

Version 8.0 targets .NET 8 and later. Upgrading from 7.x: see [Migrating to 8.0](https://co-creative.github.io/netdata/MIGRATING_TO_8.html).

Documentation: **[co-creative.github.io/netdata](https://co-creative.github.io/netdata/)**, with a [quickstart](https://co-creative.github.io/netdata/QUICKSTART.html),
a guide to every part of the API and the [release notes](https://co-creative.github.io/netdata/RELEASE_NOTES.html).

Try it without installing anything: the [playground](https://co-creative.github.io/netdata/playground/) compiles C# with the
source generator and the analyzers and runs it against SQLite, all in the browser. Each runnable example in the
documentation has a "Try it" link that opens it there.

## For coding agents

The [agent guide](https://co-creative.github.io/netdata/FOR_AGENTS.html) gives the call for each task, the rules and the fix
for each error. [llms.txt](https://co-creative.github.io/netdata/llms.txt) lists every page of the documentation as Markdown,
for any agent. The package contains the same guide as `AGENTS.md`.

For Claude Code, install the guide as a skill:

```
/plugin marketplace add co-creative/netdata
/plugin install yadal@yadal
```
