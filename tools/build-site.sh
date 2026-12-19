#!/usr/bin/env bash
# Builds the documentation site: publishes the playground (specs/playground) into <output>/playground, then builds the
# pages from docs/ with Net.Code.ADONet.Site, which checks every link, including the links into the playground. Fails
# when the publish or a link fails. Publishing the playground needs the wasm-tools workload (it links SQLite):
# dotnet workload install wasm-tools. Usage, from the repository root:
#
#   tools/build-site.sh [output folder, default _site]
set -euo pipefail

output="${1:-_site}"
mkdir -p "$output"

# The playground: the Blazor WebAssembly app, published into <output>/playground. Its base href is relative, so it
# works under any path.
publish=$(mktemp -d)
dotnet publish Net.Code.ADONet.Playground/Net.Code.ADONet.Playground.csproj -c Release -v q -nologo --output "$publish"
rm -rf "$output/playground"
mv "$publish/wwwroot" "$output/playground"
rm -rf "$publish"

dotnet run --project Net.Code.ADONet.Site/Net.Code.ADONet.Site.csproj -c Release -- docs "$output" --keep playground
