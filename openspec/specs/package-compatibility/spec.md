# package-compatibility Specification

## Purpose
Tells users of the package which frameworks it supports and when an upgrade can break their code, and gives them a
migration page when it does.

## Requirements

### Requirement: Supported target frameworks
The `Net.Code.ADONet` package SHALL target `net10.0` and SHALL NOT include a `net8.0` or `netstandard` target. The source generator package SHALL keep targeting `netstandard2.0`, as Roslyn requires.

#### Scenario: Package contents
- **WHEN** the 8.0 `Net.Code.ADONet` package is inspected
- **THEN** it contains `lib/net10.0` and no other `lib` folder

### Requirement: Breaking changes only in a major version, with a migration page
A change that breaks source or binary compatibility SHALL be made only in a major version. The release notes of that version SHALL list every such change, and the docs SHALL contain a migration page that gives, for each removed or changed public member, what to write instead.

#### Scenario: Removed member
- **WHEN** a public member is removed in major version N
- **THEN** the release notes for N list it, and the migration page for N names its replacement or says there is none

#### Scenario: Binary-only break
- **WHEN** major version N replaces `M()` and `M(CancellationToken)` with `M(CancellationToken cancellationToken = default)`
- **THEN** existing calls to `M()` compile against version N without change, and the release notes for N list the
  binary break
