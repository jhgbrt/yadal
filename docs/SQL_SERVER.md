# SQL Server extras

Two SQL Server features have helpers of their own, in the namespace `Net.Code.ADONet.Extensions.SqlClient`. They need a `Db` on a `Microsoft.Data.SqlClient` connection.

```csharp fragment
using Net.Code.ADONet.Extensions.SqlClient;
```

## Table-valued parameters

A table-valued parameter sends a whole list in one parameter. Declare a table type in the database, with columns in the same order as the properties of your type:

```sql
CREATE TYPE dbo.ProductCodeList AS TABLE (Code nvarchar(20) NOT NULL);
```

Then pass the list with the name of the type:

```csharp
using Microsoft.Data.SqlClient;
using Net.Code.ADONet;
using Net.Code.ADONet.Extensions.SqlClient;

await using var db = new Db("Server=.;Database=Shop;Integrated Security=true", SqlClientFactory.Instance);

ProductCode[] codes = [new("PEN"), new("INK")];
var products = db.Sql("SELECT p.* FROM Product p JOIN @codes c ON c.Code = p.Code")
    .WithParameter("@codes", codes, "dbo.ProductCodeList")
    .AsEnumerableAsync<Product>();

record ProductCode(string Code);

[MapFromDataRecord]
public partial record Product(string Code, string Name, decimal Price);
```

The list is turned into a `DataTable` with a column per public property, in declaration order.

## Bulk copy

`BulkCopy` and `BulkCopyAsync` load a list into a table with `SqlBulkCopy`, much faster than inserts for large numbers of rows. The table and column names follow the same rules as the [CRUD helpers](CRUD.md#tables-columns-and-keys), and columns are mapped by name, so the order of the columns in the table does not matter.

```csharp fragment
await db.BulkCopyAsync(products);
```

The copy runs on the `Db`'s own connection. Inside a transaction begun through the `Db`, it runs in that transaction (when the `IDb` is a `Db`; a wrapper of your own passes `scope.Transaction`):

```csharp fragment
await using var transaction = await db.BeginTransactionAsync();
await db.BulkCopyAsync(products);
await db.Sql("UPDATE Stats SET Loaded = SYSUTCDATETIME()").AsNonQueryAsync();
await transaction.CommitAsync();
```

For a transaction you started on `db.Connection` yourself, pass it, `await db.BulkCopyAsync(products, (SqlTransaction)transaction)`, or SQL Server rejects the copy.

For options the helper does not expose (batch size, `KeepIdentity`, `TableLock`), create a `SqlBulkCopy` on `(SqlConnection)db.Connection` yourself.
