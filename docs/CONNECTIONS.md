# Connections and lifetime

A `Db` wraps one ADO.NET connection. It is cheap to create, opens its connection when the first command runs, and keeps it open until it is disposed. It is not thread-safe.

The rule that follows: **create a `Db` per unit of work** (a request, a job, a method) and dispose it when the work is done. The provider's connection pool makes this as cheap as reusing one connection, and it is safe.

## Three ways to create a Db

### From a connection string and a provider factory

The most common way. The `Db` creates the connection and disposes it.

```csharp
using Microsoft.Data.SqlClient;
using Net.Code.ADONet;

var connectionString = "Server=.;Database=Shop;Integrated Security=true;TrustServerCertificate=true";
await using var db = new Db(connectionString, SqlClientFactory.Instance);
```

The type of the factory also selects the [database configuration](PROVIDERS.md): the naming convention and parameter prefix for Oracle, PostgreSQL and DB2.

### From a DbDataSource (.NET 8 and later)

Providers such as Npgsql configure connections through a `DbDataSource`. The `Db` creates a connection from it and disposes that connection, but not the data source. A data source is usually a singleton that lives as long as the application.

```csharp fragment
using Net.Code.ADONet;
using Npgsql;

await using var dataSource = NpgsqlDataSource.Create("Host=localhost;Database=shop;Username=app;Password=secret");

await using (var db = new Db(dataSource))
{
    var count = await db.Sql("SELECT COUNT(*) FROM product").AsScalarAsync<int>();
}
```

To choose the [database configuration](PROVIDERS.md) yourself, pass it as the second argument: `new Db(dataSource, DbConfig.PostGreSQL)`.

### From an existing connection

When the connection comes from somewhere else, for example from code that already uses it in a transaction, pass it with a `DbConfig`. The `Db` uses it, opening it if needed, but does not dispose it: that stays your job.

```csharp
using Microsoft.Data.Sqlite;
using Net.Code.ADONet;

using var connection = new SqliteConnection("Data Source=:memory:");
connection.Open();

using (var db = new Db(connection, DbConfig.Default))
{
    db.Execute("CREATE TABLE Note (Text TEXT)");
}

// the Db is disposed, but the connection is still open
Console.WriteLine(connection.State); // Open
```

All three constructors take an optional `ILogger`; see [Logging](LOGGING.md).

## Opening and closing

You do not need to open the connection: every command opens it if it is closed, asynchronously for the async methods. To open it earlier, for example to fail fast on a wrong connection string, call `Connect()` or `ConnectAsync()`. `Disconnect()` closes it; the next command opens it again.

The `Connection` property gives the underlying `DbConnection`, for anything the library does not cover. Reading it opens the connection synchronously; call `await db.ConnectAsync()` first if you want it opened asynchronously.

## With dependency injection

Register `IDb` as a scoped service, so each request or scope gets its own `Db` and the container disposes it:

```csharp fragment
using Microsoft.Data.SqlClient;
using Net.Code.ADONet;

var builder = WebApplication.CreateBuilder(args);
var connectionString = builder.Configuration.GetConnectionString("Shop")!;

builder.Services.AddScoped<IDb>(_ => new Db(connectionString, SqlClientFactory.Instance));
```

With a data source, register the data source as a singleton and create the `Db` from it:

```csharp fragment
builder.Services.AddNpgsqlDataSource(connectionString);
builder.Services.AddScoped<IDb>(services => new Db(services.GetRequiredService<NpgsqlDataSource>()));
```

The [sample application](https://github.com/co-creative/netdata/tree/master/samples/NetCoreSampleApp) shows the same with the generic host.

## IDb or Db

`IDb` is the interface of `Db`, for code that wants to depend on an abstraction. The [CRUD helpers](CRUD.md) and the [SQL Server extras](SQL_SERVER.md) are extension methods on `IDb`, so they work on both. One difference: on a `Db`, the CRUD helpers send their statements in batches when the provider supports it; on another `IDb` implementation, they run one statement at a time.
