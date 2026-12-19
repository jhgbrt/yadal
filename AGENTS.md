# AGENTS.md

## Repository
- Solution: `Net.Code.ADONet.sln`. SDK pinned in `global.json`.
- Library: `Net.Code.ADONet` (`net8.0`, nullable enabled), published to nuget.org as `Net.Code.ADONet`.
- Source generator: `Net.Code.ADONet.SourceGenerators` (`netstandard2.0`), with tests in `Net.Code.ADONet.SourceGenerators.Tests`.
- Unit tests: `Net.Code.ADONet.Tests.Unit`. `DocumentationSnippetTests` compiles every ```csharp block in `docs/` and checks
  the stated output; mark deliberate excerpts ```csharp fragment.
- Integration tests: `Net.Code.ADONet.Tests.Integration`. They need running databases (`start_databases.cmd`, `ORACLE.md`)
  locally; `.github/workflows/integration.yml` runs them in CI against service containers for every provider.
- Documentation: `docs/`, built into the GitHub Pages site by `tools/build-site.sh` (`.github/workflows/pages.yml`):
  `Net.Code.ADONet.Site` builds the pages. Every page must be listed in `docs/site.json` or match an "unlisted"
  pattern; a broken link fails the build.
- Playground: `Net.Code.ADONet.Playground` (Blazor WebAssembly, not packed), published by `tools/build-site.sh` to
  `/playground/` on the site; its samples are the runnable examples in `docs/`. Publishing it needs the `wasm-tools`
  workload (it links SQLite); building the solution does not. Its editor bundle is rebuilt with
  `tools/playground-editor/build.sh`, never by hand.

## Rules
- Semantic versioning. Package validation checks binary compatibility against the previous release; a breaking change
  needs a major version. Record every change that users notice in `docs/RELEASE_NOTES.md`.
- Keep trimming/AOT annotations correct: reflection-based APIs carry `[RequiresUnreferencedCode]`/`[RequiresDynamicCode]`;
  generated mappers stay AOT-safe.
- Validate with `dotnet build` and `dotnet test` on `Net.Code.ADONet.Tests.Unit` and `Net.Code.ADONet.SourceGenerators.Tests`
  (what CI runs).
- Never publish to nuget.org (`.github/workflows/buildtestpublish.yml`) or push without explicit user approval.

## OpenSpec
- Plan and record work with OpenSpec (`openspec/`, CLI `openspec` 1.4+; commands `/opsx:explore`, `/opsx:propose`,
  `/opsx:apply`, `/opsx:archive`). Project context and artifact rules are in `openspec/config.yaml`; keep it in step
  with this file.
- Every feature, behaviour change or material decision starts as a change in `openspec/changes/<kebab-name>/`
  (`proposal.md`, `design.md` when there is a real trade-off, delta specs under `specs/`, `tasks.md`). Trivial fixes,
  mechanical refactors and typos don't need one.
- Decisions go in the change's `design.md`.
- `openspec/specs/` holds the current behaviour as requirements with scenarios. It starts empty and grows from archived
  changes; when a change modifies existing behaviour that has no spec yet, write the requirement for it in that change.
- Tick tasks in `tasks.md` as they are done and commit with them. Archive the change (`openspec archive <name>`) in the
  same pull request that finishes it. Run `openspec validate --all` before committing OpenSpec files.
- Regenerate the tool files (`.claude/`, `.github/prompts/`, `.github/skills/`, `.codex/`, `.opencode/`) with
  `openspec update`, never by hand.
