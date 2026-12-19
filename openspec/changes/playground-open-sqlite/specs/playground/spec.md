## ADDED Requirements

### Requirement: Open a local SQLite database
The playground SHALL let a reader select a SQLite database and copy it to `/finance.db` in the browser's transient filesystem for use by snippets, independent of the persistent storage experiment. The copy SHALL be available to snippets without transferring the file to the server.

#### Scenario: Open a database
- **WHEN** a reader selects a complete SQLite database and runs a snippet that opens `/finance.db`
- **THEN** the snippet can query its contents

#### Scenario: Invalid replacement
- **WHEN** a reader selects an invalid or oversized database
- **THEN** the playground reports the failure and preserves any previously opened copy

#### Scenario: Reload
- **WHEN** the reader reloads the playground
- **THEN** the transient database copy is no longer available and must be selected again
