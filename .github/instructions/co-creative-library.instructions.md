---
description: Rules for every co-creative .NET library repository (delivery, release, versioning and NuGet, documentation site, code style, tests, the library kit)
applyTo: "**"
---

# Library repository

This repository is a .NET library published to nuget.org. The shared parts (workflows, build properties, the
documentation site builder, release) come from the **library kit** (`co-creative/library-kit`), run as
`dnx CoCreative.LibraryKit -- <command>` (the `kit` tool; the co-creative feed is in `nuget.config`). The rules
below hold in every library; the repository's own rules add to them.

## Delivery

- `.co-creative.yml` says `delivery: push`: no branches and no pull requests. Commit on the default branch and push
  it. Run the tests before every push; a red CI run is yours to fix first, with a new commit.
- The one exception: **Dependabot** opens pull requests for NuGet updates, and `dependabot-merge.yml`
  merges the minor and patch ones once CI is green. A major update waits for the user: never merge it without their
  approval. Don't open other pull requests.
- Every push to the default branch runs CI (`ci.yml`) and deploys the documentation site and the playground
  (`pages.yml`).

## Release

- A release is a separate, explicit step, **only when the user asks for it**: `kit release <version>`
  (`RELEASING.md`). It sets `<Version>` in `Directory.Build.props`, turns `## Unreleased` in
  `docs/RELEASE_NOTES.md` into the version and date, builds and tests, commits, tags `v<version>` and pushes. The
  tag starts `release.yml`, which publishes to nuget.org (trusted publishing, environment `release`) and deploys the
  site again once nuget.org serves the version.
- Never push a `v*` tag, run `release.yml` or publish a package any other way.
- Between releases, record every change users notice under `## Unreleased` at the top of `docs/RELEASE_NOTES.md`,
  in the commit that makes it.

## Versioning and packages

- Semantic versioning. Previews are `-preview.N`. A breaking change to the public API needs a major version and a
  `docs/MIGRATING_TO_<N>.md` page. Package validation compares against the previous release.
- The version lives only in `<Version>` in `Directory.Build.props`; `kit release` changes it.
- Package metadata, SourceLink, symbols and the package README come from `build/Kit.props`; don't repeat them in a
  project file.

## Shared files

- Files that start with a "managed by library-kit" header (`build/Kit.props`, `build/Kit.targets`, `.editorconfig`,
  the kit's block in `.gitattributes`, `nuget.config`, `global.json`, the workflows `ci.yml`, `pages.yml`,
  `release.yml` and `dependabot-merge.yml`, `.github/dependabot.yml`, `RELEASING.md`, `.co-creative.yml`) are written
  by `kit sync`. **Never edit them here**: change the template in `co-creative/library-kit` and release the kit.
- What only this repository needs stays in files the kit doesn't manage: `kit.json` (its settings for the kit),
  `tools/ci-extra.sh` (extra CI and release checks), `tools/site-extras.sh <output>` (extra site output, with the
  folders it writes under `site.keep` in `kit.json`), other workflows of its own, and its lines after the kit's
  block in `.gitattributes`.
- `AGENTS.md` and `CLAUDE.md` are compiled by `apm compile`: edit `.apm/instructions/<repo>.instructions.md`, or the
  harness for shared rules.
- `kit check` runs in CI with the latest kit and fails on drift: a managed file that differs, an older harness tag,
  a missing site page or a leftover old URL. The fix is `kit update` (sync, harness update, `apm install`,
  `apm compile`), then the tests, then a push.

## Documentation site

- `docs/` is the site for users of the package, built by `kit site` (the repository's `*.Site` host on
  `CoCreative.DocSite`) and published under `/<repo>/` on co-creative.github.io. Every page is listed in
  `docs/site.json` or matches an `unlisted` pattern; a broken link or anchor fails the build.
- Tabs: Get started, Guide, Reference, Playground (a repository may add its own). Get started holds `index.md`,
  `INSTALL.md`, `QUICKSTART.md` and `FOR_AGENTS.md`; Reference ends with `RELEASE_NOTES.md` and `README.md` ("All
  pages"). The site also publishes `llms.txt` and the agent skill.
- Never write the package version by hand in `docs/`: write `{{version}}`, which the site build replaces with the
  latest version on nuget.org.
- The playground (Blazor WebAssembly, under `/playground/`) uses the site's stylesheet and script, and the site
  build fills its header; don't give it a header of its own.

## Code and tests

- C# at the level set by `build/Kit.props` and `.editorconfig`: nullable, latest analyzers, code style enforced in
  the build, XML docs on every public member, warnings as errors in CI, `dotnet format` clean. Suppress a warning
  only with a justification next to it.
- Tests use **TUnit** on Microsoft.Testing.Platform; package versions are central (`Directory.Packages.props`).
  Every behaviour change gets a test.
