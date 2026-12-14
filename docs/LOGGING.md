# Logging

Pass an `ILogger` (from `Microsoft.Extensions.Logging`) to the `Db` constructor, and every command is logged at `Trace` level before it runs:

- the SQL text (event 1, "SQL Query"),
- the parameter names and values (event 2, "Parameters"),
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

**Parameter values are logged as they are**, passwords and personal data included. Enable `Trace` for this category only where that is acceptable.

The static `Logger.Log` property of earlier versions is obsolete: setting it is a compile error. Pass a logger to the constructor instead.
