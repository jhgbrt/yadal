## Context

All commands go through a few places: `CommandBuilder.Executor` and `AsyncExecutor` (reader, scalar, non-query), the
CRUD helpers' `Do`/`DoAsync` (batches through `DbBatch`, or one command per item), and the SQL Server `BulkCopy`
extensions. Each already calls `Logger.LogCommand` before execution. The logger writes Trace text, logs values only
when `Db.LogParameterValues` is set, and does not see results. A `Db` wraps one connection and is not thread-safe.

## Goals / Non-Goals

**Goals:** a per-`Db`, in-memory recording that captures what ran and what it did, with a deterministic text form
for approval tests; zero cost when not recording.

**Non-Goals:** see the proposal.

## Decisions

### D1. Per-`Db` recording, not a global listener
`StartRecording` sets a field on the `Db`. Each `CommandBuilder` created by that `Db` knows its `Db` (an internal
`Owner`) and reads the active recording when the command executes, not when the builder is created: a builder created
before `StartRecording` and executed during the recording is recorded, as the spec says "every command the `Db`
executes". A `CommandBuilder` created with its public constructor has no owner and is never recorded. Tests that run
in parallel each have their own `Db`, so recordings cannot mix.
*Alternative:* an `ActivitySource` with an `ActivityListener` in the test. Rejected for this purpose: listeners are
process-wide, so parallel tests would see each other's commands, and activity tags are strings. An `ActivitySource`
for production tracing is in `openspec/backlog.md`.
*Alternative:* parse the logger output. Rejected: formatted text, no results, values off by default.

### D2. Hook points
Each execute method of `CommandBuilder` starts the entry, because it knows the kind (reader, scalar, non-query);
`Executor.Prepare` does not. The executor's `NonQuery` and `Scalar` complete it; for a reader, the read method
completes it. Failures are recorded with an exception filter (`catch (Exception e) when (entry.RecordFailure(e))`,
which returns false): the exception is never caught or rethrown, so the caller sees it unchanged, and the filter
costs nothing when no exception occurs.
Read methods: when the entry is null, the code is the code without recording. When recording, `AsEnumerable`,
`AsEnumerableAsync` and the reflection reads used by the CRUD helpers go through one counting iterator, which
completes the entry when the enumeration ends or is disposed (rows read so far), after closing the reader. An
exception while checking the columns, reading or mapping completes the entry as failed; this includes the
`MappingException` of the column check before the first row (strict-mapping-errors). `AsMultiResultSet` records the
count of each list it returns. A reader returned by `AsReader` is not wrapped: the entry completes when it is
returned, with rows unknown.
`Db.ExecuteForEach` records one entry per `DbBatch` it sends (up to `DefaultBatchSize`, 100, commands), with the
parameter sets read from the batch commands, so the lazy parameter sets are enumerated once. Its single-command
fallback goes through `CommandBuilder`, so it records one entry per command. `BulkCopy` records the destination
table and the destination columns of the column mappings it already builds, and the row count from
`SqlBulkCopy.RowsCopied`, so the items are not enumerated twice. Only a `Db` records bulk copies: `BulkCopy` extends
`IDb`, and other implementations have no recording field.
*Alternative:* one batch entry per CRUD helper call. Rejected: each `DbBatch` is a round trip with its own rows
affected and its own failure.
*Alternative:* a counting `DbDataReader` wrapper. Rejected: it changes the reader type a mapping function sees.

### D3. Values on by default, unlike logging
Logging goes to production sinks, so values are opt-in there (7.2). A recording stays in the test process unless
the test writes it out, and an approval test needs values to be meaningful. `RecordingOptions` can turn values off
or replace them; one replace function covers parameter values and scalar results (a generated key returned by
`SCOPE_IDENTITY()` or `RETURNING` is a scalar result). The replaced text affects only `ToText()`, not `Commands`.

### D4. Text format owned by the library
The format is specified (spec "Stable text format") and covered by tests, so recordings checked into a repository stay
valid across patch and minor releases. A format change is a breaking change for those files and needs a major
version.

### D5. `IDb` member
`StartRecording` is a member of `IDb`, so code written against the interface can record. It is a break for other
implementations of `IDb`, acceptable because 8.0.0 is a major release.
*Alternative:* an extension method that requires `Db`. Rejected: tests and helpers often take `IDb`.

### D6. Parameter values and output parameters
Parameters are copied when the entry starts, because the single-command fallback of the CRUD helpers reuses one
command and changes its values. An Output, InputOutput or ReturnValue parameter is read again when the entry
completes with a result (rows affected, scalar value or rows read), so the recording shows what the database
returned in it; providers set output parameters when the reader is closed, so read methods complete the entry after
closing it. For `AsReader` (outcome unknown) and a failed command, the value stays the value at the start.
*Alternative:* record values as sent only. Rejected: for a stored procedure the output value is part of what it did.

### D7. Parameter names and types
The name is recorded as given to the command: `WithParameter("createdAt", …)` records `createdAt`,
`WithParameter("@createdAt", …)` records `@createdAt`. The replace function gets the same name. The CRUD helpers
use the property name without prefix. The `DbType` is what the provider reports: Microsoft.Data.Sqlite reports
`String` for a parameter without an explicit type, whatever its value. Tests that need a stable type across
providers pass it with `WithParameter(name, value, dbType)`.
*Alternative:* strip a prefix. Rejected: the recording would not show what the command had, and the rule for which
characters are prefixes differs per provider.

### D8. Scalar value
The scalar entry holds the value as the provider returned it, before `AsScalar<T>` converts it: a recording shows
what the database returned (`long` for `COUNT(*)` on SQLite), and the value is the same whichever `T` the caller
asked for.

### D9. Bulk copy header
Every header has a command type. A bulk copy entry has `CommandType.TableDirect` and the destination table as
command text, which is what `TableDirect` means in ADO.NET; the text header shows it, as for other kinds
(`#1 bulk-copy TableDirect: rows copied 1000`).

## Providers and frameworks

The same on every provider; batches are recorded as batches only where the CRUD helpers use `DbBatch` (not Oracle,
which records one entry per command, and not SQLite: Microsoft.Data.Sqlite has no `DbBatch`). `BulkCopy` is SQL Server only. net8.0 only (from `streamline-api-v8`).

## Per-row cost

When not recording: none in the row path; per command, a null check on the builder's owner and on its recording. When
recording: one counter increment and two method calls per row in yadal's read methods.

## Risks / Trade-offs

- [A recording left active in production grows without bound] → documented as a test tool; `StartRecording` is
  explicit and disposable. No limit in this change.
- [Provider-generated values (identity keys, timestamps) make recordings unstable] → rows read are counted, not
  recorded; a generated value returned as a scalar, and non-deterministic parameter values, are handled with the
  replace option.
- [Recorded values include secrets] → only in the test process, and the replace or values-off option covers it.

## Open Questions

Decided at review (2026-12-19):
- `CommandRecording` gets no public constructor in 8.0: tests compare `ToText()`. Adding one later is not breaking;
  removing one would be.
- Two null checks per command when not recording are accepted: they cost far less than the database round trip, and
  merging them would add code for no measurable gain.
