# Release notes

Net.Code.ADONet follows semantic versioning: a minor or patch version does not break code that compiles against an earlier version with the same major number. Since 7.0, every package is checked against the previous release for binary compatibility.

## 7.1.0

Binary compatible with 7.0.0.

### New

- **Cancellation.** Every async method has an overload with a `CancellationToken`. The methods that return `IAsyncEnumerable<T>` also honour `WithCancellation`.
- **`DbDataSource`.** On .NET 8 and later, `new Db(dataSource)` creates the `Db` from a data source, such as `NpgsqlDataSource`. See [Connections and lifetime](CONNECTIONS.md#from-a-dbdatasource-net-8-and-later).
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
