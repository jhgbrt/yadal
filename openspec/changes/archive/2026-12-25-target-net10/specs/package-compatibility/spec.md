## MODIFIED Requirements

### Requirement: Supported target frameworks
The `Net.Code.ADONet` package SHALL target `net10.0` and SHALL NOT include a `net8.0` or `netstandard` target. The source generator package SHALL keep targeting `netstandard2.0`, as Roslyn requires.

#### Scenario: Package contents
- **WHEN** the 8.0 `Net.Code.ADONet` package is inspected
- **THEN** it contains `lib/net10.0` and no other `lib` folder
