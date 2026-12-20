# Releasing

For maintainers. `Net.Code.ADONet` is published to nuget.org by the `release` workflow
(`.github/workflows/release.yml`) when a version tag is pushed, and the tag is pushed by one explicit step:
`tools/release.sh`. Work goes straight to `master`, without branches or pull requests; every push to `master` runs CI
and deploys the documentation site and the playground. The five jhgbrt libraries (graph, netcsv, netpdf, yadal,
diff-match-patch) build and release the same way.

## Setup (done)

Redo only when an account or the repository changes.

1. nuget.org *Trusted Publishing* policy for `Net.Code.ADONet`: owner `jhgbrt`, repository `yadal`, workflow file
   `release.yml`, environment `release`.
2. GitHub environment `release` with the secret `NUGET_USER`: the nuget.org profile name, not the email address.
3. *Settings > Pages > Source*: *GitHub Actions*, for the documentation site.

## Between releases

Every change that users notice goes under `## Unreleased` at the top of the release notes (`docs/RELEASE_NOTES.md`),
in the commit that makes it. Link to that section as `RELEASE_NOTES.md#unreleased`. The site shows the latest version
on nuget.org next to its title and in place of `{{version}}` in the pages (such as the install snippets), so the
documentation never names a version by hand.

## Release a version

On `master`, with nothing to commit and nothing to pull:

```bash
bash tools/release.sh 8.0.0
```

The script sets the version (`Version` in `Net.Code.ADONet/Net.Code.ADONet.csproj`), turns the `Unreleased` section
into the 8.0.0 section with today's date (links to `#unreleased` follow), builds and runs the tests, commits "Release
8.0.0", tags `v8.0.0` and pushes `master` and the tag together. A version already on nuget.org can't be published
again.

Then, without anything else to do:

1. The push to `master` deploys the site with the release notes.
2. The tag starts the `release` workflow. It fails without publishing anything when the tag doesn't match the version
   or when a test fails. Otherwise it pushes each `.nupkg` with its `.snupkg` (a re-run skips the files already on
   nuget.org), waits until nuget.org serves the version (a few minutes; a new package ID up to an hour), and deploys
   the site again, which then shows the new version.

nuget.org packages can't be deleted. To withdraw a version, unlist it on nuget.org and release a fixed version.
