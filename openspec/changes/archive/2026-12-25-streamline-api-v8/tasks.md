## 1. Target framework

- [x] 1.1 Remove `netstandard2.1` from `Net.Code.ADONet.csproj`, the `System.ComponentModel.Annotations` reference and
      the `#if` branches for it; set version 8.0.0
- [x] 1.2 Package validation: no baseline for 8.0.0, or 7.2.0 with a reviewed `CompatibilitySuppressions.xml`
- [x] 1.3 Update `openspec/config.yaml` and `AGENTS.md`, which state the target frameworks

## 2. IMapFromDataRecord and generator support

- [x] 2.1 Source generator tests first: a partial record and a partial class get an explicit
      `IMapFromDataRecord<T>` implementation; a nested partial type in a partial container works; a type that already
      declares `static Map(IDataRecord)` compiles; no implementation is emitted without `VirtualStaticsInInterfaces`
- [x] 2.2 Add `IMapFromDataRecord<T>` (`static abstract T Map(IDataRecord record)`) to `Net.Code.ADONet`
- [x] 2.3 Generator: emit the explicit implementation delegating to `<Type>Mapper.To<Type>` (design D4, D5)
- [x] 2.4 Source generator tests first, then implement ADONET002 (Warning): a `[MapFromDataRecord]` type or a
      containing type is not `partial`; add it to `AnalyzerReleases.Unshipped.md`

## 3. Read API

- [x] 3.1 Unit test first: reflection over the public API finds no `dynamic` in any signature and no `Select` on
      `CommandBuilder` (spec row-mapping, "No dynamic read API")
- [x] 3.2 Remove the `dynamic` read members, both `Select` overloads, `Dynamic.cs`, `ToExpando` and the internal
      `dynamic` helpers in `DataTableExtensions`, and `Logger.Log` (obsolete as an error)
- [x] 3.3 Move the reflection body of `AsEnumerable<T>()` and `GetResultSet<T>` to internal methods used by the CRUD
      helpers (design D9); CRUD unit tests stay green
- [x] 3.4 Unit tests first (SQLite), then add `where T : IMapFromDataRecord<T>` to `AsEnumerable<T>`,
      `AsEnumerableAsync<T>`, `Single<T>`, `SingleAsync<T>`, `AsMultiResultSet<T1..T5>`, add
      `AsMultiResultSetAsync<T1..T5>`, map with `T.Map`, remove their trimming/AOT annotations. Source generator test:
      a call with an unannotated type fails with CS0311 (CS0315 for a struct)
- [x] 3.5 Unit tests first (SQLite), then add `AsMultiResultSet` and `AsMultiResultSetAsync` overloads that take one
      `Func<IDataRecord,Tn>` per result set (two to five)
- [x] 3.6 Migrate the unit and integration tests that use removed members or read unannotated types

## 4. Execution methods

- [x] 4.1 Unit test first: no public async method has an overload that differs only by the `CancellationToken`, and
      every async method's last parameter is an optional `CancellationToken`
- [x] 4.2 Merge each token/no-token pair into one method with `cancellationToken = default` on `IDb`, `Db`,
      `CommandBuilder`, the CRUD helpers and `BulkCopyAsync`
- [x] 4.3 Unit test first: every read method on `CommandBuilder` has a sync/async counterpart (spec
      command-execution); add any missing counterpart

## 5. Integration

- [x] 5.1 Integration tests for the generic and mapping-function multi-result overloads on SQL Server, PostgreSQL and
      MySQL
- [x] 5.2 Run all integration tests on SQL Server, SQLite, Oracle, MySQL and PostgreSQL (`start_databases.cmd`)

## 6. Docs

- [x] 6.1 `SOURCE_GENERATOR.md`: `IMapFromDataRecord<T>`, the `partial` requirement, ADONET002
- [x] 6.2 `READING.md`, `QUICKSTART.md`, `README.md`, `index.md`, `MAPPING.md`: the 8.0 API only; generated types
      first, mapping functions for other types
- [x] 6.3 New `docs/MIGRATING_TO_8.md`: each removed or changed member and its replacement, CS0311/CS0315 and its two fixes,
      types from other assemblies, netstandard2.1 consumers; add it to `docs/site.json`
- [x] 6.4 `RELEASE_NOTES.md`: 8.0.0 entry with every break (removed members, constraints, merged token overloads as a
      binary break, net8.0 only) and a link to the migration page
- [x] 6.5 `DocumentationSnippetTests` pass for all changed pages

## 7. Validate and archive

- [x] 7.1 `dotnet build` on `Net.Code.ADONet.sln`
- [x] 7.2 `dotnet test` on `Net.Code.ADONet.Tests.Unit` and `Net.Code.ADONet.SourceGenerators.Tests`
- [x] 7.3 `openspec validate --all`; archive this change in the pull request that completes it
- [ ] 7.4 After 8.0.0 is published: set `PackageValidationBaselineVersion` to 8.0.0
