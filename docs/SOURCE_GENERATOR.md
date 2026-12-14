# Generated mappers and AOT

Mark a class or record with `[MapFromDataRecord]` and the source generator in the package writes a mapping function for it at compile time. Pass that function to `AsEnumerable` or `AsEnumerableAsync`. It reads each column with the typed getter (`GetInt32`, `GetString`, ...), so there is no reflection and no boxing, and it is safe for trimming and Native AOT.

```csharp
using Microsoft.Data.Sqlite;
using Net.Code.ADONet;

using var db = new Db("Data Source=:memory:", SqliteFactory.Instance);
db.Execute("CREATE TABLE Product (Id INTEGER, Name TEXT, Price REAL, Discontinued INTEGER)");
db.Execute("INSERT INTO Product VALUES (1, 'Pen', 1.5, 0), (2, 'Quill', 12.5, 1)");

var products = db.Sql("SELECT * FROM Product ORDER BY Id").AsEnumerable(ProductMapper.ToProduct);
foreach (var product in products)
{
    Console.WriteLine(product);
}
// Product { Id = 1, Name = Pen, Price = 1.5, Discontinued = False }
// Product { Id = 2, Name = Quill, Price = 12.5, Discontinued = True }

[MapFromDataRecord]
public partial record Product(int Id, string Name, decimal Price, bool Discontinued);
```

## What is generated

For a type `Product`, the generator writes a static class `ProductMapper` in the same namespace, with one extension method on `IDataRecord`:

```csharp fragment
public static partial class ProductMapper
{
    public static Product ToProduct(this IDataRecord record) { ... }
}
```

So `record.ToProduct()` works too, for example inside your own reader loop. The method looks up the column ordinals by name for every row, so it does not depend on the column order and stays correct when one type is read by different queries.

A record is created through its constructor; a class through its parameterless constructor and property setters.

## Column names

By default a property `UnitPrice` reads the column `UnitPrice`. Set `ColumnNamingConvention` when the database names columns differently, as Oracle, DB2 and PostgreSQL usually do:

| Value | Column for `UnitPrice` | Matches the convention of |
|---|---|---|
| `NamingConvention.PascalCase` (default) | `UnitPrice` | SQL Server, SQLite, MySQL |
| `NamingConvention.lowercase` | `unit_price` | PostgreSQL |
| `NamingConvention.UPPERCASE` | `UNIT_PRICE` | Oracle, DB2 |

A run of capitals is one word: `OrderID` reads `ORDER_ID` with `UPPERCASE`.

```csharp fragment
[MapFromDataRecord(ColumnNamingConvention = NamingConvention.UPPERCASE)]
public partial record Product(int Id, string Name, decimal UnitPrice);
```

Providers look up column names ignoring case when there is no exact match, so only the underscores really matter.

## Supported property types

`string`, `bool`, `byte`, `short`, `int`, `long`, `float`, `double`, `decimal`, `char`, `Guid`, `DateTime`, `DateTimeOffset`, `DateOnly`, `TimeOnly`, `TimeSpan`, `byte[]` and enums, and the nullable forms of each. A nullable property reads `NULL` as `null`. A non-nullable value type throws a `NullReferenceException` that names the column, like the [reflection-based mapping](MAPPING.md#values); a non-nullable `string` or `byte[]` leaves it to the provider, which throws.

A property of any other type is reported as error `ADONET001`, and no mapper is generated for that type.

## Trimming and Native AOT

On .NET 8 and later the library is marked AOT-compatible, and the methods that cannot be are annotated with `[RequiresUnreferencedCode]` and `[RequiresDynamicCode]`. In a project with `<PublishAot>true</PublishAot>` or `<PublishTrimmed>true</PublishTrimmed>`, the compiler warns where you use them.

| Safe for trimming and AOT | Not safe |
|---|---|
| `Sql`, `StoredProcedure`, `WithParameter`, `WithTimeout`, `InTransaction` | `WithParameters(object)` |
| `AsNonQuery`, `AsScalar<T>`, `AsReader` and their async forms | `AsEnumerable<T>()`, `Single<T>()`, `AsMultiResultSet<...>()` |
| `AsEnumerable(Func<IDataRecord, T>)` with a generated mapper | `AsEnumerable()` and the other `dynamic` methods |
| | the [CRUD helpers](CRUD.md) and [SQL Server extras](SQL_SERVER.md) |

In AOT code, add parameters with `WithParameter` and read rows with a generated mapper.
