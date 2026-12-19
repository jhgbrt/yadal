## 1. Agent guide

- [x] 1.1 Write `docs/FOR_AGENTS.md` for the 8.0 API (after `streamline-api-v8`, `strict-mapping-errors` and
      `sql-literal-analyzer` and `command-recording` are implemented): task table, rules, diagnostics and exceptions,
      command recording in an approval test; add it to
      `docs/site.json`
- [x] 1.2 `DocumentationSnippetTests` pass for the page
- [x] 1.3 Run the prose review on the page and fix the findings

## 2. llms.txt

- [x] 2.1 Site tests first (or a unit test over `SiteBuilder`): `llms.txt` structure, every listed page once,
      agent guide first, links resolve; `llms-full.txt` order; Markdown copies published
- [x] 2.2 Implement in `SiteBuilder`; run the link checker over the new files
- [ ] 2.3 Build the site locally and check `llms.txt` by hand

## 3. Claude Code plugin

- [x] 3.1 Check the current plugin and marketplace manifest format in the Claude Code documentation; record the
      fields used in `design.md` (D4)
- [x] 3.2 Unit test first: the checked-in `SKILL.md` equals the transformation of `FOR_AGENTS.md` (message names the
      regenerate command); `plugin.json` version equals the package version
- [x] 3.3 Implement the transformation and the `--skill` option in `Net.Code.ADONet.Site`; reference the Site project
      from `Net.Code.ADONet.Tests.Unit`
- [x] 3.4 Add `.claude-plugin/marketplace.json`, `plugins/yadal/.claude-plugin/plugin.json`, and generate
      `plugins/yadal/skills/yadal/SKILL.md`
- [ ] 3.5 Install the plugin from a local path in Claude Code and check that the skill loads for a yadal task

## 4. Package, README and release notes

- [x] 4.1 `README.md`: links to the agent guide, `llms.txt` and the plugin install command
- [x] 4.2 Pack the generated guide as `AGENTS.md` at the package root (`Net.Code.ADONet.csproj`); a unit test or pack
      check that it is in the package and equals the skill body
- [x] 4.3 `RELEASE_NOTES.md` (8.0.0): the agent guide, `llms.txt`, the plugin, `AGENTS.md` in the package

## 5. Validate and archive

- [x] 5.1 `dotnet build` on `Net.Code.ADONet.sln`
- [x] 5.2 `dotnet test` on `Net.Code.ADONet.Tests.Unit` and `Net.Code.ADONet.SourceGenerators.Tests`
- [ ] 5.3 `openspec validate --all`; archive this change in the pull request that completes it
