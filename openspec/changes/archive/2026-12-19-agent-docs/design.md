## Context

`docs/` is the single source of the documentation. `Net.Code.ADONet.Site` builds it into the GitHub Pages site
(`.github/workflows/pages.yml`), fails on unlisted pages and broken links, and renders only HTML.
`DocumentationSnippetTests` compiles and runs every `csharp` block. The 8.0 API has one recommended way per task
(`streamline-api-v8`), a run-time mapping check (`strict-mapping-errors`) and compile-time diagnostics
(`sql-literal-analyzer`), which makes a short, rule-based guide possible.

## Goals / Non-Goals

**Goals:** one source for agent guidance, tested like the rest of the docs; reachable through `llms.txt` for any
agent, and as a Claude Code skill for the maintainer's own workflow; impossible to fall out of date silently.

**Non-Goals:** see the proposal.

## Decisions

### D1. `docs/FOR_AGENTS.md` is the source; the skill is generated
The guide is a docs page, so `DocumentationSnippetTests` covers it and humans can read it on the site. The skill is
the page plus front matter, with relative links made absolute (a skill is read outside the site).
*Alternative:* write the skill by hand in the plugin folder. Rejected: an untested second copy that drifts.

### D2. Generation in the Site project, checked by a unit test
`Net.Code.ADONet.Site` gets a `--skill <path>` option that writes `plugins/yadal/skills/yadal/SKILL.md`; the
transformation is a public static method. `Net.Code.ADONet.Tests.Unit` references the Site project and asserts that
the checked-in file equals the transformation of the current page, and that `plugin.json`'s version equals the
package version. The unit tests run in `buildandtest.yml`; the pages workflow runs only on pushes to master, too late to catch it.
*Alternative:* generate the skill in CI and commit it. Rejected: it adds commits and a push path from CI.

### D3. llms.txt from `site.json`
`llms.txt` uses the section titles and order of `docs/site.json`, with each page's first paragraph (shortened to one
line) as its description. `FOR_AGENTS.md` is listed first, in its own section. `llms-full.txt` concatenates the
pages in the same order. Both are written by `SiteBuilder` and pass through the existing link checker. The Markdown
sources are copied into the output so that the links in `llms.txt` point to Markdown, as the convention expects.

### D4. A plugin marketplace in this repository
`.claude-plugin/marketplace.json` at the repository root lists one plugin at `plugins/yadal`, which has
`.claude-plugin/plugin.json` and `skills/yadal/SKILL.md`. The exact manifest fields are checked against the Claude
Code plugin documentation at implementation time (task 3.1). The plugin version follows the package version,
because the skill describes that version of the API.

Checked on 2026-12-19 against https://code.claude.com/docs/en/plugin-marketplaces,
https://code.claude.com/docs/en/plugins/marketplace-reference, https://code.claude.com/docs/en/plugins-reference,
https://code.claude.com/docs/en/plugins/install and https://code.claude.com/docs/en/skills. Fields used:

- `.claude-plugin/marketplace.json`: `name` (required; `yadal`), `owner` (required; `name`, `url`), `description`,
  and `plugins` (required), with one entry: `name` (`yadal`), `source` (`./plugins/yadal`, a relative path from the
  repository root) and `description`. Not used: `$schema`, `metadata`, `version` (`plugin.json` wins).
- `plugins/yadal/.claude-plugin/plugin.json`: `name` (the only required field), `version` (`8.0.0`, the package
  version), `description`, `author` (`name`, `url`), `homepage`, `repository`, `license`, `keywords`. The folder
  holds only `plugin.json`; the skill is at `plugins/yadal/skills/yadal/SKILL.md`, and Claude Code finds it there
  without a `skills` key.
- `SKILL.md` front matter: `name` (`yadal`) and `description`. All fields are optional; the description decides when
  the skill is used, and the listing cuts `description` with `when_to_use` at 1,536 characters. Angle brackets show
  as entities, so the description has none.
- Install in a session: `/plugin marketplace add jhgbrt/yadal`, then `/plugin install yadal@yadal`
  (`claude plugin marketplace add` and `claude plugin install` in a shell). `claude plugin validate <path>` checks
  the manifests.

### D4a. The guide in the NuGet package
The pack step includes the same generated text (the skill body without front matter) as `AGENTS.md` at the package
root. The text is generated with the skill into `Net.Code.ADONet/AgentGuide.md` and packed with
`PackagePath="AGENTS.md"`; a file named `AGENTS.md` in a project folder would be read by agents as instructions
for that folder. Agents rarely look inside packages today, but it costs nothing, works offline, and always matches the installed
version, while the site shows the latest.

### D5. Skill description
The front matter description names the triggers explicitly: code that references `Net.Code.ADONet`, `IDb`, `Db`,
`db.Sql(`, `[MapFromDataRecord]`, or the ADONET diagnostics. A vague description would let an agent skip the skill
and guess.

## Providers and frameworks

Not applicable; documentation only. The guide covers provider differences where an agent must act on them (Oracle
`:` parameters and upper-case naming, PostgreSQL lower case, SQLite type check, batches not on Oracle).

## Risks / Trade-offs

- [The guide becomes long and duplicates the other pages] → limit it to the task table, the rules and the error
  table, and link the full pages; review it with the prose review (`technical-writer:prose-review`) before release.
- [The plugin format changes] → the generated part is one Markdown file; only the manifests would need updating.
- [Tests.Unit referencing an executable project] → supported by the SDK; the transformation has no side effects.

## Open Questions

None.
