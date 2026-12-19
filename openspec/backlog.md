# Backlog

Ideas that were discussed and deliberately deferred. Each one becomes an OpenSpec change in `openspec/changes/` when
it is picked up. Remove an entry when its change is created.

## Deferred from the 8.0 planning (2026-12-19)

8.0.0 ships `streamline-api-v8`, `strict-mapping-errors`, `sql-literal-analyzer`, `agent-docs` and
`command-recording` in one release. These came up in the same discussion and wait until after 8.0.

- **Schema snapshot and SQL checked against it.** A command-line tool pulls the database schema into a checked-in
  file (`schema.json`); the analyzer checks constant SQL against it (tables, columns, types, nullability), and could
  derive parameter and result types. Start with one provider (SQL Server or PostgreSQL) and ask the database to
  describe the query (`sp_describe_first_result_set`, PostgreSQL `PREPARE`) instead of parsing SQL. A `check`
  command could run every query against a disposable database and report plans (full scans). Build the CLI with
  System.CommandLine.
- **CRUD helpers on generated metadata.** Generate table, key and column metadata for `[MapFromDataRecord]` types
  (building on `IMapFromDataRecord<T>.Columns` from `strict-mapping-errors`) so that `Insert`, `Update`, `Delete`,
  `SelectOne`, `SelectAll` and `Count` stop using reflection and become AOT-safe.
- **Ordinal caching per reader.** The generated mapper looks up ordinals by name on every row. Add a `static virtual`
  member to `IMapFromDataRecord<T>` (non-breaking, with a default) that maps with ordinals resolved once per result
  set.
- **ActivitySource / OpenTelemetry.** Trace commands through an `ActivitySource` with the OpenTelemetry database
  semantic conventions, for production use (`command-recording` covers tests).
- **Code fixes for the ADONET diagnostics.** For example add `[MapFromDataRecord]` and `partial`, add a missing
  `WithParameter`, remove an unused one.
- **Opt-in failure on extra columns** in the `strict-mapping-errors` check, for code that wants to forbid
  `SELECT *`.
- **Agent rule files for other tools** (Copilot instructions, Cursor rules) generated from `docs/FOR_AGENTS.md`, if
  `llms.txt` turns out not to be enough.

## Open questions

- Should 8.0.0 go through a public preview on nuget.org, or only local and CI builds before release?
  (`streamline-api-v8` design)

## Found while implementing 8.0 (2026-12-19)

- **Generator limits that 8.0 makes visible.** `[MapFromDataRecord]` types must be `public`; inherited properties are
  not mapped; a get-only or computed property makes the generated code fail with CS0200; a non-positional record with
  init-only properties gets no mapper. Under 7.x such types were read through reflection.
- **Microsoft.Data.Sqlite in the integration tests.** The `MSSqLite` test class uses `SqLiteDb`, so only
  System.Data.SQLite is covered.
- **`[Column]` with other attributes.** The generator honours `[Column]` only when it is the property's only
  attribute.
- **Playground in the browser.** A Blazor WebAssembly page on the docs site where the reader edits C#, Roslyn
  compiles it in the browser with the yadal generator and analyzers (so ADONET diagnostics show while typing), and it
  runs against an in-memory SQLite database (Microsoft.Data.Sqlite on WebAssembly) with the console output and the
  command recording shown. Each docs example gets a "Try it" link. Start with a spike: SQLite + Roslyn + generator in
  one Blazor WebAssembly app, compiling and running one docs example. Costs: 10–20 MB first load (cached), the
  `wasm-tools` workload in `pages.yml`. A SQL-only variant (fixed C#, editable SQL) was considered and rejected: it
  shows too little of the library.
