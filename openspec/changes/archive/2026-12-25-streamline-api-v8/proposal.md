## Why

The read API has too many ways to do the same thing. `CommandBuilder` maps rows through `dynamic`, through a
`Func<dynamic,T>`, through a `Func<IDataRecord,T>`, through reflection (`AsEnumerable<T>()`), through two `Select`
overloads that duplicate `AsEnumerable`, and every async method exists with and without a `CancellationToken`. More
and more of the code that uses yadal is written by an agent from a stated intent; each extra path is a chance for
inconsistent code, and the reflection and `dynamic` paths fail at run time where a compiler error would be cheaper to
fix. A generated mapper is already the fastest, AOT-safe path, but it is the hardest to find: the caller must know
that `[MapFromDataRecord]` on `Product` produces `ProductMapper.ToProduct`.

## What Changes

All in 8.0.0, released together with `strict-mapping-errors`, `sql-literal-analyzer`, `agent-docs` and
`command-recording`. There is no 7.3 release; the migration page and the release notes tell users what changed.

- The source generator makes every `partial` `[MapFromDataRecord]` type implement a new interface
  `IMapFromDataRecord<T>`, with a static abstract `Map(IDataRecord)`. The `<Type>Mapper` class stays.
- **BREAKING** `AsEnumerable<T>()`, `AsEnumerableAsync<T>()`, `Single<T>()`, `SingleAsync<T>()` and
  `AsMultiResultSet<T1..T5>()` require `T : IMapFromDataRecord<T>`. They use the generated mapper, need no reflection
  and lose their trimming/AOT annotations. New: `AsMultiResultSetAsync<T1..T5>()`.
- New overloads of `AsMultiResultSet` and `AsMultiResultSetAsync` that take one mapping function per result set, for
  types that cannot carry the attribute.
- **BREAKING** Remove every `dynamic` read member (`AsEnumerable()`, `AsEnumerable(Func<dynamic,T>)`, the
  `AsEnumerableAsync` equivalents, `AsMultiResultSet()`) and both `Select` overloads (this ends LINQ query syntax over
  a `CommandBuilder`).
- **BREAKING** Remove `Logger.Log`, obsolete (as an error) since 7.0.
- **BREAKING** Drop `netstandard2.1`; the library targets `net8.0` and later.
- **BREAKING** One async method per operation, with `CancellationToken cancellationToken = default`, in place of the
  pair with and without a token. Source compatible; binary breaking.
- Every read operation has a sync and an async form with the same name apart from the `Async` suffix.

Unchanged: `WithParameter`, `WithParameters(object)`, `WithTimeout`, `InTransaction`, scalars, non-queries,
`AsReader`, `StoredProcedure`, `Connect`/`Disconnect`, the CRUD helpers and `BulkCopy`.

## Capabilities

### New Capabilities
- `row-mapping`: how query results become objects: generated mappers through `IMapFromDataRecord<T>`, hand-written
  mapping functions, single rows and multiple result sets.
- `command-execution`: the shape of the execution methods: sync/async pairs and cancellation.
- `package-compatibility`: supported target frameworks and how breaking changes are made and documented.

### Modified Capabilities

None; `openspec/specs/` is empty.

## Impact

- **Public API**: breaks binary and source compatibility; major version 8.0.0. Package validation cannot use 7.x as a
  baseline for this release; the baseline moves to 8.0.0 after release.
- **Providers**: no provider-specific behaviour changes. Mapping is the same code on SQL Server, SQLite, Oracle,
  MySQL and PostgreSQL; the generic reads take column names from the attribute's
  `ColumnNamingConvention`, not from the `Db`'s `DbConfig`, so a type read on Oracle/DB2 or PostgreSQL with
  multi-word property names must set `UPPERCASE` or `lowercase` on its attribute (as generated mappers already did).
- **Trimming/AOT**: improves. The generic read methods become AOT-safe. Reflection remains in
  `WithParameters(object)` and the CRUD helpers, which keep their annotations.
- **Consumers**: projects on .NET Core 3.x, Mono, Xamarin or Unity stay on 7.x. A consumer that reads into a type it
  cannot annotate switches to `AsEnumerable(Func<IDataRecord,T>)`. Code that does not compile after the upgrade is
  fixed with the migration page.
- **Code**: `CommandBuilder.cs`, `IDb.cs`, `Db.cs`, `Dynamic.cs` and the `dynamic` helpers, the CRUD and SqlClient
  extensions (token overloads), `Net.Code.ADONet.csproj`, the source generator (interface implementation, new
  diagnostic), unit, source generator and integration tests.
- **Docs**: `READING.md`, `QUICKSTART.md`, `README.md`, `index.md`, `SOURCE_GENERATOR.md`, `MAPPING.md`, a new
  migration page (added to `docs/site.json`), and the 8.0.0 entry in `RELEASE_NOTES.md`.

## Non-goals

- CRUD helpers driven by generated metadata, and SQL checked against a schema snapshot (see `openspec/backlog.md`).
- Stricter mapping errors (`strict-mapping-errors`), the SQL literal analyzer (`sql-literal-analyzer`).
- Replacing `WithParameters(object)` reflection.
- Changing `StoredProcedure`, `Connect` or `Disconnect`.
- A query builder or any ORM feature.
