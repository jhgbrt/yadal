---
description: Rules specific to netdata, Net.Code.ADONet (owned by this repository; compiled into AGENTS.md with the harness rules)
applyTo: "**"
---

# netdata (Net.Code.ADONet)

A small fluent API over ADO.NET, not an ORM: run SQL, bind parameters, map rows to your own types, without the DBNull
noise. Package `Net.Code.ADONet` on nuget.org; repository `co-creative/netdata` (formerly `jhgbrt/yadal`; the
project is still called yadal, and so are the Claude Code plugin and skill).

## Repository

- Library: `Net.Code.ADONet` (`net10.0`, AOT compatible except for `WithParameters(object)`, the CRUD helpers and the
  other reflection-based helpers). It ships the source generator (`Net.Code.ADONet.SourceGenerators`,
  `netstandard2.0`) in `analyzers/dotnet/cs`: `[MapFromDataRecord]` mappers, the `IMapFromDataRecord<T>`
  implementation the generic read methods require, and the ADONET001 to ADONET005 diagnostics.
- Tests (TUnit): `Net.Code.ADONet.Tests.Unit` and `Net.Code.ADONet.SourceGenerators.Tests` (Verify snapshots), run by
  CI. `DocumentationSnippetTests` compiles every ```` ```csharp ```` block in `docs/` and checks the stated output;
  mark deliberate excerpts ```` ```csharp fragment ````.
- Integration tests: `Net.Code.ADONet.Tests.Integration` need running databases (SQL Server, SQLite, Oracle, MySQL,
  PostgreSQL; `start_databases.cmd` and `ORACLE.md` locally). `.github/workflows/integration.yml`, owned by this
  repository, runs them against service containers; `YADAL_REQUIRE_DATABASES` makes an unreachable database fail
  instead of skip.
- Site host: `Net.Code.ADONet.Site` (`DocSite.Run`). The agent guide `docs/FOR_AGENTS.md` also makes the Claude Code
  skill `plugins/yadal/skills/yadal/SKILL.md` and the package's `AGENTS.md` (`Net.Code.ADONet/AgentGuide.md`):
  regenerate both with the `agentGuide.command` of `docs/site.json`; `AgentSkillTests` fails when they are stale.
- Playground: `Net.Code.ADONet.Playground` (Blazor WebAssembly, not packed, published to `/playground/` by `kit site`;
  publishing needs the `wasm-tools` workload because it links SQLite). Its samples are the docs examples that run on
  `Data Source=:memory:`, the same rule as the site's "Try it" links (`tryIt` in `docs/site.json`). Rebuild its
  editor bundle with `tools/playground-editor/build.sh`, never by hand.
- `samples/` and `PerformanceProfiler` are examples and a profiling harness, not shipped.

## Rules

- Keep the library small and an ADO.NET helper, not an ORM; justify any new package dependency.
- Keep trimming/AOT annotations correct: reflection-based APIs carry `[RequiresUnreferencedCode]` and
  `[RequiresDynamicCode]`; generated mappers stay AOT-safe.
- Say how a change behaves on each provider (SQL Server, SQLite, Oracle, MySQL, PostgreSQL); keep allocations and
  reflection out of the per-row mapping path.
