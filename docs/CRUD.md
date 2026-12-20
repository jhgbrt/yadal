# CRUD helpers

For simple tables, the CRUD helpers write the SQL for you from the type: one table per type, one column per property, and a key. They are extension methods on `IDb`.

| Method | Statement |
|---|---|
| `Insert(items)`, `InsertAsync(items)` | `INSERT INTO T (...) VALUES (...)` per item |
| `Update(items)`, `UpdateAsync(items)` | `UPDATE T SET ... WHERE key = ...` per item |
| `Delete(items)`, `DeleteAsync(items)` | `DELETE FROM T WHERE key = ...` per item |
| `SelectOne<T>(key)`, `SelectOneAsync<T>(key)` | `SELECT ... FROM T WHERE key = ...`; `null` when there is no row |
| `SelectAll<T>()`, `SelectAllAsync<T>()` | `SELECT ... FROM T` |
| `Count<T>()`, `CountAsync<T>()` | `SELECT COUNT(*) FROM T` |

Inside a transaction begun with `db.BeginTransaction()`, they run in it without being given it (see [Transactions](TRANSACTIONS.md)). For a transaction you started on `db.Connection` yourself, each has an overload that takes a `DbTransaction`: `db.Insert(items, transaction)`, `await db.InsertAsync(items, transaction, cancellationToken)`. Pass `null` for no transaction.

```csharp
using System.ComponentModel.DataAnnotations;
using Microsoft.Data.Sqlite;
using Net.Code.ADONet;

using var db = new Db("Data Source=:memory:", SqliteFactory.Instance);
db.Execute("CREATE TABLE Product (Code TEXT PRIMARY KEY, Name TEXT NOT NULL, Price REAL NOT NULL)");

db.Insert([
    new Product("PEN", "Pen", 1.5),
    new Product("INK", "Ink", 4.25),
    new Product("NIB", "Nib", 0.75),
]);

db.Update([new Product("PEN", "Fountain pen", 25)]);
db.Delete([new Product("NIB", "", 0)]);

Console.WriteLine(db.Count<Product>()); // 2
Console.WriteLine(db.SelectOne<Product>("PEN")); // Product { Code = PEN, Name = Fountain pen, Price = 25 }
Console.WriteLine(db.SelectOne<Product>("NIB") is null); // True

record Product([property: Key] string Code, string Name, double Price);
```

## Tables, columns and keys

The helpers follow the rules in [Mapping rows to types](MAPPING.md#table-names-and-keys):

- The table is the type name, or `[Table("name")]`. The column is the property name, or `[Column("name")]`. The database's [naming convention](PROVIDERS.md#naming-conventions) applies to both: `OrderLine` becomes `ORDER_LINE` for Oracle.
- The key is the property with `[Key]`, else `Id`, else `{TypeName}Id`. With several `[Key]` properties, the key is composite.
- A key with `[DatabaseGenerated(DatabaseGeneratedOption.Identity)]` is not inserted, so the database can fill it in. The helpers do not read the generated value back.

Names are not quoted, so a table or column named after a reserved word (`Order`, `User`) needs `[Table]` or `[Column]` with a name the database accepts, or plain SQL.

## The key for SelectOne

`SelectOne<T>(key)` takes the key value itself when the key is a single property: `db.SelectOne<Product>("PEN")`. The value must have the property's type; pass `42`, not `42L`, for an `int` key.

For a composite key, pass an object with exactly the key properties:

```csharp fragment
var line = db.SelectOne<OrderLine>(new { OrderId = 10, LineNumber = 2 });
```

## Batching

On .NET 8 and later, when the provider supports `DbBatch` (SqlClient and Npgsql do), `Insert`, `Update` and `Delete` send their statements in batches of 100, one round trip per batch. Otherwise, and with Oracle, they reuse one command and run it per item.

With Npgsql, each batch runs in an implicit transaction: when one row fails, the other rows of the same batch are rolled back too, while earlier batches stay. To make the whole operation all-or-nothing, run it in a [transaction](TRANSACTIONS.md); the batches then run in it.

## When to write the SQL yourself

The helpers cover single-table, whole-row operations. For partial updates, joins, upserts, or reading back generated keys, use `db.Sql(...)`: the [command builder](COMMANDS.md) takes the same objects as parameters.
