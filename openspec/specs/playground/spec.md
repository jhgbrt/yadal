# playground Specification

## Purpose
TBD - created by archiving change browser-playground. Update Purpose after archive.

## Requirements

### Requirement: Compile and run C# in the browser
The site SHALL offer a playground at `/playground/` where the reader edits a C# console program that uses
Net.Code.ADONet. The playground SHALL compile it in the browser with the library, the mapping source generator and
the SQL analyzer built from the same commit, with the implicit usings of a console project, nullable enabled and the
latest C# language version, and SHALL run it against SQLite (Microsoft.Data.Sqlite) in the browser, in the invariant
culture, showing what it printed to the console. When the program throws, the playground SHALL show what it printed
before and the exception's type and message, and keep the page usable.

#### Scenario: Run the quick start
- **WHEN** the reader opens the playground without a sample in the address
- **THEN** the editor shows the quick start example, and after it ran the output shows `2 books` and both books

#### Scenario: Run an edit
- **WHEN** the reader changes the code and presses Ctrl+Enter or Run
- **THEN** the output shows what the changed program printed

#### Scenario: The program throws
- **WHEN** the program prints a line and then throws an exception
- **THEN** the output shows the line, and the page shows the exception's type and message

### Requirement: Errors and warnings while typing
After a short pause in typing, the playground SHALL compile the code and show its compiler errors and warnings, and
the generator's and the analyzer's warnings (ADONET001–ADONET005), as markers at their place in the editor and as a
list with line, severity, identifier and message; choosing an entry SHALL move the cursor to it. Warnings SHALL NOT
prevent running.

#### Scenario: A missing SQL parameter
- **WHEN** the code calls `db.Sql("INSERT INTO Product (Id, Name) VALUES (@id, @name)").WithParameter("id", 1).AsNonQuery()`
- **THEN** the line is marked with warning ADONET003 naming `name`, and Run still runs the program

#### Scenario: A compile error
- **WHEN** the reader types `int x = "text";`
- **THEN** that line is marked with error CS0029, the list shows it, and Run shows the error instead of running

### Requirement: Samples from the documentation
The playground SHALL offer as samples the C# examples of the documentation pages that are not marked `fragment` and
state what they print (the examples the documentation tests run), named after their page and the heading above them.
Every sample SHALL compile without errors or warnings and print what its page says, in the browser.

#### Scenario: Pick a sample
- **WHEN** the reader picks "Testing: recording commands: Start a recording" from the sample list
- **THEN** the editor shows that example, and after it ran the output shows the recording's text as the page shows it

### Requirement: Share links
The playground SHALL keep its state in the address: the sample's name while the code is an unchanged sample, else the
code compressed into the query string. Opening such an address SHALL restore that code; an unknown sample or a code
that can't be decoded SHALL open the default sample.

#### Scenario: Copy a link
- **WHEN** the reader edits a sample and copies the link
- **THEN** opening the link shows the edited code

### Requirement: Try it links on the site
The documentation site SHALL show a Playground tab, and each C# example on the site that is not marked `fragment`
and runs on an in-memory SQLite database SHALL have a "Try it" link that opens it in the playground, selected as its
sample. A site build without the playground SHALL still pass its link check.

#### Scenario: Try an example
- **WHEN** the reader clicks "Try it" on an example in "Reading results"
- **THEN** the playground opens with that example selected and runs it

### Requirement: Editor bundle
The editor code SHALL be served from the site itself (no CDN), as a prebuilt bundle committed with the licence files
of the packages it contains, and the repository SHALL hold the pinned package list and the script that rebuilds it.

#### Scenario: Offline after load
- **WHEN** the playground is opened and the network then goes away
- **THEN** editing, compiling and running keep working

### Requirement: Builds without the WebAssembly workload
Building the solution SHALL NOT need the `wasm-tools` workload. Publishing the playground SHALL need it, and SHALL
fail with a message naming it when it is missing.

#### Scenario: Publish without the workload
- **WHEN** `dotnet publish` runs on the playground on a machine without `wasm-tools`
- **THEN** it fails with a message that says to install the `wasm-tools` workload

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

### Requirement: Site header
The playground SHALL show the documentation site's header: the same brand, tabs, project links, search and theme
toggle as the documentation pages, with the Playground tab marked as current. The header SHALL come from the site's
navigation (`docs/site.json`), so a change to the site's tabs reaches the playground without a change to the
playground. The site build SHALL fail when a published playground has no place for the header.

#### Scenario: Same menu as the documentation
- **WHEN** the site is built with the playground published under `playground/`
- **THEN** the playground's header lists the tabs of `docs/site.json` in their order, links them to the same pages as a documentation page does, and marks the Playground tab as current
- **AND** it has the GitHub and NuGet links, the search and the theme toggle of a documentation page

#### Scenario: A new tab
- **WHEN** a tab is added to `docs/site.json` and the site is built again
- **THEN** the playground shows the new tab, with no change to the playground

#### Scenario: Search and theme in the playground
- **WHEN** the reader presses `/` or chooses the theme toggle in the playground
- **THEN** the site's search opens, or the theme switches and is remembered for the documentation pages too

#### Scenario: No place for the header
- **WHEN** the published playground's page has no header block
- **THEN** the site build fails naming `playground/index.html`
