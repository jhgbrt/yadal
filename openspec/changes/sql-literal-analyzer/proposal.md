## Why

The most common mistakes in a yadal call are visible in the source: a `@param` in the SQL that no `WithParameter`
supplies (or the reverse), and a `SELECT` list that does not return a column the target type maps. Today they surface
at run time, as a provider error or (with `strict-mapping-errors`) a `MappingException`. Most calls pass the SQL as a
string literal, so an analyzer can report them while the code is written, without a database. For an agent this is
the fastest possible loop: the build output names the problem and the line.

## What Changes

Part of 8.0.0, together with `streamline-api-v8` and `strict-mapping-errors`.

New analyzer diagnostics in the package's analyzer assembly (`Net.Code.ADONet.SourceGenerators`), all warnings:

- **ADONET003** A parameter used in the SQL is not supplied in the same fluent call chain.
- **ADONET004** A parameter supplied in the chain is not used in the SQL.
- **ADONET005** A column the target type maps is not in the explicit `SELECT` list.

They fire only when the whole call chain can be analysed: the SQL is a constant string, all parameters are supplied
with constant names or through an object whose properties are known at compile time, and (for ADONET005) the result
is read into a `[MapFromDataRecord]` type. In every other case they stay silent. No false positives is the design
rule; a missed problem is still caught at run time.

## Capabilities

### New Capabilities
- `sql-literal-analysis`: compile-time checks of constant SQL against the parameters and the target type in the same
  call chain.

### Modified Capabilities

None.

## Impact

- **Public API**: none; diagnostics only. Projects that treat warnings as errors may fail to build on upgrade; the
  diagnostics can be suppressed per project or per line. Listed in the 8.0 release notes.
- **Providers**: the analyzer does not know the provider. It recognises `@name` and `:name` parameters and skips
  what is not a parameter on any supported provider: T-SQL `DECLARE @x` variables and `@@` globals, MySQL user
  variables (`SET @x`, `@x :=`), PostgreSQL casts (`::`), and anything inside strings, quoted identifiers and comments.
- **Trimming/AOT**: none (compile time only).
- **Build performance**: the analyzer runs only on invocations of `IDb.Sql`; it supports concurrent execution and
  skips generated code.
- **Docs**: new `ANALYZERS.md` page (all ADONET diagnostics, including ADONET001/002), added to `docs/site.json`;
  release notes.

## Non-goals

- Checking SQL against a database schema (see `openspec/backlog.md`).
- Following a `CommandBuilder` across statements or methods, interpolated or concatenated SQL, stored procedures.
- `WITH` (CTE) queries, `SELECT *`, and select items without a name for ADONET005.
- Code fixes (see `openspec/backlog.md`).
