# agent-documentation Specification

## Purpose
TBD - created by archiving change agent-docs. Update Purpose after archive.
## Requirements
### Requirement: Agent guide page
The docs SHALL contain `FOR_AGENTS.md`, listed in `docs/site.json`, which gives: for each common task (connect, query rows into a type, single row, scalar, non-query, parameters, transaction, multiple result sets, CRUD helpers, bulk copy, logging, recording commands for an approval test) the one recommended call; the rules for using the library (one `Db` per unit of work, generated `partial` types for reading, parameters instead of concatenated values, passing the cancellation token); and every ADONET diagnostic and `MappingException` with its fix. Every `csharp` block in it SHALL compile and run under `DocumentationSnippetTests` unless marked `csharp fragment`.

#### Scenario: Snippets are tested
- **WHEN** a snippet in `FOR_AGENTS.md` uses an API that does not exist or prints a different output than stated
- **THEN** `DocumentationSnippetTests` fails

#### Scenario: Task coverage
- **WHEN** the page is read
- **THEN** each task listed above has exactly one recommended call with an example

### Requirement: llms.txt and llms-full.txt
The site build SHALL write `llms.txt` at the site root: an H1 with the library name, a one-paragraph summary, and sections that follow the navigation in `docs/site.json`, each listing its pages as Markdown links to the published Markdown source with a one-line description, with `FOR_AGENTS.md` first. It SHALL write `llms-full.txt` with the Markdown of every listed page in navigation order, each preceded by its title and URL. It SHALL publish each page's Markdown source next to its HTML page.

#### Scenario: Index content
- **WHEN** the site is built
- **THEN** `llms.txt` lists every page in `docs/site.json` once, each link resolves to a published `.md` file, and
  the first link is the agent guide

#### Scenario: Broken link
- **WHEN** a link in `llms.txt` points to a file that the build did not publish
- **THEN** the site build fails, like any other broken link

### Requirement: Claude Code skill
The repository SHALL contain a Claude Code plugin marketplace with one plugin, `yadal`, whose skill `yadal` has a description that triggers on writing or reviewing code that uses Net.Code.ADONet, and whose body is `FOR_AGENTS.md` with relative links rewritten to absolute links on the documentation site. The plugin version SHALL equal the package version.

#### Scenario: Install
- **WHEN** a user runs `/plugin marketplace add co-creative/netdata` and installs `yadal`
- **THEN** the `yadal` skill is available in Claude Code

#### Scenario: Skill out of date
- **WHEN** `FOR_AGENTS.md` changes and the checked-in skill is not regenerated
- **THEN** a unit test fails and names the command that regenerates it

#### Scenario: Version
- **WHEN** the package version in `Net.Code.ADONet.csproj` and the plugin version differ
- **THEN** a unit test fails

### Requirement: Package carries the guide
The NuGet package SHALL contain the agent guide as `AGENTS.md` at the package root, with relative links rewritten to absolute links on the documentation site, and the README packed into the package SHALL link to the agent guide, `llms.txt` and the plugin install command.

#### Scenario: Guide in the package
- **WHEN** the 8.0 package is inspected
- **THEN** it contains `AGENTS.md` with the same body as the skill

#### Scenario: README links
- **WHEN** the package README is read
- **THEN** it contains links to `FOR_AGENTS.html`, `llms.txt` and the text `/plugin marketplace add co-creative/netdata`

