## Why

When a query and the type it is read into do not match, the error is the provider's: an `IndexOutOfRangeException`
from `GetOrdinal` for a missing column, or an `InvalidCastException` from a typed getter. Neither names the type, the
property or the SQL, and only the first problem surfaces; the author fixes one column, runs again and meets the next.
Agents write most of these queries now, and they fix a precise error in one step. A mismatch should be reported
once, completely, before the first row is read.

## What Changes

Part of 8.0.0, together with `streamline-api-v8`, which this change builds on.

- **BREAKING** `IMapFromDataRecord<T>` (introduced by `streamline-api-v8`) gets a second static abstract member,
  `Columns`: the columns the type reads, with the column name after the naming convention, the CLR type and whether
  `NULL` is allowed. The source generator emits it. Breaking only relative to the unreleased interface; nothing
  shipped has it.
- Before the first row, the generic read methods (`AsEnumerable<T>`, `Single<T>`, `AsMultiResultSet<…>` and their
  async forms) compare `T.Columns` with the reader's schema and throw a new `MappingException` that lists every
  missing column and every incompatible column type, and includes the type name and the command text.
- The reflection mapping used by the CRUD helpers runs the same check and throws the same exception.
- Columns in the result that the type does not read stay allowed (`SELECT *` keeps working); when the check fails,
  the message lists them, because they often reveal a typo (`Nme` for `Name`).

## Capabilities

### New Capabilities
- `mapping-validation`: checking a result's schema against the target type before reading, and the error reported.

### Modified Capabilities

None in `openspec/specs/`. `streamline-api-v8` defines `IMapFromDataRecord<T>` in its `row-mapping` delta; this change
adds the `Columns` member in its own capability.

## Impact

- **Public API**: new `MappingException` (derives from `InvalidOperationException`), `ColumnTypeMismatch`,
  `MappedColumn`, `DbConfig.SQLite` and `DbConfig.CheckColumnTypes`; new interface member. Breaking relative to 7.x only through `streamline-api-v8`; shipped in 8.0.0.
- **Behaviour**: a mismatch that threw a provider exception on the first row now throws `MappingException`,
  also when the result has no rows. Code that caught `IndexOutOfRangeException` or `InvalidCastException` from
  mapping must catch `MappingException`. Listed in the 8.0 release notes and the migration page.
- **Providers**: type compatibility is checked by category (numeric, text, date/time, boolean, binary, GUID), so
  provider differences inside a category (Oracle `decimal` for `NUMBER`, MySQL `sbyte` for `TINYINT`) do not fail.
  SQLite is dynamically typed: a new `DbConfig.SQLite` (chosen automatically for the SQLite providers) checks only
  for missing columns.
- **Trimming/AOT**: the check uses only `IDataRecord.GetName`/`GetFieldType` and the generated metadata; AOT-safe.
- **Per-row cost**: none; the check runs once per result set.
- **Docs**: `MAPPING.md` (errors), `SOURCE_GENERATOR.md` (`Columns`), release notes, migration page.

## Non-goals

- Failing on extra columns in the result (they are listed in the error, not an error themselves).
- Checking nullability against the schema (`GetSchemaTable` is not reliable across providers); a `NULL` for a
  non-nullable value type keeps throwing the per-row error introduced in 7.2.
- Validating hand-written mapping functions (`AsEnumerable(Func<IDataRecord,T>)`): their columns are unknown.
- Caching column ordinals per reader (see `openspec/backlog.md`).
