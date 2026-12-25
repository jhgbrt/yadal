# Migrating to 8.0

Version 8.0 removes the `dynamic` read API and the reflection behind `AsEnumerable<T>()`, and keeps one async method per operation. This page lists each removed or changed member and what to write instead. The [release notes](RELEASE_NOTES.md#800-preview2) list the same changes.

## Target framework

8.0 targets `net10.0` only; `net8.0` and `netstandard2.1` are gone. Projects on .NET 10 or later upgrade as below. Projects on .NET 8 or 9, which are out of support, move to .NET 10 or later first. Projects on .NET Core 3.x, Mono, Xamarin or Unity stay on 7.x.

## Microsoft.Data.SqlClient 8

8.0 depends on `Microsoft.Data.SqlClient` 8, which itself needs .NET 10. For SQL Server, check these changes of the driver:

- Waiting for a pooled connection now counts towards `Connect Timeout`, so opening a connection can time out sooner when the pool is busy.
- `MultiSubnetFailover` is on by default for eligible TCP connections, and a remote connection may no longer fall back to Named Pipes.
- `Type System Version=SQL Server 2005` is removed; delete it from the connection string.
- If you reference `Microsoft.Data.SqlClient.Extensions.Azure`, use the same version as `Microsoft.Data.SqlClient`.

The [release notes of SqlClient 8.0](https://github.com/dotnet/SqlClient/releases/tag/v8.0.0) give the full list. Other databases are not affected.

## Generic read methods need a generated mapper

`AsEnumerable<T>()`, `AsEnumerableAsync<T>()`, `Single<T>()`, `SingleAsync<T>()` and `AsMultiResultSet<T1, ...>()` now require `T : IMapFromDataRecord<T>`. They map with the mapper the [source generator](SOURCE_GENERATOR.md) writes, not with reflection. A call with any other type does not compile:

- **CS0311** for a class or a record: "There is no implicit reference conversion from 'Person' to 'IMapFromDataRecord&lt;Person&gt;'".
- **CS0315** for a struct: "There is no boxing conversion from 'Person' to 'IMapFromDataRecord&lt;Person&gt;'".

There are two fixes.

**Add `[MapFromDataRecord]` and `partial`** to the type (and `partial` to every type that contains it). The type must be `public`. The generator then implements `IMapFromDataRecord<T>`; if `partial` is missing it reports warning `ADONET002`.

```csharp fragment
// 7.x
record Person(int Id, string Name);

// 8.0
[MapFromDataRecord]
public partial record Person(int Id, string Name);
```

**Or pass a mapping function**, for a type you cannot or do not want to annotate:

```csharp fragment
var people = db.Sql("SELECT Id, Name FROM Person").AsEnumerable(r => new Person(r.GetInt32(0), r.GetString(1)));
```

Check these differences when you switch a type to a generated mapper:

- The column naming convention comes from `[MapFromDataRecord(ColumnNamingConvention = ...)]`, not from the `Db`. For Oracle and DB2 set `NamingConvention.UPPERCASE`, for PostgreSQL `NamingConvention.lowercase`; see [Column names](SOURCE_GENERATOR.md#column-names).
- A class gets every property from a column, so every property needs a column in the query. The reflection mapping skipped properties without a column.
- The generator maps the properties the type declares itself: properties inherited from a base class keep their default values. A class with a get-only or computed property does not compile; use a record, or a mapping function.
- Each column is read with the typed getter for the property (`GetInt32`, ...), and the provider converts the value where it can. The reflection mapping converted with `Convert.ChangeType`. A column of another category than the property (text for a number) throws `MappingException` before the first row; a column the getter still cannot read (SqlClient's `GetInt32` on a `bigint`) throws the provider's exception at the row.
- Only the [supported property types](SOURCE_GENERATOR.md#supported-property-types) can be mapped; others are error `ADONET001`.

## Mapping errors: MappingException

The generic read methods and the CRUD helpers check the result's columns against the type before the first row. A missing column, or a column whose type cannot be read into the property, throws `MappingException`, which lists every problem and the command text. See [Checking the result](MAPPING.md#checking-the-result).

- Code that caught `IndexOutOfRangeException` (missing column) or `InvalidCastException` (wrong type) from mapping must catch `MappingException`. It derives from `InvalidOperationException`, so `catch (InvalidOperationException)` still works.
- The error now also comes when the result has no rows.
- In the CRUD helpers, a settable property without a column was left at its default value, and a column of another category (text for a `decimal`) was converted with `Convert.ChangeType`. Both now throw. Make the column types match the properties.
- For SQLite only names are checked: `new Db(..., SqliteFactory.Instance)` now uses `DbConfig.SQLite`. If you pass a `DbConfig` of your own for SQLite, set `CheckColumnTypes = false` on it.
- A hand-written `IMapFromDataRecord<T>` implementation must also implement `Columns`.

## Types from other assemblies

A type from a package or another project cannot be made `partial` here. Read it with a mapping function, as above, or declare a `[MapFromDataRecord]` record of your own with the columns of the query and convert from that.

## Removed members

| 7.x | 8.0 |
|---|---|
| `AsEnumerable()` (rows as `dynamic`) | `AsEnumerable<T>()` with a generated type, or `AsEnumerable(r => ...)` |
| `AsEnumerable<T>(Func<dynamic, T>)` | `AsEnumerable(Func<IDataRecord, T>)` |
| `AsEnumerableAsync()`, `AsEnumerableAsync(CancellationToken)` | `AsEnumerableAsync<T>()` or `AsEnumerableAsync(r => ...)` |
| `AsEnumerableAsync<T>(Func<dynamic, T>)` and its overload with a token | `AsEnumerableAsync(Func<IDataRecord, T>, cancellationToken)` |
| `AsMultiResultSet()` (lists of `dynamic`) | `AsMultiResultSet<T1, T2>()` or `AsMultiResultSet(map1, map2)` |
| `Select<T>(Func<dynamic, T>)`, `Select<T>(Func<IDataRecord, T>)`, LINQ query syntax `from r in db.Sql(...) select ...` | `AsEnumerable(r => ...)` |
| `Logger.Log` | an `ILogger` passed to the `Db` constructor; see [Logging](LOGGING.md) |

An untyped lambda now binds to `Func<IDataRecord, T>`. Code that read columns as properties of a `dynamic` row, `d => d.Name`, does not compile; read the column by name or position instead:

```csharp fragment
// 7.x
var names = db.Sql("SELECT Name FROM Person").AsEnumerable(d => (string)d.Name);

// 8.0
var names = db.Sql("SELECT Name FROM Person").AsEnumerable(r => r.Get<string>("Name"));
```

`r.Get<T>(name)` converts the value to `T` and turns `NULL` into `null`, as the `dynamic` row did.

## One async method per operation

Each pair of async methods, one with and one without a `CancellationToken`, is now one method with `CancellationToken cancellationToken = default` as its last parameter. This applies to:

- `IDb.ConnectAsync` and `Db.ConnectAsync`
- `CommandBuilder.AsNonQueryAsync`, `AsScalarAsync<T>`, `AsEnumerableAsync`, `SingleAsync<T>`
- `InsertAsync`, `UpdateAsync`, `DeleteAsync`, `SelectAllAsync`, `SelectOneAsync`, `CountAsync`
- `BulkCopyAsync`

Calls compile unchanged, but code compiled against 7.x must be recompiled: the old methods are gone from the assembly. A class of your own that implements `IDb` must change `Task ConnectAsync()` to `Task ConnectAsync(CancellationToken cancellationToken = default)`.

## New IDb member: StartRecording

`IDb` has a new member, `CommandRecording StartRecording(RecordingOptions? options = null)`. A class of your own that implements `IDb` must add it. A class that wraps a `Db` forwards the call to it. `CommandRecording` has no public constructor, so another implementation, such as a test double, throws `NotSupportedException`. Code that only uses `IDb` needs no change.

## New IDb members: BeginTransaction and BeginTransactionAsync

`IDb` has two new members, `IDbTransactionScope BeginTransaction(IsolationLevel isolationLevel = IsolationLevel.Unspecified)` and `ValueTask<IDbTransactionScope> BeginTransactionAsync(IsolationLevel isolationLevel = IsolationLevel.Unspecified, CancellationToken cancellationToken = default)`. A class of your own that implements `IDb` must add them; a class that wraps a `Db` forwards the calls to it. Code that only uses `IDb` needs no change.

## New in 8.0

- `IMapFromDataRecord<T>`, implemented by the generator for `partial` `[MapFromDataRecord]` types, with the columns each type reads.
- `MappingException`, thrown before the first row when the result does not match the type.
- `DbConfig.SQLite` and `DbConfig.CheckColumnTypes`.
- `AsMultiResultSetAsync<T1, ...>()`, and `AsMultiResultSet` and `AsMultiResultSetAsync` overloads that take one mapping function per result set.
- `AsScalarAsync()`, the async form of `AsScalar()`.
- `IDb.StartRecording()` and `CommandRecording`, to record the commands a `Db` runs, for approval tests. See [Testing: recording commands](TESTING.md).
- `IDb.BeginTransaction()` and `BeginTransactionAsync()`: every command the `Db` runs is in the transaction, without `InTransaction`. See [Transactions](TRANSACTIONS.md).
- Every read method on `CommandBuilder` has a synchronous form and an async form with the same name plus `Async`.
