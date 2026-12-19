## 1. Model and text format

- [x] 1.1 Unit tests first for `ToText()`: header line, command text, parameter lines, every value format in the
      spec, `\n` line endings, invariant culture under a comma-decimal culture, no elapsed times, values off,
      replaced parameter values and replaced scalar results
- [x] 1.2 Add `CommandRecording`, `RecordedCommand`, `RecordedParameter`, `RecordingOptions` and the formatter

## 2. Recording

- [x] 2.1 Unit tests first (SQLite): start/dispose, second recording throws, entries after dispose not recorded,
      order, sync and async recorded the same
- [x] 2.2 Add `IDb.StartRecording`; each `CommandBuilder` reads the active recording of its `Db` when it executes (D1)
- [x] 2.3 Unit tests first (SQLite), then record in `Executor`/`AsyncExecutor`: non-query rows affected, scalar
      value, exception type with the exception still thrown
- [x] 2.4 Unit tests first (SQLite), then count rows in `AsEnumerable`, `Single` and `AsMultiResultSet` (sync and
      async), completing the entry at the end of enumeration or on dispose; `AsReader` outcome unknown
- [x] 2.5 Unit tests first, then record each CRUD `DbBatch` as one entry and single-command fallbacks as one entry each
- [x] 2.6 Record `BulkCopy`/`BulkCopyAsync` (table, columns, row count, no values)

## 3. Providers

- [x] 3.1 Integration tests: batch recording on SQL Server and PostgreSQL, per-command recording on Oracle, bulk copy
      recording on SQL Server, rows read on all five providers (written in `DatabaseTest.Recording.cs`; not yet run
      against the databases)

## 4. Docs

- [x] 4.1 New `docs/TESTING.md`: recording, the text format, an approval test with a plain file compare, scrubbing
      values; add it to `docs/site.json`
- [x] 4.2 `RELEASE_NOTES.md` (8.0.0): recording; the new `IDb` member as a break for other `IDb` implementations
- [x] 4.3 `DocumentationSnippetTests` pass

## 5. Validate and archive

- [x] 5.1 `dotnet build` on `Net.Code.ADONet.sln`
- [x] 5.2 `dotnet test` on `Net.Code.ADONet.Tests.Unit` and `Net.Code.ADONet.SourceGenerators.Tests`
- [x] 5.3 `openspec validate --all`; archive this change in the pull request that completes it
