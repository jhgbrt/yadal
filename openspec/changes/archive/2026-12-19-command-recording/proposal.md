## Why

When an agent changes data access code, the human has to check what it does against the database. Reading the C# and
imagining the SQL is slow and unreliable. What the human wants to review is what actually ran: each command, its
parameters, and how many rows it touched. A recording of that, written as stable text, turns into an approval test:
the diff of the recording in a pull request shows the effect of the change in a few lines. Today the only hook is
the logger, which writes formatted Trace messages, leaves out values by default and knows nothing about rows.

## What Changes

Part of 8.0.0, together with the other 8.0 changes.

- New `IDb.StartRecording()` returns a `CommandRecording`. Until it is disposed, every command the `Db` executes is
  recorded: command type, text, parameters (name, `DbType`, direction, value), what ran (reader, scalar, non-query,
  batch, bulk copy), rows affected or rows read, and the exception type if it failed.
- `CommandRecording.Commands` gives the entries as objects; `CommandRecording.ToText()` gives a stable, documented
  text format for approval and snapshot tests, with options to leave out or replace values (for generated keys or
  timestamps).
- Each `DbBatch` the CRUD helpers send is recorded as one entry with all its parameter sets; `BulkCopy` as one entry with the table, the
  columns and the row count, without values.

## Capabilities

### New Capabilities
- `command-recording`: recording the commands a `Db` executes, and the text format of a recording.

### Modified Capabilities

None.

## Impact

- **Public API**: new member on `IDb` (breaking for other implementations of `IDb`, acceptable in 8.0.0); new types
  `CommandRecording`, `RecordedCommand`, `RecordedParameter`, `RecordingOptions`.
- **Behaviour and cost**: none unless a recording is active; two null checks per command otherwise. While active,
  memory grows with every command; the docs say it is meant for tests.
- **Providers**: the same on all providers. `BulkCopy` exists only for SQL Server. Rows read are counted by yadal's
  read methods; for `AsReader` the count is unknown and recorded as such.
- **Trimming/AOT**: no reflection; AOT-safe.
- **Docs**: new `TESTING.md` page (recording, approval tests), added to `docs/site.json`; release notes.

## Non-goals

- An `ActivitySource`/OpenTelemetry integration (see `openspec/backlog.md`).
- A dependency on an approval test library; the text output works with any of them, or with a plain file compare.
- Recording commands executed on the raw `Connection` outside yadal.
