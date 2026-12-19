## Context

Generated mappers call `record.GetOrdinal(name)` for every property on every row (by design: one type can be read by
queries that return the columns in a different order). A missing column throws the provider's exception from
`GetOrdinal`; a wrong type throws from the typed getter, at the first row. Since 7.2, a `NULL` for a non-nullable
value type throws a `NullReferenceException` that names the column. The reflection mapper used by the CRUD helpers
throws an `InvalidOperationException` for a missing constructor parameter column. `streamline-api-v8` introduces
`IMapFromDataRecord<T>` with `static abstract T Map(IDataRecord)` and makes the generic read methods require it.

## Goals / Non-Goals

**Goals:** one error per result set that lists every problem, before the first row; the same error from generated
and reflection mapping; no per-row cost; no false positives on any supported provider.

**Non-Goals:** see the proposal (extra columns, nullability, hand-written mappers, ordinal caching).

## Decisions

### D1. Metadata on the interface, check in the library
`IMapFromDataRecord<T>` gets `static abstract IReadOnlyList<MappedColumn> Columns { get; }`. The generator emits a
static readonly array. The check is a single internal method in the library that both generated and reflection
mapping use.
*Alternative:* the generator emits a `Validate(IDataRecord)` method per type. Rejected: the compatibility rules would
be duplicated in every generated type and could not change without regenerating; the metadata is also what a later
CRUD-on-generated-metadata change needs (`openspec/backlog.md`).
`MappedColumn` is a `sealed record MappedColumn(string Name, Type Type, bool Nullable)`. `Type` is AOT-safe here
because it is only compared, never reflected over. It has no property name, so a type mismatch is reported as
column, field type and property type (`ColumnTypeMismatch(Column, FieldType, PropertyType)`, a public record exposed
by `MappingException.TypeMismatches`).
The generator emits `Columns` from the same property list, and with the same column names, as the `GetOrdinal` calls
of the mapper. The column name is computed by `ColumnNames.GetColumnName(IPropertySymbol, NamingConvention)` in
`Net.Code.ADONet.SourceGenerators/ColumnNames.cs`, a pure function that analyzers can reuse.

### D2. Check before the first `Read()`
`FieldCount`, `GetName` and `GetFieldType` are available after `ExecuteReader`, before any row, so an empty result is
checked too. If a provider throws from `GetFieldType` before the first row, that column's type counts as unknown and
compatible; the integration tests (task 3.1) confirm the behaviour per provider. A missing result set is not
checked: `AsMultiResultSet<…>()` stops checking and reading once `NextResult()` has returned false (some readers,
such as `DataTableReader`, stay on their last result set), and the check skips a reader with `FieldCount` 0. The
method then returns an empty collection for that type, as before.

### D3. Compatibility by category, not exact type
Exact type checks would fail on Oracle (`decimal` for `NUMBER`) and MySQL (`sbyte`/`bool` for `TINYINT(1)`). The categories in the spec are deliberately permissive: they
follow what providers and `DataRecordGetterExtensions` convert (binary `RAW(16)`/`BINARY(16)` to `Guid`, MySQL
`TINYINT(1)` as `bool`, text to enum by name), and any field type outside the known categories passes. The goal is
no false positives; the integration tests (task 3.1) cover every supported property type on every provider. A
property type outside the categories (for example `object` with the reflection mapping) is compatible too.
The categories do not promise that the typed getter reads the value: strict providers reject a width difference
inside a category regardless of the value (SqlClient's and `DataTableReader`'s `GetInt32` on an `Int64` column throw
`InvalidCastException`), and an `Int64` too large for `int` overflows. Both still fail at the first row with the
provider's exception, as before this change.
*Alternative:* exact checks with a per-provider exception table. Rejected: large, and it breaks whenever a provider
changes its type mapping.

### D3a. No type check for SQLite
SQLite has type affinity, not column types: a `decimal` or `DateTime` is often stored as TEXT, a `DateTime` also as
REAL, and Microsoft.Data.Sqlite's getters convert. Any category rule would raise false errors, so for SQLite the
check reports only missing columns. The switch is a property of the configuration: a new `DbConfig.SQLite` (mapping
like `Default`, type check off), returned by `FromProviderName`/`FromProviderFactory` for `Microsoft.Data.Sqlite` and
`System.Data.SQLite`. A custom `DbConfig` keeps the type check on, unless it sets the public init-only property
`DbConfig.CheckColumnTypes = false` (which `DbConfig.SQLite` sets); without that property a custom configuration for
SQLite could not turn the check off.
Microsoft.Data.Sqlite has no `DbDataSource` of its own: `SqliteFactory.CreateDataSource` returns the default data
source of `System.Data.Common`, whose type name says nothing about the provider. `new Db(dataSource)` therefore
uses the type of the connection it creates when the data source type comes from `System.Data.Common`.
*Alternative:* recognise the SQLite reader by its type name inside the check. Rejected: hidden, and not overridable.

### D4. Name matching follows the mapper
Generated types: the exact name the generated mapper passes to `GetOrdinal`. Providers differ in whether
`GetOrdinal` is case-insensitive; the check matches names case-insensitively, as the `GetOrdinal` of every supported
provider falls back to a case-insensitive match (to be confirmed by the integration tests in task 3.1). Reflection mapping: the same rules as the reflection mapper today (exact,
then case-insensitive, then `FromDb`). Its columns are the constructor parameters (record-like types) or the
properties with a public getter and setter (the ones the CRUD helpers select and the mapper sets), named by the
convention's `ToDb` and `[Column]`. The check runs where the mapper is built, once per reader.
The CRUD helpers select exactly these columns, so a missing column fails in the database before the check can run;
for them the check finds type mismatches.

### D5. Exception type and contents
`MappingException : InvalidOperationException`, so existing `catch (InvalidOperationException)` blocks still catch
it. The command text is included because the author needs it to fix the query; parameter values are not, because
they can be sensitive (7.2 made value logging opt-in for the same reason).

## Providers and frameworks

net8.0 only (from `streamline-api-v8`). SQL Server, PostgreSQL, MySQL, Oracle: names and types before the first
row. SQLite: names only (D3a). Multi-result sets: each result set is checked against its own type before its first row.

## Per-row cost

None. One pass over the reader's columns per result set, one dictionary of column names. The generated `Map` is
unchanged.

## Risks / Trade-offs

- [A provider reports a field type the categories do not cover, e.g. a provider-specific spatial or JSON type] →
  unknown field types are treated as compatible; only known categories can fail.
- [Code catches the provider exceptions from mapping] → the release notes and the migration page say to catch
  `MappingException`.
- [On SQLite a wrong type still fails at the row with the provider's exception] → accepted; it is how SQLite works.
- [Code that builds a `Db` for SQLite with a custom `DbConfig` gets type checks and possibly false errors] → the docs
  say to set `CheckColumnTypes = false` on it, as `DbConfig.SQLite` does.
- [The reflection mapping converted more than the categories allow (`Convert.ChangeType` from text to a number)] →
  accepted: such a column now throws `MappingException`; listed in the release notes and the migration page.

## Open Questions

- Should an opt-in setting also fail on extra columns (for code that wants `SELECT *` forbidden)? Not in this change.
