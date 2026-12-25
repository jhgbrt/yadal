# Install

Net.Code.ADONet is one NuGet package, [Net.Code.ADONet](https://www.nuget.org/packages/Net.Code.ADONet). It targets .NET 10, so it runs on .NET 10 and every later version. It does not run on .NET Framework. Projects on .NET 8 or 9, .NET Core 3.x, Mono, Xamarin or Unity can use version 7.x, which targets .NET 8 and .NET Standard 2.1.

## Add the package

```bash tab=".NET CLI"
dotnet add package Net.Code.ADONet
```

```xml tab="PackageReference"
<ItemGroup>
  <PackageReference Include="Net.Code.ADONet" Version="{{version}}" />
</ItemGroup>
```

```xml tab="Central package management"
<!-- Directory.Packages.props -->
<ItemGroup>
  <PackageVersion Include="Net.Code.ADONet" Version="{{version}}" />
</ItemGroup>

<!-- In the project file -->
<ItemGroup>
  <PackageReference Include="Net.Code.ADONet" />
</ItemGroup>
```

## Add a provider

Net.Code.ADONet works through the ADO.NET provider of your database; it does not include one, except for SQL Server. Add the provider package as well:

| Database | Package | Factory to pass to `Db` |
|---|---|---|
| SQL Server, Azure SQL | `Microsoft.Data.SqlClient` (a dependency already) | `SqlClientFactory.Instance` |
| PostgreSQL | `Npgsql` | `NpgsqlFactory.Instance`, or an `NpgsqlDataSource` |
| SQLite | `Microsoft.Data.Sqlite` | `SqliteFactory.Instance` |
| MySQL | `MySql.Data` or `MySqlConnector` | `MySqlClientFactory.Instance` or `MySqlConnectorFactory.Instance` |
| Oracle | `Oracle.ManagedDataAccess.Core` | `OracleClientFactory.Instance` |
| DB2 | `IBM.Data.DB2.Core` (or `Net.IBM.Data.Db2`) | `DB2Factory.Instance` |

[Databases and providers](PROVIDERS.md) explains what changes per database.

## What comes with the package

- The library, `Net.Code.ADONet.dll`, for `net10.0`.
- The source generator for [`[MapFromDataRecord]`](SOURCE_GENERATOR.md). It is part of the package; there is nothing else to install.
- Dependencies: `Microsoft.Data.SqlClient` (for the [SQL Server extras](SQL_SERVER.md)), `Microsoft.Extensions.Logging.Abstractions` (for [logging](LOGGING.md)) and, because `Microsoft.Data.SqlClient` asks for older versions of them, `Microsoft.Bcl.Cryptography` and `System.Security.Cryptography.Pkcs`.

Microsoft.Data.SqlClient 7 moved Entra ID (Azure AD) authentication to a separate package. If you connect to Azure SQL with Entra ID, also reference `Microsoft.Data.SqlClient.Extensions.Azure`.

## Async LINQ

The async methods return `IAsyncEnumerable<T>`. `ToListAsync()`, `FirstAsync()` and the other async LINQ operators are built into .NET 10 and later; they need no extra package.
