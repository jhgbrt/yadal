# Quickstart

This page builds a small console program against an in-memory SQLite database, so you can run it without a database server. Swap the connection string and the provider factory for your own database later; the rest stays the same.

## Create the project

```bash
dotnet new console -n YadalDemo
cd YadalDemo
dotnet add package Net.Code.ADONet
dotnet add package Microsoft.Data.Sqlite
```

## Run some SQL

Replace `Program.cs` with:

```csharp
using Microsoft.Data.Sqlite;
using Net.Code.ADONet;

// One Db wraps one connection. It opens when the first command runs and closes when the Db is disposed.
await using var db = new Db("Data Source=:memory:", SqliteFactory.Instance);

await db.Sql("""
    CREATE TABLE Book (
        Id INTEGER PRIMARY KEY,
        Title TEXT NOT NULL,
        Author TEXT NOT NULL,
        Year INTEGER
    )
    """).AsNonQueryAsync();

// Parameters come from the properties of an object...
await db.Sql("INSERT INTO Book (Id, Title, Author, Year) VALUES (@Id, @Title, @Author, @Year)")
    .WithParameters(new { Id = 1, Title = "Dune", Author = "Frank Herbert", Year = 1965 })
    .AsNonQueryAsync();

// ...or one at a time. A null value is sent as NULL.
await db.Sql("INSERT INTO Book (Id, Title, Author, Year) VALUES (@id, @title, @author, @year)")
    .WithParameter("id", 2)
    .WithParameter("title", "The Left Hand of Darkness")
    .WithParameter("author", "Ursula K. Le Guin")
    .WithParameter("year", null)
    .AsNonQueryAsync();

// A single value
var count = await db.Sql("SELECT COUNT(*) FROM Book").AsScalarAsync<int>();
Console.WriteLine($"{count} books"); // 2 books

// Rows, mapped to a record by its generated mapper
await foreach (var book in db.Sql("SELECT * FROM Book ORDER BY Id").AsEnumerableAsync<Book>())
{
    Console.WriteLine($"{book.Title} by {book.Author} ({book.Year?.ToString() ?? "year unknown"})");
}
// Dune by Frank Herbert (1965)
// The Left Hand of Darkness by Ursula K. Le Guin (year unknown)

[MapFromDataRecord]
public partial record Book(int Id, string Title, string Author, int? Year);
```

Run it with `dotnet run`. Or run it without installing anything: the "Try it" link above the code opens it in the [playground](https://co-creative.github.io/netdata/playground/), which compiles and runs it in your browser.

## What happened

- `new Db(connectionString, factory)` created a connection but did not open it. The first command opened it; `await using` closes it at the end.
- `Sql(...)` returned a `CommandBuilder`. Its `With...` methods add to the command; its `As...` methods run it.
- `WithParameters(new { ... })` added one parameter per property. The names in the SQL use the parameter prefix of the database: `@` here, `:` for Oracle.
- `[MapFromDataRecord]` on the `partial` record made the source generator write a mapper for `Book` at compile time. `AsEnumerableAsync<Book>()` used it to map each row: columns are matched to the constructor parameters by name, and `NULL` became `null`. No reflection is involved.

## Next steps

- [Commands and parameters](COMMANDS.md): every way to run a command.
- [Reading results](READING.md): generated mappers, your own mapping function, multiple result sets.
- [CRUD helpers](CRUD.md): insert, update and delete objects without writing the SQL.
- [Connections and lifetime](CONNECTIONS.md): how to create a `Db` in a web application or with dependency injection.
