#!/usr/bin/env bash
# Rebuilds the playground's vendored CodeMirror bundle: installs the pinned packages from package-lock.json, then
# writes Net.Code.ADONet.Playground/wwwroot/lib/codemirror/editor.js and LICENSES.txt (build.mjs). Needs Node.js 20 or
# later; runs in bash on Linux, macOS and Git Bash on Windows. Usage, from anywhere: tools/playground-editor/build.sh
set -euo pipefail

cd "$(dirname "$0")"
npm ci --no-audit --no-fund
node build.mjs
