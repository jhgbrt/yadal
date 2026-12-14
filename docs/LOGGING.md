# Logging

Pass an `ILogger` (from `Microsoft.Extensions.Logging`) to the `Db` constructor, and every command is logged at `Trace` level before it runs:

- the SQL text (event 1, "SQL Query"),
- the parameter names (event 2, "Parameters"), and their values only when you ask for them,
- for a batch of the [CRUD helpers](CRUD.md#batching), the SQL and the number of statements (event 3, "SQL Batch").

```csharp fragment
using Microsoft.Extensions.Logging;

using var loggerFactory = LoggerFactory.Create(logging => logging
    .AddConsole()
    .AddFilter("Net.Code.ADONet", LogLevel.Trace));

var db = new Db(connectionString, SqlClientFactory.Instance, loggerFactory.CreateLogger("Net.Code.ADONet"));
```

With dependency injection, take an `ILogger<T>` and pass it on:

```csharp fragment
builder.Services.AddScoped<IDb>(services =>
    new Db(connectionString, SqlClientFactory.Instance, services.GetRequiredService<ILogger<Db>>()));
```

Without a logger, nothing is logged and nothing is formatted.

## Parameter values

Parameter values are not logged by default, because they can be passwords or personal data: the log shows `{ @id: ? }`. To see them while debugging, set `LogParameterValues`:

```csharp fragment
var db = new Db(connectionString, SqlClientFactory.Instance, logger) { LogParameterValues = true };
```

The log then shows `{ @id: "42" }`. Until 7.1, values were always logged.

The static `Logger.Log` property of earlier versions is obsolete: setting it is a compile error. Pass a logger to the constructor instead.
