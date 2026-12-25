# Release notes

Net.Code.ADONet follows semantic versioning: a minor or patch version does not break code that compiles against an earlier version with the same major number. Since 7.0, every package is checked against the previous release for binary compatibility; a major version, such as 8.0, breaks compatibility on purpose.

The playground includes an opt-in browser storage experiment that saves SQLite snapshots locally and supports database export and import. It is separate from the examples' in-memory databases.

The playground can also open a selected SQLite file as a temporary local copy at `/finance.db` for snippets. The copy is discarded on reload and does not change the original.

## 8.0.0-preview.2

Released 2026-12-26.

A preview, to try the migration before the final release. New since 8.0.0-preview.1: the library targets .NET 10 instead of .NET 8 and depends on SqlClient 8.

Breaking: source and binary. [Migrating to 8.0](MIGRATING_TO_8.md) gives what to write instead of each removed or changed member.

### Breaking

- **.NET 10 and later only.** The `net8.0` and `netstandard2.1` targets are removed, and with them the dependency on `System.ComponentModel.Annotations`. 8.0.0-preview.1 still targeted `net8.0`; .NET 8 and 9 are out of support, and SqlClient 8 does not run on them. Projects on .NET Core 3.x, Mono, Xamarin or Unity stay on 7.x.
- **Dependencies:** `Microsoft.Data.SqlClient` 8, `Microsoft.Extensions.Logging.Abstractions` 11, and `Microsoft.Bcl.Cryptography` and `System.Security.Cryptography.Pkcs` 11, which replace vulnerable versions. SqlClient 8 changes connection defaults for SQL Server; see [Migrating to 8.0](MIGRATING_TO_8.md#microsoftdatasqlclient-8).
- **The generic read methods need a generated mapper.** `AsEnumerable<T>()`, `AsEnumerableAsync<T>()`, `Single<T>()`, `SingleAsync<T>()` and `AsMultiResultSet<T1, ...>()` (two to five types) require `T : IMapFromDataRecord<T>`, which the source generator implements for `partial` types marked `[MapFromDataRecord]`. A call with another type fails with CS0311 (CS0315 for a struct). They no longer use reflection, and no longer carry `[RequiresUnreferencedCode]` and `[RequiresDynamicCode]`. Their column names come from the attribute's `ColumnNamingConvention`, not from the `Db`'s `DbConfig`: on Oracle, DB2 and PostgreSQL, a type with multi-word property names needs `NamingConvention.UPPERCASE` or `lowercase` on its attribute (see [Migrating to 8.0](MIGRATING_TO_8.md)).
- **The `dynamic` read API is removed:** `AsEnumerable()`, `AsEnumerable<T>(Func<dynamic, T>)`, `AsEnumerableAsync()`, `AsEnumerableAsync<T>(Func<dynamic, T>)` (with and without a token) and `AsMultiResultSet()`. An untyped lambda now binds to `AsEnumerable(Func<IDataRecord, T>)`.
- **Both `Select` overloads on `CommandBuilder` are removed**, and with them LINQ query syntax over a command. Use `AsEnumerable(Func<IDataRecord, T>)`.
- **`Logger.Log` is removed.** It was obsolete, as an error, since 7.0.
- **Mapping errors are reported before the first row, all at once.** The generic read methods and the CRUD helpers compare the result's columns with the type before the first row, also when there are no rows, and throw `MappingException` (an `InvalidOperationException`) when a mapped column is missing or its type cannot be read into the property. The message lists every problem, the result's columns that the type does not map, and the command text, without parameter values. Until now the provider threw `IndexOutOfRangeException` or `InvalidCastException` at the first row; code that catches those must catch `MappingException`. Types are compared by category, so provider differences such as Oracle's `decimal` for `NUMBER` pass. For SQLite only names are checked. See [Checking the result](MAPPING.md#checking-the-result).
- **The CRUD helpers report mismatches too.** A settable property without a column kept its default value, and a column of another category than its property (text for a `decimal`) was converted with `Convert.ChangeType`; both now throw `MappingException`. A missing column for a constructor parameter throws `MappingException` instead of the `InvalidOperationException` of 7.2.
- **One async method per operation.** Each pair of async methods with and without a `CancellationToken` is now one method with `CancellationToken cancellationToken = default`: `IDb.ConnectAsync`, `Db.ConnectAsync`, `CommandBuilder.AsNonQueryAsync`, `AsScalarAsync<T>`, `AsEnumerableAsync`, `SingleAsync<T>`, the async CRUD helpers and `BulkCopyAsync`. Calls compile unchanged, but this is a binary break: recompile code built against 7.x. A class that implements `IDb` must change its `ConnectAsync` signature.
- **`IDb.StartRecording` is a new interface member.** A class of your own that implements `IDb` must implement it (see below).
- **`IDb.BeginTransaction` and `IDb.BeginTransactionAsync` are new interface members.** A class of your own that implements `IDb` must implement them (see below).

### New

- **`IMapFromDataRecord<T>`**, with `static abstract T Map(IDataRecord record)` and `static abstract IReadOnlyList<MappedColumn> Columns`, the columns `Map` reads. The generator implements it explicitly, delegating to `<Type>Mapper.To<Type>`, which is still generated.
- **`MappingException`**, with `TargetType`, `MissingColumns`, `TypeMismatches` (`ColumnTypeMismatch`), `UnmappedColumns` and `CommandText`.
- **`DbConfig.SQLite`**, chosen for Microsoft.Data.Sqlite and System.Data.SQLite (until now they got `DbConfig.Default`, with the same naming). It turns the column type check off, through the new `DbConfig.CheckColumnTypes`.
- `new Db(dataSource)` recognises the provider by its connection type when the data source is the one `DbProviderFactory.CreateDataSource` provides by default (Microsoft.Data.Sqlite has no data source of its own).
- **`AsMultiResultSetAsync<T1, ...>()`**, and `AsMultiResultSet` and `AsMultiResultSetAsync` overloads that take one `Func<IDataRecord, T>` per result set (two to five), for types without a generated mapper.
- **`AsScalarAsync()`**, the async form of `AsScalar()`. Every read method on `CommandBuilder` now has a sync and an async form.
- **Command recording for tests.** `IDb.StartRecording(RecordingOptions? options = null)` returns a `CommandRecording`: until it is disposed, every command the `Db` runs is recorded with its type, text, parameters and outcome (rows affected, rows read, scalar value, or the exception type). CRUD batches are one entry per `DbBatch`; `BulkCopy` is one entry with the table, the columns and the rows copied. `ToText()` writes the recording in a stable text format for approval tests, with options to replace or leave out values. New types: `CommandRecording`, `RecordedCommand`, `RecordedParameter`, `RecordedCommandKind`, `RecordingOptions`. Without an active recording, nothing changes. See [Testing: recording commands](TESTING.md).
- **Transactions on the `Db`.** `db.BeginTransaction()` and `await db.BeginTransactionAsync()` (with an optional isolation level) open the connection if needed, begin a transaction and return an `IDbTransactionScope`, with `Commit`, `Rollback` and their async forms, and the provider's transaction as `Transaction`. Until it is committed, rolled back or disposed through the scope, every command the `Db` runs is in it: `Sql`, `StoredProcedure`, `Execute`, the CRUD helpers and `BulkCopy`, also a command built before the transaction began. On SQL Server and MySQL, which reject a command without the connection's transaction, a unit of work no longer passes the transaction to every call. Beginning a second one while it is active, or running a command with `InTransaction` on another transaction, throws `InvalidOperationException`. A transaction started on `db.Connection` works as before. See [Transactions](TRANSACTIONS.md).
- **Warning `ADONET002`**: a `[MapFromDataRecord]` type, or a type that contains it, is not `partial`, so it does not implement `IMapFromDataRecord<T>`.
- The generator supports `[MapFromDataRecord]` types nested in other (`partial`) types.
- **SQL checks at compile time.** An analyzer checks constant SQL passed to `db.Sql(...)` against the rest of the call chain: warning `ADONET003` for a parameter the SQL uses but the chain does not supply, `ADONET004` for a supplied parameter the SQL does not use, and `ADONET005` for a column a `[MapFromDataRecord]` type maps but the `SELECT` list does not return. It stays silent when it cannot see the whole call. A project that treats warnings as errors can fail to build on upgrade; suppress a rule with `#pragma warning disable`, `<NoWarn>` or `dotnet_diagnostic.ADONET004.severity = none` in `.editorconfig`. See [Analyzer warnings](ANALYZERS.md).
- **A playground on the documentation site.** The [playground](https://jhgbrt.github.io/yadal/playground/) compiles C# in the browser, with the source generator and the analyzer warnings, and runs it against an in-memory SQLite database. Its samples are the runnable examples of these pages, and each of them has a "Try it" link.
- **A guide for coding agents.** [For agents](FOR_AGENTS.md) gives the call for each task, the rules, and the fix for each diagnostic and exception. The package contains it as `AGENTS.md`. The site publishes `llms.txt` (an index of the pages), `llms-full.txt` (every page in one file) and the Markdown of each page. For Claude Code, the repository is a plugin marketplace: `/plugin marketplace add co-creative/netdata`, then `/plugin install yadal@yadal`, installs the guide as the skill `yadal`.

### Changed

- **The repository moved and was renamed.** `jhgbrt/yadal` is now [co-creative/netdata](https://github.com/co-creative/netdata), one of the co-creative .NET libraries. GitHub redirects the old repository address. The package ID `Net.Code.ADONet`, the namespaces and the Claude Code plugin and skill `yadal` do not change; add the plugin marketplace as `co-creative/netdata`.
- **The documentation site moved** to [co-creative.github.io/netdata](https://co-creative.github.io/netdata/), the playground with it. The package's project, repository and release-notes links point there.
- **The site links to the other co-creative libraries**: the header leads to all co-creative projects, and the footer lists the libraries.

### Fixed

- The generator failed (warning CS8785) and wrote no mapper for a positional record with one property, such as `partial record Tag(int Id)`. It now writes one, so such a type can be read with `AsEnumerable<T>()`.

### Unchanged

`WithParameter`, `WithParameters(object)`, `WithTimeout`, `InTransaction`, scalars, non-queries, `AsReader`, `StoredProcedure`, `Connect`/`Disconnect`, the CRUD helpers (still reflection-based) and `BulkCopy`.

## 7.2.0

Binary compatible with 7.1.0. Fixes from a review of 7.1; some change behaviour, so read the **Changed** list before you upgrade.

### New

- **Transactions in the CRUD helpers.** `Insert`, `Update`, `Delete`, `SelectOne`, `SelectAll`, `Count` and their async forms have an overload that takes a `DbTransaction`. SQL Server requires the transaction on every command while one is active, so until now the helpers could not be used in a SQL Server transaction except through `TransactionScope`. Batches run in the transaction too. See [Transactions](TRANSACTIONS.md).
- **`Db.LogParameterValues`**, to log parameter values; see below.

### Changed

- **`NULL` for a non-nullable value type throws everywhere**, with a `NullReferenceException` that names the column. Until now a record (constructor) silently got the default value, `0` or `false`; a class (setter) threw with the message "Value is DbNull"; a generated mapper threw the provider's exception. If you relied on the default, make the property nullable, or use `COALESCE` in the query. See [Values](MAPPING.md#values).
- **A run of capitals is one word** in the naming conventions: `OrderID` maps to `ORDER_ID` for Oracle and DB2, and to `order_id` for PostgreSQL, also in generated mappers with `NamingConvention.UPPERCASE` or `lowercase`. It was `ORDER_I_D`. Columns named the old way are still found when reading, through `FromDb`. The CRUD helpers write the new names.
- **`MappingConvention.FromDb` is used:** a column that matches no property through `ToDb` is matched by its .NET name.
- **Parameter values are not logged by default**, because they can be passwords or personal data. Set `Db.LogParameterValues` to log them. See [Logging](LOGGING.md#parameter-values).
- A missing column for a record's constructor parameter throws an `InvalidOperationException` that names the column, instead of the provider's exception.
- The caches kept per mapping convention hold at most 32 conventions. A convention built from new lambdas for every `Db` no longer makes them grow without limit.

### Fixed

- `BulkCopyAsync` did not pass its cancellation token when it opened the connection.

## 7.1.0

Binary compatible with 7.0.0.

### New

- **Cancellation.** Every async method has an overload with a `CancellationToken`. The methods that return `IAsyncEnumerable<T>` also honour `WithCancellation`.
- **`DbDataSource`.** On .NET 8 and later, `new Db(dataSource)` creates the `Db` from a data source, such as `NpgsqlDataSource`. See [Connections and lifetime](CONNECTIONS.md#from-a-dbdatasource).
- `AsReaderAsync()`, returning a `DbDataReader`, and `AsEnumerableAsync(Func<IDataRecord, T>)`.
- `WithParameter(name, value, DbType, size)` for parameters with an explicit type.
- **Batching.** `Insert`, `Update` and `Delete` use `DbBatch` when the provider supports it (SqlClient, Npgsql): one round trip per 100 rows. Only with the built-in Default, PostgreSQL and DB2 configurations; Oracle, or a custom `DbConfig` with a command hook, still runs row by row. See [Batching](CRUD.md#batching).
- `BulkCopy` and `BulkCopyAsync` overloads that take a `SqlTransaction`.
- **Trimming and AOT annotations.** The reflection-based mapping and the `dynamic` APIs are marked `[RequiresUnreferencedCode]` and `[RequiresDynamicCode]`; generated mappers are AOT-safe. See [Generated mappers and AOT](SOURCE_GENERATOR.md#trimming-and-native-aot).

### Changed

- Commands open the connection when they run, no longer when they are created, and asynchronously for async methods.
- Column to property mapping falls back to a case-insensitive match when there is no exact match, like constructor mapping and generated mappers.
- `BulkCopy` uses the `Db`'s own connection instead of opening a second one. If a transaction is active on that connection, pass it to `BulkCopy`.
- Async commands log their parameters at `Trace` level, like synchronous commands.
- With batching, Npgsql runs each batch in an implicit transaction: a failing row rolls back the other rows of the same batch.
- The dependencies on `System.Linq.Async`, `Microsoft.CSharp` and `Microsoft.Bcl.AsyncInterfaces` are gone. `System.Linq.Async` conflicts with the async LINQ operators built into .NET 10. If your code used `ToListAsync()` and the like through this package, use .NET 10 or reference `System.Linq.AsyncEnumerable`.

### Fixed

- `BulkCopy` failed with "Login failed" after the `Db`'s connection had been opened. SqlClient removes the password from `ConnectionString` unless `Persist Security Info=true`.
- `WithTimeout` rounded sub-second timeouts down to 0, which means no timeout.
- `WithParameters` threw `KeyNotFoundException` for types with an indexer or with a property without a public getter. The same applied to the CRUD helpers and table-valued parameters.
- `Insert` bound the database-generated key as an extra parameter, which Oracle rejects with `BindByName`. `Delete` bound every property instead of only the key.

## 7.0.0

### Breaking

- Depends on Microsoft.Data.SqlClient 7. Entra ID (Azure AD) authentication now needs a reference to `Microsoft.Data.SqlClient.Extensions.Azure` in your application.

### New

- A `net8.0` target, next to `netstandard2.1`.
- `DateOnly` and `TimeOnly` support, including Npgsql 10, which returns `DateOnly` and `TimeOnly` for `date` and `time` columns.
- `IDataRecord` extensions: `GetDateOnly`, `GetTimeOnly`, `GetTimeSpan`, `GetDateTimeOffset`, `GetByteArray` and `GetEnum`.
- Source generator: `DateOnly`, `TimeOnly`, `TimeSpan`, `DateTimeOffset`, `byte[]` and enum properties, and error `ADONET001` for unsupported property types.

### Fixed

- Mapping a type with a public property with a non-public setter or getter threw `NullReferenceException`.
- Generated mappers cached column ordinals across queries, and did not map `DBNull` to `null` for nullable reference types.
- Record constructor mapping conversions, enum conversion, `SelectOne` key handling, `WithParameters` with runtime types, chunked `GetBytes` and `GetChars`, and thread safety of the query cache.
- Patched vulnerable transitive dependencies (`System.Security.Cryptography.Pkcs`, `Microsoft.Bcl.Memory`).

## Earlier versions

See the [commit history](https://github.com/jhgbrt/yadal/commits/master) and the [package versions](https://www.nuget.org/packages/Net.Code.ADONet#versions-body-tab) on NuGet.
