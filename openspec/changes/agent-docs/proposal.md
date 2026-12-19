## Why

An agent writing yadal code does not know the library from training: it is small, and the 8.0 API is new. Without
help it guesses, or it falls back to Dapper or raw ADO.NET patterns. The docs are already reliable, because
`DocumentationSnippetTests` compiles every snippet and checks its output, but an agent cannot find them, and they
are written for a human reading front to back. The maintainer's own work is increasingly done by Claude from a
stated intent, so the agent's first contact with yadal should be a short, tested, authoritative guide.

## What Changes

Part of 8.0.0, with the 8.0 API from `streamline-api-v8`, `strict-mapping-errors`, `sql-literal-analyzer` and
`command-recording`.

- New docs page `docs/FOR_AGENTS.md`: one way to do each task (intent → API), the rules an agent must follow, the
  diagnostics and exceptions it will meet and how to fix them, and how to show a human what changed (a command
  recording in an approval test). Its code blocks are compiled and run by
  `DocumentationSnippetTests` like every other page.
- The site build (`Net.Code.ADONet.Site`) also writes `llms.txt` (an index of the pages, following the llms.txt
  convention) and `llms-full.txt` (every page in navigation order), and publishes the Markdown source of each page
  next to its HTML.
- A Claude Code plugin in the repository, installable with `/plugin marketplace add jhgbrt/yadal`, with a skill
  `yadal` generated from `docs/FOR_AGENTS.md`. A unit test fails when the checked-in skill is out of date.
- The NuGet package contains the guide as `AGENTS.md` next to the README, and the package README links to the guide,
  `llms.txt` and the plugin.

## Capabilities

### New Capabilities
- `agent-documentation`: the agent guide, the llms.txt files and the Claude Code skill, and how they stay correct.

### Modified Capabilities

None.

## Impact

- **Public API, providers, trimming/AOT**: none.
- **Repository**: `docs/FOR_AGENTS.md`, `docs/site.json`, `Net.Code.ADONet.Site` (llms files, Markdown copies, skill
  generation), `.claude-plugin/marketplace.json`, `plugins/yadal/` (plugin manifest and generated skill), a unit test,
  `README.md`, `Net.Code.ADONet.csproj` (pack `AGENTS.md`).
- **Dependencies**: none.
- **Docs**: release notes (8.0.0).

## Non-goals

- Skills or rule files for other agents (Copilot, Codex, Cursor); `llms.txt` serves them for now.
- An MCP server for yadal.
