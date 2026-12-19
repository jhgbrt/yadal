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
`StartRecording` sets a field on the `Db`; each `CommandBuilder` created by that `Db` gets the active recorder, as it
gets the logger today. Tests that run in parallel each have their own `Db`, so recordings cannot mix.
*Alternative:* an `ActivitySource` with an `ActivityListener` in the test. Rejected for this purpose: listeners are
process-wide, so parallel tests would see each other's commands, and activity tags are strings. An `ActivitySource`
for production tracing is in `openspec/backlog.md`.
*Alternative:* parse the logger output. Rejected: formatted text, no results, values off by default.

### D2. Hook points
`Executor.Prepare`/`AsyncExecutor` start an entry; the execute call completes it with rows affected, scalar value or
exception. Read methods that enumerate the reader count rows and complete the entry when the enumeration ends or is
disposed; a reader returned by `AsReader` is not wrapped, so its rows are unknown. `Do`/`DoAsync` record one batch
entry, or one entry per command when they fall back to single commands. `BulkCopy` records the destination and
column mappings it already builds, and the row count from the item count.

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

## Providers and frameworks

The same on every provider; batches are recorded as batches only where the CRUD helpers use `DbBatch` (not Oracle,
which records one entry per command). `BulkCopy` is SQL Server only. net8.0 only (from `streamline-api-v8`).

## Per-row cost

When not recording: none in the row path, one null check per command. When recording: one counter increment per row
in yadal's read methods.

## Risks / Trade-offs

- [A recording left active in production grows without bound] → documented as a test tool; `StartRecording` is
  explicit and disposable. No limit in this change.
- [Provider-generated values (identity keys, timestamps) make recordings unstable] → rows read are counted, not
  recorded; a generated value returned as a scalar, and non-deterministic parameter values, are handled with the
  replace option.
- [Recorded values include secrets] → only in the test process, and the replace or values-off option covers it.

## Open Questions

None.
