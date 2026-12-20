## Context

The five repositories each have a copy of the same site builder (`SiteLayout.cs` is identical apart from the
namespace) and a Blazor WebAssembly playground published under `playground/`. The playground's page is a static
`index.html` plus the Blazor app; its header was markup in `App.razor`. See proposal.md for why.

## Goals / Non-Goals

**Goals:**
- One source for the menu: the site's `Theme/header.html` and `docs/site.json`.
- The same workflows, scripts and release steps in the five repositories.

**Non-Goals:**
- Sharing the site builder as a package or submodule.
- Changing the playgrounds' own controls, apart from what sat in the header.

## Decisions

- The site build fills the playground's header, rather than copying the markup into `App.razor` and testing that it
  matches: the menu cannot drift, and a new tab needs no playground change. The header is static HTML before the
  Blazor app, so it shows before the runtime loads.
- Markers (`<!-- site:header -->` … `<!-- /site:header -->`) instead of a template variable: the published
  `index.html` stays a valid page with a fallback header when the playground runs on its own, and a second build
  replaces the header again.
- The build fills the header for every tab whose URL is a folder of the site (`playground/`), with that tab current;
  the folder is kept with `--keep`. A missing folder is left to the link check; a page without the markers is an
  error.
- The playground loads the site's `site.js` for the theme toggle and the search instead of its own theme code: one
  behaviour, one place. `site.js` only acts on the site's classes, and the drawer button is hidden on
  `body.layout-playground`.
- Workflows are generated from one template, with each repository's extra checks as steps, and pin actions to commits
  as netpdf already did.
- A tag-triggered `release.yml` with environment `release` for every repository (the model graph, netpdf and
  diff-match-patch already used), rather than keeping manual runs: a release is a reviewed commit plus a tag, and the
  tag check stops a mismatched version.

### Release is one explicit step; the site shows what nuget.org serves

Work goes straight to `master`, and every push deploys the site, so the site must never claim a version that isn't
published yet. Rather than writing the version into the docs at release time, `tools/build-site.sh` asks nuget.org for
the latest version and the site builder shows it next to the title and puts it in place of `{{version}}`. Unreleased
changes are visible in the release notes under `## Unreleased` and nowhere else. `tools/release.sh` is the one release
step: it dates the release notes, sets the version, tests, tags and pushes; `release.yml` publishes and then, once
nuget.org serves the version (minutes; up to an hour for a new package ID), starts `pages.yml` again. Alternative
considered: the version from the project file. Rejected: between a version bump and its publication the site would
advertise a package that can't be installed.

## Risks / Trade-offs

- [The site's script runs in the playground] → it only binds to the site's elements; class names in the playground
  that clashed with the site's were renamed.
- [A playground run on its own shows only the fallback header] → accepted; the playground is meant to be used on the
  published site.
- [The first tagged release fails at the NuGet login until nuget.org names `release.yml` and environment `release`] →
  `RELEASING.md` lists the setup; nothing is published by a failing run.
