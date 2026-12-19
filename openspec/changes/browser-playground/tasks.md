## 1. Spike

- [x] 1.1 Blazor WebAssembly app with Roslyn, the generator and Microsoft.Data.Sqlite on the repository's SDK; find
      what SQLite needs on WebAssembly (`wasm-tools`, `NativeFileReference` from the `SQLite` package)
- [x] 1.2 Publish, serve and run the QUICKSTART example in a browser (headless Chromium): output as on the page

## 2. Playground

- [x] 2.1 Tests first (`PlaygroundTests`): share-link encoding and decoding, broken and unknown links; sample names
      from page and heading; samples equal to the blocks `DocumentationSnippetTests` runs
- [x] 2.2 `Net.Code.ADONet.Playground` (Blazor WebAssembly, not packed) in the solution: `Samples`, `PlaygroundLink`
- [x] 2.3 Tests first: every sample compiles without diagnostics with the embedded references and prints what its
      page says; CS0029 at its line and column; ADONET003 as a warning that still compiles; ADONET002; the generated
      mapper runs; an exception with the output before it
- [x] 2.4 `SnippetCompiler` (embedded reference assemblies, generator, analyzer) and `SnippetRunner`
- [x] 2.5 Trimming: one list for the references and the trimmer roots; the library without its SqlClient extensions;
      SqlClient and its dependencies trimmable; invariant globalization; no satellite assemblies
- [x] 2.6 Editor bundle: `tools/playground-editor/` (CodeMirror 6 with the C# legacy mode, pinned, MIT licences
      checked), `PlaygroundEditorBundleTests`
- [x] 2.7 Page: editor, sample list, Run and Ctrl+Enter, output, exception, diagnostics as markers and list,
      compile after a pause in typing, share links, theme and header of the site
- [x] 2.8 Without `wasm-tools`: build passes with no warnings, publish fails with a message naming the workload

## 3. Site

- [x] 3.1 Tests first: the site's "Try it" links are exactly the samples, and each opens its sample
- [x] 3.2 "Try it" link in the code block renderer; style in `site.css`
- [x] 3.3 `tools/build-site.sh`; Playground tab and optional folder in `docs/site.json`
- [x] 3.4 `.github/workflows/pages.yml`: playground tests, `wasm-tools`, `tools/build-site.sh`

## 4. Docs

- [x] 4.1 README, `docs/index.md` and `docs/QUICKSTART.md` mention the playground; `docs/RELEASE_NOTES.md` (8.0.0)
- [x] 4.2 Remove the backlog entry
- [x] 4.3 Repository rules: `AGENTS.md` and `openspec/config.yaml` (site build script, playground, workload)

## 5. Checks

- [x] 5.1 In a browser (headless Chromium, the site served under `/yadal/`): every sample runs and prints what its page says; a share
      link with ADONET003 shows the marker and the list; an error while typing shows without Run; a "Try it" link
      opens its sample; Ctrl+Enter runs an edit and the address holds it
- [x] 5.2 Offline after load, keyboard only, and a real (non-headless) browser on desktop and mobile widths
- [x] 5.3 CI: `pages.yml` green on GitHub (workload install on the runner) and the playground live on GitHub Pages
- [x] 5.4 `dotnet build Net.Code.ADONet.sln` with no warnings; `dotnet test` on `Net.Code.ADONet.Tests.Unit` and
      `Net.Code.ADONet.SourceGenerators.Tests`; `openspec validate --all`
