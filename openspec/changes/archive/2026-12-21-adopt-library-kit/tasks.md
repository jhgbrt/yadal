## 1. Build and tests

- [x] 1.1 Version in `Directory.Build.props`, shared settings from the kit, central package versions
- [x] 1.2 Code style: `CI=true dotnet build -c Release` without warnings, `dotnet format` clean, no public API change
- [x] 1.3 TUnit: 767 unit, 324 source generator and 231 integration tests, method for method
- [x] 1.4 The 11 tests of the old site builder removed: `CoCreative.DocSite` has them (756 unit tests remain)

## 2. Site, workflows and repository

- [x] 2.1 Site host on `CoCreative.DocSite`; `SKILL.md` and `AgentGuide.md` differ only in their links
- [x] 2.2 `kit.json`, `kit sync`; `integration.yml` runs the TUnit tests with a TRX report
- [x] 2.3 Old scripts and pipelines removed; every link points to `co-creative/netdata`; release notes
- [x] 2.4 Harness package, `.apm/instructions/`, compiled `AGENTS.md`

## 3. Verify

- [x] 3.1 Build, format and tests; `kit check`: aligned
