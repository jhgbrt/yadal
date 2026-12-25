---
title: Net.Code.ADONet
layout: home
description: A small fluent API over ADO.NET. Run SQL, bind parameters and map rows to your own types, without the DBNull noise. Not an ORM.
---

<div class="home">
<section class="hero">
<div class="wrap">
<div>
<span class="badge"><b>{{version}}</b> · .NET 10 and later · MIT</span>
<h1>ADO.NET, <em>without the ceremony</em>.</h1>
<p>Write the SQL yourself and let Net.Code.ADONet do the rest: open the connection, bind the parameters, read the rows into records or classes, and turn <code>DBNull</code> into <code>null</code>. It works with any ADO.NET provider: SQL Server, PostgreSQL, SQLite, MySQL, Oracle and DB2. It is not an ORM: there is no change tracking and no LINQ to SQL.</p>
<div class="actions">
<a class="button primary large" href="QUICKSTART.html">Get started</a>
<a class="button large" href="INSTALL.html">Install</a>
<a class="button large" href="playground/">Try it in the browser</a>
</div>
<div class="install code-block"><code>dotnet add package Net.Code.ADONet</code><button type="button" class="copy" aria-label="Copy command">Copy</button></div>
</div>
<div>

```csharp
using Microsoft.Data.Sqlite;
using Net.Code.ADONet;

await using var db = new Db("Data Source=:memory:", SqliteFactory.Instance);
await db.Sql("CREATE TABLE Person (Id INTEGER PRIMARY KEY, Name TEXT, Age INTEGER)").AsNonQueryAsync();
await db.InsertAsync([new Person(1, "Jane", 42), new Person(2, "Tim", 12)]);

var adults = db.Sql("SELECT * FROM Person WHERE Age >= @age")
    .WithParameters(new { age = 18 })
    .AsEnumerableAsync<Person>();

await foreach (var person in adults)
{
    Console.WriteLine(person);
}
// Person { Id = 1, Name = Jane, Age = 42 }

[MapFromDataRecord]
public partial record Person(int Id, string Name, int? Age);
```

</div>
</div>
</section>

<section>
<div class="wrap">
<h2>Pick your way in</h2>
<p class="lead">Everything starts from a <code>Db</code>: call <code>Sql</code> or <code>StoredProcedure</code>, add parameters, and choose how you want the result.</p>
<div class="cards">
<a class="card" href="READING.html"><span class="eyebrow">Most common</span><h3>Read rows</h3><p>Into records or classes with a generated mapper, through your own function, or with a plain data reader.</p><span class="more">Read results →</span></a>
<a class="card" href="COMMANDS.html"><span class="eyebrow">Write SQL</span><h3>Commands and parameters</h3><p>Parameters from an anonymous object or one by one, scalars, non-queries, timeouts and cancellation.</p><span class="more">Run commands →</span></a>
<a class="card" href="SOURCE_GENERATOR.html"><span class="eyebrow">Fast and AOT-safe</span><h3>Generated mappers</h3><p>Add <code>[MapFromDataRecord]</code> and get a mapper written at compile time, with no reflection.</p><span class="more">Generate mappers →</span></a>
<a class="card" href="CRUD.html"><span class="eyebrow">Less SQL</span><h3>CRUD helpers</h3><p>Insert, update, delete and select by key, with statements derived from your type and sent in batches.</p><span class="more">Use the helpers →</span></a>
</div>
</div>
</section>

<section class="band">
<div class="wrap split">
<div>
<h2>No more DBNull</h2>
<p class="lead">A <code>NULL</code> in the database is <code>null</code> in your code, in both directions.</p>
<p>Pass <code>null</code> as a parameter value and it is sent as <code>DBNull.Value</code>. Read a <code>NULL</code> into an <code>int?</code> and you get <code>null</code>. The same holds for scalars and mapped properties.</p>
</div>
<div>

```csharp
using Microsoft.Data.Sqlite;
using Net.Code.ADONet;

using var db = new Db("Data Source=:memory:", SqliteFactory.Instance);
db.Execute("CREATE TABLE Item (Name TEXT, Price REAL)");

db.Sql("INSERT INTO Item VALUES (@name, @price)")
    .WithParameters(new { name = "Gift", price = (double?)null })
    .AsNonQuery();

var price = db.Sql("SELECT Price FROM Item").AsScalar<double?>();
Console.WriteLine(price is null); // True
```

</div>
</div>
</section>
</div>
