## 1. SQL lexer

- [x] 1.1 Unit tests first (source generator test project): strings (`''`, `E'…'`, `$$…$$`), quoted identifiers,
      comments, `@name`, `:name`, and every exclusion in the spec (`@@x`, `::`, `:=`, slices, `DECLARE @x`, `SET @x`,
      `@x :=`, `INTO @x`, `EXEC p @arg = @value`)
- [x] 1.2 Implement the lexer (internal, in `Net.Code.ADONet.SourceGenerators`)
- [x] 1.3 Unit tests first, then the select list step: `DISTINCT`, `TOP (n)`, aliases with and without `AS`, dotted
      names, quoted names, nested parentheses and subqueries, bail-outs (`WITH`, `*`, `t.*`, unnamed items, several
      statements)

## 2. Analyzer

- [x] 2.1 Source generator tests first for chain collection: single expression, every `WithParameter` overload,
      `WithParameters` with anonymous, struct, sealed and unsealed types, chains split over statements (silent)
- [x] 2.2 Implement the analyzer skeleton (compilation start, symbol resolution, chain collection, concurrent
      execution, generated code skipped)
- [x] 2.3 Tests first, then ADONET003 with the spec scenarios
- [x] 2.4 Tests first, then ADONET004 with the spec scenarios, including silence when the SQL has `?`
- [x] 2.5 Tests first, then ADONET005, reusing the generator's column naming (D5), with the spec scenarios
- [x] 2.6 Add the three rules to `AnalyzerReleases.Unshipped.md`
- [x] 2.7 Run the analyzer over the unit and integration test projects and the docs snippets; fix or suppress (with a
      comment) every report, and turn any false positive into a test and an exclusion

## 3. Docs

- [x] 3.1 New `docs/ANALYZERS.md`: ADONET001–005, with an example and the fix for each; add it to `docs/site.json`;
      link it from `SOURCE_GENERATOR.md`
- [x] 3.2 `RELEASE_NOTES.md` (8.0.0): the new warnings, and how to suppress them
- [x] 3.3 `DocumentationSnippetTests` pass (snippets that show a diagnostic on purpose are `csharp fragment`)

## 4. Validate and archive

- [ ] 4.1 `dotnet build` on `Net.Code.ADONet.sln`
- [ ] 4.2 `dotnet test` on `Net.Code.ADONet.Tests.Unit` and `Net.Code.ADONet.SourceGenerators.Tests`
- [ ] 4.3 `openspec validate --all`; archive this change in the pull request that completes it
