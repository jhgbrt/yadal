# Generated mappers and AOT

Mark a class or record with `[MapFromDataRecord]` and declare it `partial`. The source generator in the package then writes a mapper for it at compile time, and the type implements `IMapFromDataRecord<T>`, which `AsEnumerable<T>()`, `AsEnumerableAsync<T>()`, `Single<T>()`, `SingleAsync<T>()` and `AsMultiResultSet<...>()` require. The mapper reads each column with the typed getter (`GetInt32`, `GetString`, ...), so there is no reflection and no boxing, and it is safe for trimming and Native AOT.

```csharp
using Microsoft.Data.Sqlite;
using Net.Code.ADONet;

using var db = new Db("Data Source=:memory:", SqliteFactory.Instance);
db.Execute("CREATE TABLE Product (Id INTEGER, Name TEXT, Price REAL, Discontinued INTEGER)");
db.Execute("INSERT INTO Product VALUES (1, 'Pen', 1.5, 0), (2, 'Quill', 12.5, 1)");

foreach (var product in db.Sql("SELECT * FROM Product ORDER BY Id").AsEnumerable<Product>())
{
    Console.WriteLine(product);
}
// Product { Id = 1, Name = Pen, Price = 1.5, Discontinued = False }
// Product { Id = 2, Name = Quill, Price = 12.5, Discontinued = True }

[MapFromDataRecord]
public partial record Product(int Id, string Name, decimal Price, bool Discontinued);
```

## What is generated

For a type `Product`, the generator writes a static class `ProductMapper` in the same namespace, with one extension method on `IDataRecord`, and the implementation of `IMapFromDataRecord<Product>`:

```csharp fragment
public static partial class ProductMapper
{
    public static Product ToProduct(this IDataRecord record) { ... }
}

partial record Product : IMapFromDataRecord<Product>
{
    static Product IMapFromDataRecord<Product>.Map(IDataRecord record) => ProductMapper.ToProduct(record);
    static IReadOnlyList<MappedColumn> IMapFromDataRecord<Product>.Columns => ...;
}
```

The interface is implemented explicitly, so `Product` gets no new public member, and a `Map` method of your own does not clash with it. `ProductMapper.ToProduct` can be passed as a mapping function, `AsEnumerable(ProductMapper.ToProduct)`, and `record.ToProduct()` works inside your own reader loop. The method looks up the column ordinals by name for every row, so it does not depend on the column order and stays correct when one type is read by different queries.

A record is created through its constructor; a class through its parameterless constructor and property setters.

`Columns` describes the columns `Map` reads, in the same order: one `MappedColumn(Name, Type, Nullable)` per property, with the column name after `[Column]` and the naming convention, the property type without `Nullable<>`, and whether the property accepts `NULL`. For `Product` above it holds `("Id", typeof(int), false)`, `("Name", typeof(string), false)`, `("Price", typeof(decimal), false)` and `("Discontinued", typeof(bool), false)`. The read methods check it against the result before the first row; see [Checking the result](MAPPING.md#checking-the-result).

The generated `ProductMapper` is `public`, so the type must be `public` too.

## `partial` and ADONET002

Adding the interface needs `partial` on the type, and on every type that contains it:

```csharp fragment
public static partial class Queries
{
    [MapFromDataRecord]
    public partial record Product(int Id, string Name);
}
```

When the type or a containing type is not `partial`, the generator reports warning `ADONET002`, which names that type. `ProductMapper` is still generated and can be passed as a mapping function, but `AsEnumerable<Product>()` does not compile.

The interface is only implemented when the target runtime supports static abstract interface members (.NET 7 and later) and the language version is C# 11 or later. The library targets .NET 10, so this holds for any project that uses it.

## Column names

By default a property `UnitPrice` reads the column `UnitPrice`, or the name in `[Column("name")]`. Set `ColumnNamingConvention` when the database names columns differently, as Oracle, DB2 and PostgreSQL usually do:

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

`string`, `bool`, `byte`, `short`, `int`, `long`, `float`, `double`, `decimal`, `char`, `Guid`, `DateTime`, `DateTimeOffset`, `DateOnly`, `TimeOnly`, `TimeSpan`, `byte[]` and enums, and the nullable forms of each. A nullable property reads `NULL` as `null`. A non-nullable value type throws a `NullReferenceException` that names the column; a non-nullable `string` or `byte[]` leaves it to the provider, which throws. See [Values](MAPPING.md#values).

A property of any other type is reported as error `ADONET001`, and no mapper is generated for that type.

## Diagnostics

| Id | Severity | Meaning |
|---|---|---|
| `ADONET001` | Error | A property has a type the generator cannot read; no mapper is generated. |
| `ADONET002` | Warning | The type, or a type that contains it, is not `partial`; the mapper is generated, the interface is not. |

The analyzer in the same package also checks constant SQL against the parameters and the target type of the call (`ADONET003` to `ADONET005`). [Analyzer warnings](ANALYZERS.md) describes every diagnostic, with an example and the fix.

## Trimming and Native AOT

The library is marked AOT-compatible, and the methods that cannot be are annotated with `[RequiresUnreferencedCode]` and `[RequiresDynamicCode]`. In a project with `<PublishAot>true</PublishAot>` or `<PublishTrimmed>true</PublishTrimmed>`, the compiler warns where you use them.

| Safe for trimming and AOT | Not safe |
|---|---|
| `Sql`, `StoredProcedure`, `WithParameter`, `WithTimeout`, `InTransaction` | `WithParameters(object)` |
| `AsNonQuery`, `AsScalar`, `AsReader` and their async forms | the [CRUD helpers](CRUD.md) |
| `AsEnumerable<T>()`, `Single<T>()`, `AsMultiResultSet<...>()` and their async forms | the [SQL Server extras](SQL_SERVER.md) |
| `AsEnumerable(Func<IDataRecord, T>)` and the other mapping-function overloads | |

In AOT code, add parameters with `WithParameter` and read rows into generated types.
