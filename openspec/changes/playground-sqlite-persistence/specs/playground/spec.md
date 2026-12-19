## ADDED Requirements

### Requirement: Browser SQLite persistence experiment
The playground SHALL provide an opt-in experiment using its existing Yadal and SQLite stack to save and restore a SQLite database snapshot in browser storage, separately from the fresh databases used by runnable snippets.

#### Scenario: Restore after reload
- **WHEN** a reader adds an entry and reloads the playground
- **THEN** opening the experiment displays the saved entry count

#### Scenario: Concurrent tabs
- **WHEN** a second tab opens the experiment while the first holds its lock
- **THEN** the second tab reports that the experiment is already open and cannot modify its snapshot

#### Scenario: Export and restore
- **WHEN** a reader exports an experiment database and imports it later
- **THEN** the restored count matches the exported database

#### Scenario: Invalid import or storage failure
- **WHEN** an import fails validation or persisting a change fails
- **THEN** the previous saved database is not intentionally replaced and an error is shown

#### Scenario: Unsupported browser
- **WHEN** OPFS or Web Locks is unavailable
- **THEN** the experiment reports that it cannot open without preventing ordinary playground use
