# command-recording Specification

## Purpose
TBD - created by archiving change command-recording. Update Purpose after archive.
## Requirements
### Requirement: Start and stop a recording
`IDb.StartRecording(RecordingOptions? options = null)` SHALL return a `CommandRecording` that records every command the `Db` executes from that moment until the recording is disposed, whether the `CommandBuilder` was created before or after the start. Starting a recording while another one on the same `Db` is active SHALL throw `InvalidOperationException`. Commands executed after disposal SHALL NOT be recorded; the entries recorded so far SHALL stay readable.

#### Scenario: Recording a unit of work
- **WHEN** a test starts a recording, runs an insert and a select, and disposes the recording
- **THEN** `Commands` holds two entries, in execution order

#### Scenario: Command built before the start
- **WHEN** a test creates `db.Sql(...)`, then starts a recording, then executes the command
- **THEN** the command is recorded

#### Scenario: Second recording
- **WHEN** `StartRecording()` is called while a recording on the same `Db` is active
- **THEN** it throws `InvalidOperationException`

### Requirement: Recorded content
Each entry SHALL hold its sequence number, the command type, the command text, the parameters (name, `DbType`, direction and value), the kind of execution (reader, scalar, non-query, batch or bulk copy), the outcome, and the elapsed time. The parameter name SHALL be the name as given to the command, with a prefix such as `@` only if it was given one; the `DbType` SHALL be the one the provider reports. An Input parameter SHALL have its value when the command started; an Output, InputOutput or ReturnValue parameter SHALL have its value after execution when the entry completes with a result (for yadal's read methods, after the reader is closed), and its value when the command started otherwise.

The outcome SHALL be the rows affected for a non-query; the rows read for a reader consumed through `AsEnumerable`, `Single`, `AsMultiResultSet` or a CRUD helper (per result set), when the enumeration ends or is disposed; unknown for `AsReader`; for a scalar, the value as the provider returned it, before conversion to the requested type; and the exception type when execution failed, or when yadal failed to read the result (including a `MappingException` from the column check before the first row, and an exception thrown by a mapping function). Sync and async execution SHALL be recorded the same way.

#### Scenario: Non-query
- **WHEN** `db.Sql("UPDATE Person SET Name = @name WHERE Id = @id").WithParameter("name", "Jane").WithParameter("id", 42).AsNonQueryAsync()` affects one row
- **THEN** the entry has kind non-query, both parameters with their values, and rows affected 1

#### Scenario: Rows read
- **WHEN** `AsEnumerable<Product>()` is enumerated to the end over three rows
- **THEN** the entry has kind reader and rows read 3

#### Scenario: Rows read when the enumeration stops early
- **WHEN** `AsEnumerable<Product>().First()` runs over three rows
- **THEN** the entry has rows read 1

#### Scenario: Scalar value before conversion
- **WHEN** `AsScalar<int>()` runs `SELECT COUNT(*)` on a provider that returns a `long`
- **THEN** the entry holds the `long` value

#### Scenario: Output parameter
- **WHEN** a stored procedure sets an output parameter `total` to 42
- **THEN** the entry holds `total` with direction Output and value 42

#### Scenario: Failure
- **WHEN** a command throws a provider exception
- **THEN** the entry records the exception type, and the exception still reaches the caller

#### Scenario: Column check failure
- **WHEN** `AsEnumerable<Product>()` throws `MappingException` because a column is missing
- **THEN** the entry records `MappingException` as the exception type, and no rows read

### Requirement: Batches and bulk copy
Each `DbBatch` a CRUD helper sends (up to 100 commands) SHALL be recorded as one entry of kind batch, with the command text, the number of commands, every parameter set and the rows affected. A CRUD helper call that runs one command per item (when batches are not used) SHALL be recorded as one entry per command. `BulkCopy` and `BulkCopyAsync` on a `Db` SHALL be recorded as one entry of kind bulk copy, with the destination table, the destination column names and the rows copied, and without values.

#### Scenario: Batch insert
- **WHEN** `InsertAsync` writes three items on a provider that supports `DbBatch`
- **THEN** one batch entry holds the INSERT text, count 3 and three parameter sets

#### Scenario: More items than one batch holds
- **WHEN** `Update` writes 101 items on a provider that supports `DbBatch`
- **THEN** the recording holds two batch entries, with 100 and 1 commands

#### Scenario: Bulk copy
- **WHEN** `BulkCopy` writes 1000 items to SQL Server
- **THEN** one bulk copy entry names the table and columns and has row count 1000, and holds no values

### Requirement: Stable text format
`CommandRecording.ToText()` SHALL write the entries in order, separated by an empty line, each as a header line with the sequence number, kind, command type and outcome (`#1 non-query Text: rows affected 1`), followed by the command text and one line per parameter (`name (DbType, direction) = value`). A batch header also gives the number of commands, and its parameters are listed per command. A bulk copy has command type `TableDirect`, the destination table as command text, and a line with the columns instead of parameters. It SHALL NOT include elapsed times. Values SHALL be formatted with the invariant culture: `NULL` for null and `DBNull`; strings in single quotes with quotes doubled; `DateTime` and `DateTimeOffset` in ISO 8601; `byte[]` as its length (`<16 bytes>`); `bool` as `true`/`false`. Line endings SHALL be `\n`. The same commands with the same values SHALL produce the same text on every run and machine.

#### Scenario: Same run twice
- **WHEN** the same test runs twice against the same seeded database
- **THEN** `ToText()` returns identical strings

#### Scenario: Culture
- **WHEN** the current culture uses a comma as decimal separator and a parameter value is `12.5m`
- **THEN** the text shows `12.5`

### Requirement: Value options
`RecordingOptions` SHALL let the caller turn values off (each parameter value and scalar result is written as `?`) and give one function that replaces the text of a parameter value or of a scalar result, given the entry and the parameter name as recorded (none for a scalar result); it is meant for generated keys, timestamps and secrets. Values SHALL be included by default.

#### Scenario: Scrubbed generated key
- **WHEN** `AsScalar<int>()` runs `INSERT … ; SELECT SCOPE_IDENTITY()` and the options replace scalar results of that
  entry with `<id>`
- **THEN** the text shows the outcome as `<id>`, and two runs produce the same text

#### Scenario: Scrubbed timestamp
- **WHEN** a command has a `DateTime` parameter given as `createdAt`, and the options replace the value of parameter `createdAt` with `<now>`
- **THEN** the text shows `createdAt (DateTime, Input) = <now>`, and `Commands` still holds the real value

