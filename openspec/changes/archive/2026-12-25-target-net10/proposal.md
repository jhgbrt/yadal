## Why

.NET 8 and 9 are out of support since November 2026. `Microsoft.Data.SqlClient` 8 and the version 11 packages of .NET
no longer support them, so a `net8.0` library cannot follow new versions of its own dependencies, including security
fixes. 8.0.0 is not released yet, so the break fits in it.

## What Changes

- **BREAKING** The library targets `net10.0` instead of `net8.0`. Not `net11.0`: a `net10.0` library also runs on
  .NET 11, uses no .NET 11 API, and .NET 10 is the long-term support release.
- `Microsoft.Data.SqlClient` 8, `Microsoft.Extensions.Logging.Abstractions` 11, `System.Security.Cryptography.Pkcs` 11.
- `Microsoft.Bcl.Cryptography` 11 as a direct reference: SqlClient 8.0.0 asks for 10.0.15, which is vulnerable
  (GHSA-jhxf-6qff-p2jg).

## Capabilities

### Modified Capabilities
- `package-compatibility`: the supported target frameworks.

## Impact

Users on .NET 8 or 9 stay on 7.x or move to .NET 10. SQL Server: SqlClient 8 changes connection defaults (pool wait
within `Connect Timeout`, `MultiSubnetFailover`). SQLite, Oracle, MySQL and PostgreSQL: no change in behaviour.
