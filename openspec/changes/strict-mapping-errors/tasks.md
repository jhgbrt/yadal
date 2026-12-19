## 1. Metadata

- [ ] 1.1 Source generator tests first: `Columns` for a record, a class, `[Column]` renames, each naming convention,
      nullable value and reference types, enums
- [ ] 1.2 Add `MappedColumn` and `static abstract IReadOnlyList<MappedColumn> Columns` to `IMapFromDataRecord<T>`
- [ ] 1.3 Generator: emit `Columns` as a static readonly array in the explicit interface implementation

## 2. Check and exception

- [ ] 2.1 Unit tests first for the compatibility rules (every category, the cross-category conversions in the spec,
      binary to `Guid`, boolean to numeric, unknown field types compatible)
- [ ] 2.2 Add `MappingException` (type, missing columns, mismatches, command text; message format in the spec)
- [ ] 2.3 Unit tests first, with SQLite for names and a `DataTableReader` for typed columns: missing column with an
      empty result, extra column allowed, several problems (missing and mismatched) in one exception, message
      lists the unmapped result columns, contains the SQL and no parameter values
- [ ] 2.4 Implement the check and call it from `AsEnumerable<T>`, `Single<T>`, `AsMultiResultSet<…>` and their async
      forms, before the first row of each result set (D2)
- [ ] 2.5 Unit tests first, then add `DbConfig.SQLite` (type check off) and return it from `FromProviderName` and
      `FromProviderFactory` for `Microsoft.Data.Sqlite` and `System.Data.SQLite` (D3a), which `Db(dataSource)` also
      uses; SQLite decimal-as-TEXT reads
- [ ] 2.6 Unit tests first, then use the same check in the reflection mapper behind the CRUD helpers (columns from
      properties or constructor parameters and the mapping convention)

## 3. Providers

- [ ] 3.1 Integration tests on SQL Server, SQLite, Oracle, MySQL and PostgreSQL: a correct query passes for every
      supported property type; a missing column fails, and (except on SQLite) a text-into-`decimal` column fails with `MappingException`; an
      empty result is checked; `GetFieldType` before the first row works (D2); on SQLite only names are checked

## 4. Docs

- [ ] 4.1 `MAPPING.md`: what is checked, the categories, `MappingException`; `SOURCE_GENERATOR.md`: `Columns`
- [ ] 4.2 `RELEASE_NOTES.md` (8.0.0) and `MIGRATING_TO_8.md`: `MappingException` replaces the provider exceptions
- [ ] 4.3 `DocumentationSnippetTests` pass

## 5. Validate and archive

- [ ] 5.1 `dotnet build` on `Net.Code.ADONet.sln`
- [ ] 5.2 `dotnet test` on `Net.Code.ADONet.Tests.Unit` and `Net.Code.ADONet.SourceGenerators.Tests`
- [ ] 5.3 `openspec validate --all`; archive this change in the pull request that completes it
