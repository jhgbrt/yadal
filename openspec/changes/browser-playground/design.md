## Context

The pattern is netpdf's playground (`Net.Code.Pdf.Playground`, changes `browser-playground` and `playground-editor`):
a Blazor WebAssembly app with `<base href="./">`, the site's stylesheet, samples as embedded resources taken from the
repository, state in the query string (deflate + base64url), a CodeMirror 6 editor vendored under `wwwroot/lib`, and
`tools/build-site.sh`, which publishes the app into `<output>/playground` and runs the site build with
`--keep playground`; `docs/site.json` lists it as a tab and an optional folder. graph's playground is the same idea,
published from the workflow with a base-href rewrite; netpdf's relative base href is the later and simpler form, so
this change follows netpdf.

yadal's playground differs in what it runs: Roslyn compiling the reader's C#, with the library's own generator and
analyzer, then the compiled program against SQLite. That raised one risk, retired by a spike first.

## Spike

A Blazor WebAssembly app on the repository's SDK (11.0.1xx), with Microsoft.CodeAnalysis.CSharp 5.0.0,
Microsoft.Data.Sqlite 11.0.1 and the generator project referenced as a library, compiled and ran the QUICKSTART
example in a headless Chromium: output identical to the docs, first compile 3.3 s, run 0.1 s. What it took:

- **SQLite.** Microsoft.Data.Sqlite 11 uses SQLitePCLRaw 3.0.5, whose `SQLite` package adds
  `runtimes/browser-wasm/nativeassets/net9.0/e_sqlite3.a` as a `NativeFileReference` for `browser-wasm`. Only the
  `wasm-tools` workload links it (emscripten); with it, the publish relinks `dotnet.native.wasm` automatically, no
  `WasmBuildNative` needed. It warns WASM0001 for SQLitePCLRaw's varargs imports (`sqlite3_config`,
  `sqlite3_db_config`), which Microsoft.Data.Sqlite never calls; suppressed.
- **Roslyn.** Works on the browser's single thread with `concurrentBuild: false` and `concurrentAnalysis: false`,
  and the analyzer driver awaited, not blocked on. The compiler needs reference assemblies as PE files, which the
  browser doesn't have (the app's own assemblies are Webcil and trimmed), so the playground embeds them (below).
- **Running.** `AssemblyLoadContext.LoadFromStream` of the emitted image and `EntryPoint.Invoke`, the console
  redirected, as `DocumentationSnippetTests.Run` does; the entry point's task is awaited.

## Decisions

- **Reference assemblies embedded in the playground assembly.** An MSBuild target picks them from `@(ReferencePath)`
  (the framework's reference pack, the library, Microsoft.Data.Sqlite, SQLitePCLRaw.core,
  Microsoft.Extensions.Logging.Abstractions) and embeds them as `refs/*.dll`, so they always match the build. Fetching
  them as static files would also work but adds requests and a `.dll` download that some networks block.
- **One list for compiling and running, and trimming on.** Untrimmed, the app was 57 MB. Trimmed with a free
  reference set, code that compiles could fail at run time with a missing method or assembly. So one item list,
  `PlaygroundAssembly`, names what the reader's code can use; it is both the embedded reference set and the trimmer's
  roots (plus `System.Private.CoreLib`). A few facades (`netstandard`, `System.Data`, `System.Runtime.Extensions`,
  `System.Threading.Tasks`, `System.Transactions`) are embedded for the compiler only: they hold type forwards, and
  compiled code references the assembly a type lives in, which is in the list. The library is rooted by a descriptor that keeps the `Net.Code.ADONet`
  namespace but not `Net.Code.ADONet.Extensions.SqlClient`, and Microsoft.Data.SqlClient and its dependencies are
  marked trimmable, so they are dropped: they can't run in a browser. The embedded reference of the library still
  declares those extensions; a call that needs no SqlClient type (`db.BulkCopy(items)`) compiles and then fails with
  `MissingMethodException`. They need SQL Server anyway. Result: 31 MB, 11.5 MB gzip-compressed.
- **Samples are the examples the tests run.** The playground embeds `docs/*.md` and takes each C# block that is not a
  `fragment` and states its output: the blocks `DocumentationSnippetTests` runs, which all run on an in-memory SQLite
  database. A test checks that the two sets are equal, and compiles and runs every sample with the playground's own
  references, comparing the output with the page. A sample's name is the page and the heading above it
  (`reading/into-your-own-type`), so share links survive examples being added elsewhere.
- **Compile while typing, run on request** (a deviation from netpdf, which renders on every pause). A warm compile
  takes 50–500 ms on the page's thread, so after a 600 ms pause in typing the playground compiles and shows errors
  and warnings; it runs only on Run or Ctrl+Enter, and once when a page or sample opens, because running executes the
  reader's code and replaces the output they may be reading.
- **Invariant culture, no ICU data** (deviation: netpdf loads all culture data). The examples print in the invariant
  culture, as the tests check them; `InvariantGlobalization` saves the ICU download. Roslyn's satellite assemblies
  are left out (`SatelliteResourceLanguages=en`).
- **Editor: CodeMirror 6 with the C# mode of `@codemirror/legacy-modes`.** Same packaging as netpdf
  (`tools/playground-editor/`, pinned `package.json` and lock file, esbuild, the bundle and `LICENSES.txt`
  committed, a test for versions and licences). No Lezer grammar exists for C#; the stream mode highlights well
  enough. No completion or language service in this change. Diagnostics go to the editor as markers and to a list
  under it.
- **"Try it" links built by the site.** The site's code block renderer adds a link to C# blocks that are not
  `fragment` and use `Data Source=:memory:`; the link carries the code as `?code=` (the playground's share-link
  format), and the playground selects the sample whose code it is. A test checks that the linked blocks are exactly the
  samples and that each link opens its sample. Duplicating the 15-line encoder in the site is cheaper than a shared
  project.
- **The workload is needed to publish, not to build.** Without `wasm-tools`, a target removes the
  `NativeFileReference` (so `dotnet build` of the solution passes with no warnings on any machine and in the
  existing CI), and a publish fails with a message naming the workload. `pages.yml` installs the workload before
  `tools/build-site.sh`.

## Risks / Trade-offs

- [First load about 11.5 MB compressed, a few seconds] → Only for people who open the playground; cached after; the
  page says what is loading. The compressed figure assumes the server compresses responses, as netpdf's playground
  relies on GitHub Pages to do (`CompressionEnabled=false`: Pages never serves `.br` or `.gz` files); uncompressed it
  is about 31 MB.
- [The reader's code runs on the page's thread] → An endless loop or a long query hangs the tab; the reader reloads.
  Documented in the spec; no cancellation (WebAssembly threads would need cross-origin isolation headers that GitHub
  Pages can't set).
- [Code that compiles can still miss something at run time] → Only for framework APIs outside `PlaygroundAssembly`'s
  closure that the trimmer removed; the samples are tested in the browser (tasks) and the list is easy to extend.
- [The e_sqlite3 archive is built for net9.0's emscripten] → It links and runs with .NET 11's toolchain today; a
  future SDK could break the link. The publish would fail in `pages.yml`, not silently.
- [Workload install on the maintainer's machine] → Needs an elevated `dotnet workload install wasm-tools` once when
  .NET is installed for all users.

## Migration Plan

Additive. The site gains `/playground/`; nothing else moves.

## Open Questions

- None.
