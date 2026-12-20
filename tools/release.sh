#!/usr/bin/env bash
# Releases a version: the one explicit release step (RELEASING.md). Run it from the repository root on master, with
# nothing to commit and nothing to pull. It sets the version, turns "## Unreleased" in docs/RELEASE_NOTES.md into the
# version and today's date (links to #unreleased follow), builds and tests, commits, tags v<version> and pushes master
# and the tag together. The push to master deploys the site with the release notes; the tag starts release.yml, which
# publishes to nuget.org and, once nuget.org serves the version, deploys the site again to show it. Usage:
#
#   tools/release.sh <version>        for example: tools/release.sh 1.2.0 or tools/release.sh 2.0.0-preview.1
set -euo pipefail

die() { echo "release: $*" >&2; exit 1; }
version="${1:-}"
[[ "$version" =~ ^[0-9]+\.[0-9]+\.[0-9]+(-[0-9A-Za-z.]+)?$ ]] || die "usage: tools/release.sh <version>, such as 1.2.0"

# This repository: the solution, the project that carries the version, the tests, and how the version is set.
solution=Net.Code.ADONet.sln
version_project=Net.Code.ADONet/Net.Code.ADONet.csproj
tests=(Net.Code.ADONet.Tests.Unit Net.Code.ADONet.SourceGenerators.Tests)
set_version() {
  perl -pi -e "s|<Version>[^<]*</Version>|<Version>$1</Version>|" Net.Code.ADONet/Net.Code.ADONet.csproj
}

notes=docs/RELEASE_NOTES.md
[ "$(git branch --show-current)" = master ] || die "release from master."
[ -z "$(git status --porcelain)" ] || die "the working tree has changes: commit or remove them first."
git fetch -q origin master --tags
[ "$(git rev-parse HEAD)" = "$(git rev-parse origin/master)" ] || die "master differs from origin/master: pull or push first."
! git rev-parse -q --verify "refs/tags/v$version" >/dev/null || die "tag v$version exists."
grep -q '^## Unreleased' "$notes" || die "$notes has no '## Unreleased' section with the changes to release."

set_version "$version"
actual=$(dotnet msbuild "$version_project" -getProperty:Version)
[ "$actual" = "$version" ] || die "the version is $actual after setting $version."

# The heading's id on the site and on GitHub: the version without dots (1.2.0 -> 120, 1.2.0-rc.1 -> 120-rc1).
anchor=$(printf '%s' "$version" | tr 'A-Z' 'a-z' | tr -cd 'a-z0-9-')
perl -0pi -e "s/^## Unreleased(\r?\n)/## $version\$1\$1Released $(date +%Y-%m-%d).\$1/m" "$notes"
grep -rl --include='*.md' 'RELEASE_NOTES.md#unreleased' docs | xargs -r perl -pi -e "s/RELEASE_NOTES\.md#unreleased/RELEASE_NOTES.md#$anchor/g"

dotnet build "$solution" -c Release
for project in "${tests[@]}"; do dotnet test "$project" -c Release --no-build; done

git add -A
git commit -q -m "Release $version"
git tag -a "v$version" -m "Release $version"
git push --atomic origin master "v$version"
echo "Released $version: the Release workflow publishes it to nuget.org and then updates the site."
