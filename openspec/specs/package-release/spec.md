# package-release Specification

## Purpose
How `Net.Code.ADONet` is published to nuget.org: a `v*` tag, trusted publishing, the same way as the other co-creative libraries.

## Requirements

### Requirement: Release on a version tag
The packages SHALL be published to nuget.org only by the release workflow, started by pushing a tag `v<version>`.
The workflow MUST fail before publishing anything when the tag doesn't equal `v` followed by the package version or
when a test fails.

#### Scenario: Matching tag
- **WHEN** tag `v8.0.0` is pushed on a commit whose package version is `8.0.0`
- **AND** the tests pass
- **THEN** `Net.Code.ADONet` `8.0.0` and the symbols are pushed to nuget.org

#### Scenario: Mismatched tag
- **WHEN** a tag is pushed whose version differs from the package version
- **THEN** the workflow fails naming both versions
- **AND** nothing is pushed to nuget.org

#### Scenario: Re-run after a partial release
- **WHEN** the release workflow is re-run for a version that is already on nuget.org
- **THEN** the push skips the existing packages and the workflow succeeds

### Requirement: No stored publishing secret
The release workflow SHALL authenticate to nuget.org with trusted publishing (a short-lived key from the GitHub OIDC
token, in environment `release`). The repository MUST NOT store a nuget.org API key.

#### Scenario: Authentication
- **WHEN** the release workflow pushes the packages
- **THEN** it uses the key returned by the NuGet login step for that run

### Requirement: Explicit release step
A version SHALL be released only by `kit release <version>` (the library kit), run on `master` with a clean working tree equal to
`origin/master`. It MUST set the package version, turn the `## Unreleased` section of `docs/RELEASE_NOTES.md` into
`## <version>` with the release date, point links to `#unreleased` at the new section, build and run the tests, commit,
tag `v<version>` and push `master` and the tag in one atomic push. It MUST refuse, changing nothing, when any of those
conditions is not met.

#### Scenario: Release
- **WHEN** the maintainer runs `kit release 2.1.0` on a clean, up-to-date `master` whose release notes start with
  `## Unreleased`
- **THEN** the release notes have a `## 2.1.0` section dated today in place of `## Unreleased`
- **AND** commit "Release 2.1.0" and tag `v2.1.0` are on `origin`

#### Scenario: Nothing to release
- **WHEN** the release notes have no `## Unreleased` section
- **THEN** the kit stops with a message and changes, commits and pushes nothing

#### Scenario: Local changes
- **WHEN** the working tree has changes or `master` differs from `origin/master`
- **THEN** the kit stops with a message and changes, commits and pushes nothing

### Requirement: Published version on the site
The documentation site SHALL show the latest version of `Net.Code.ADONet` on nuget.org next to its title, linked to the release
notes, on every page and in the playground, and SHALL put that version in place of `{{version}}` in the pages. A page
that uses `{{version}}` MUST fail a build that was given no version. After publishing a version, the release workflow
SHALL wait until nuget.org serves it and then deploy the site again.

#### Scenario: Install snippet
- **WHEN** the latest version on nuget.org is `2.1.0` and the site is built
- **THEN** the install page's package reference reads `Version="2.1.0"` and the header shows `2.1.0`

#### Scenario: Placeholder without a version
- **WHEN** the site is built without a version and a page contains `{{version}}`
- **THEN** the build fails naming that page

#### Scenario: After a release
- **WHEN** the release workflow has pushed a new version to nuget.org
- **THEN** it deploys the site again once nuget.org serves that version, and the site shows it
