## Why

The playground's menu is written by hand in its page and has drifted from the documentation site's menu: it has its
own copy of the header, with GitHub and NuGet as text tabs instead of the site's icons, and no search. The five jhgbrt
libraries (graph, netcsv, netpdf, yadal, diff-match-patch) also build, publish their sites and release in different
ways; this repository used a workflow run by hand (`buildtestpublish.yml`, environment `production`, the nuget.org
user in the file), and a CI workflow `buildandtest.yml` on every branch.

## What Changes

- The site build (Net.Code.ADONet.Site) gives the playground the site's header: the header and the search dialog move
  from `Theme/layout.html` into `Theme/header.html`, and after the pages are written the build replaces the block
  between `<!-- site:header -->` and `<!-- /site:header -->` in the playground's `index.html` with that header, the
  Playground tab marked current. A playground without the block fails the build.
- The playground (Net.Code.ADONet.Playground) drops its hand-written header and its own theme toggle, loads the site's
  stylesheet and script (`../assets/site.css`, `site.js`), which bring the theme toggle and the search, and keeps a
  minimal fallback header for running it on its own.
- The workflows are the same in the five repositories: `ci.yml` (build, test, pack, packages kept as an artifact),
  `pages.yml` (`tools/build-site.sh`), `release.yml` (on a `v*` tag, environment `release`, trusted publishing), the
  .NET SDK from `global.json`, and the actions pinned to the same commits. Each repository keeps its own extra checks
  as steps.
- `RELEASING.md` describes the same setup and steps in every repository.
- **BREAKING (process)**: releases are made by pushing a tag, no longer by running a workflow by hand. The nuget.org
  trusted-publishing policy must name `release.yml` and environment `release` before the next release.

## Capabilities

### New Capabilities
- `package-release`: publishing to nuget.org on a version tag, with trusted publishing.

### Modified Capabilities
- `playground`: adds the requirement that the playground shows the site's header.

## Impact

- Code: `Net.Code.ADONet.Site` (`SiteLayout`, `SiteBuilder`, `Theme/`), `Net.Code.ADONet.Playground` (`App.razor`,
  `wwwroot/`). No change to the library or its public API.
- Docs site: the playground's menu is the site's; nothing changes on the documentation pages.
- Build and release: `.github/workflows/`, `tools/build-site.sh`, `global.json`, `RELEASING.md`.
- Non-goals: no change to the documentation's content or navigation, no shared package for the site builder (each
  repository keeps its copy, kept identical).
