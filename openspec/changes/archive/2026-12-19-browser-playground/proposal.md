## Why

The documentation shows what the library does with examples that the tests compile and run, but a reader who wants to
change one has to create a project, add two packages and run it. The source generator and the ADONET analyzer
warnings are the parts of 8.0 that are hardest to explain in prose: they show best when you type and see them react.
The sibling libraries (netpdf, graph) have a browser playground on their documentation sites; yadal can have one too,
with Roslyn, the generator and SQLite all running in the browser.

## What Changes

- A new Blazor WebAssembly project, `Net.Code.ADONet.Playground` (not packed), published to `/playground/` on the
  documentation site. The reader edits a C# console program; the playground compiles it in the browser with Roslyn,
  the mapping source generator and the SQL analyzer, shows errors and the ADONET001–005 warnings at their lines while
  the reader types, and on Run (or Ctrl+Enter) runs it against an in-memory SQLite database (Microsoft.Data.Sqlite on
  WebAssembly) and shows the console output, which includes the text of a command recording where the code prints it.
- Its samples are the runnable C# examples of the documentation pages: the blocks that `DocumentationSnippetTests`
  runs. Share links keep the sample, or the edited code, in the address.
- The site gets a Playground tab, and each runnable C# example on the site gets a "Try it" link that opens it in the
  playground. `tools/build-site.sh` builds the site with the playground; `.github/workflows/pages.yml` runs it, with
  the `wasm-tools` workload, which links SQLite into the WebAssembly runtime.

Not a library change: no public API change, no change to the package, the generator or the analyzer, no new package
dependency of `Net.Code.ADONet`. Binary compatible (nothing in the package changes). Providers: the playground uses
SQLite only; the docs examples it runs are the ones that already run on SQLite. Trimming/AOT: unchanged for the
library; the playground itself is trimmed with the library's API kept whole (design).

**Non-goals:** completion, hover or code fixes in the editor; other databases than SQLite; packages other than the
library, Microsoft.Data.Sqlite and part of the framework; stopping an endless loop (the code runs on the page's only
thread); a SQL-only variant (rejected earlier: it shows too little of the library).

## Capabilities

### New Capabilities

- `playground`: the browser playground on the documentation site, its samples, share links and the site's "Try it"
  links.

### Modified Capabilities

None (the documentation site has no spec yet; the requirements for its playground tab and "Try it" links are in
`playground`).

## Impact

- New `Net.Code.ADONet.Playground/` in `Net.Code.ADONet.sln`; tests in `Net.Code.ADONet.Tests.Unit/Playground/`
  (the unit test project references the playground).
- `Net.Code.ADONet.Site`: the code block renderer adds the "Try it" link; `site.css` styles it.
- `tools/build-site.sh` (new), `tools/playground-editor/` (the vendored CodeMirror bundle, as in netpdf),
  `.github/workflows/pages.yml` (workload, playground tests, build script), `docs/site.json` (tab, optional folder),
  README, `docs/index.md`, `docs/QUICKSTART.md`, `docs/RELEASE_NOTES.md` (8.0.0).
- Building the solution needs no workload; publishing the playground does. A maintainer who builds the site locally
  installs `wasm-tools` once (elevated when .NET is installed for all users).
- Site size: about 31 MB of files under `/playground/`, about 11.5 MB gzip-compressed on first load, cached after it;
  downloaded only by people who open the playground.
