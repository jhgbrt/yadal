# Playground editor bundle

The playground's code editor is [CodeMirror 6](https://codemirror.net/) (MIT) with the C# mode of
`@codemirror/legacy-modes` (MIT). It is vendored as one prebuilt ES module, committed with the licences of the
packages in it:

- `Net.Code.ADONet.Playground/wwwroot/lib/codemirror/editor.js`: the minified bundle. Its first comment names every
  package in it with its version.
- `Net.Code.ADONet.Playground/wwwroot/lib/codemirror/LICENSES.txt`: the licence of each of those packages.

Because the bundle is committed, building, testing and publishing the playground (`dotnet build`, CI,
`kit site`) need no Node.js. Nothing is loaded from a CDN, so the playground keeps working offline once it
has loaded.

## What is here

- `package.json`: the packages, at exact versions; `package-lock.json` pins every transitive package.
- `src/editor.js`: the entry point, re-exporting the CodeMirror API that `wwwroot/js/editor.js` uses. Add an export
  here when the playground needs more.
- `build.mjs`: runs esbuild (MIT, a build tool only, never in the bundle), writes the bundle and `LICENSES.txt`, and
  fails when a bundled package isn't MIT-licensed.
- `build.sh`: `npm ci`, then `node build.mjs`. Runs in bash on Linux, macOS and Git Bash on Windows.

## Rebuild

With Node.js 20 or later:

```sh
tools/playground-editor/build.sh
```

Commit the changed `editor.js` and `LICENSES.txt`.

## Upgrade a package

1. Check the licence of the new version and of every package it brings in (`npm view <package>@<version> license`):
   only MIT is accepted (`build.mjs` checks the bundled ones).
2. Set the exact version in `package.json`, then `npm install` in this folder to update `package-lock.json`.
3. Run `build.sh`, try the playground (below), and commit `package.json`, `package-lock.json`, `editor.js` and
   `LICENSES.txt` together. `PlaygroundEditorBundleTests` checks that the versions in the bundle match
   `package.json` and `package-lock.json`.

## Try the playground locally

Publishing the playground needs the wasm-tools workload, which links SQLite into the WebAssembly runtime
(`dotnet workload install wasm-tools`, from an elevated prompt when .NET is installed for all users). Then
`dotnet dnx CoCreative.LibraryKit -- site _site` (writes `_site/`; see `RELEASING.md` for the feed credentials), serve that folder with any static file server, such as
`python -m http.server 8080 --directory _site`, and open `http://localhost:8080/playground/`.

Without the workload the playground still builds (so the solution builds anywhere), but SQLite is missing when it
runs, and `dotnet publish` fails with a message that names the workload.
