## Why

The co-creative .NET libraries (netcsv, netgraph, netdocs, netdiff and this one) each had their own copy of the build
properties, the site builder, the workflows and the release script, and they drifted. The shared library kit
(`co-creative/library-kit`: the `kit` tool and the `CoCreative.DocSite` package) now holds those parts, and `kit check`
in CI fails when a library drifts from it. This repository also moved from `jhgbrt/yadal` to `co-creative/netdata`.

## What Changes

- **Build.** The version is only in `Directory.Build.props`; `build/Kit.props` and `build/Kit.targets` (written by
  `kit sync`) give the shared settings; package versions are central. Code style is at the kit's level: no warnings,
  `dotnet format` clean, and XML documentation on the public API.
- **Tests.** TUnit on Microsoft.Testing.Platform instead of xUnit, the integration tests included, with the same tests.
- **Site.** `Net.Code.ADONet.Site` is a host on `CoCreative.DocSite`. The builder, the llms files, the agent skill
  writer and the theme of this repository are gone; `docs/site.json` carries what they hard-coded.
- **Workflows and release.** `kit.json` and `kit sync`; `integration.yml` stays this repository's own. `kit release`
  replaces `tools/release.sh`, `kit site` replaces `tools/build-site.sh`; the Azure Pipelines files are gone.
- **Agents.** `apm.yml` takes the harness package `co-creative-library`; `AGENTS.md` is compiled from it and
  `.apm/instructions/`.
- **Repository.** Links point to `co-creative/netdata`. The Claude plugin has no version of its own any more, so every
  commit is an update (`kit release` sets one version, the package's).

Not changed: the public API, the package ID `Net.Code.ADONet`, the namespaces, the package's target, and the skill name
`yadal`, which users have installed.

## Impact

- Users: the new repository and site addresses (`## Unreleased` in `docs/RELEASE_NOTES.md`). No API change.
- Maintainers: restoring the site host needs the co-creative feed (`RELEASING.md`, "Setup"); releases are
  `kit release <version>`; shared files change in the kit, not here.
