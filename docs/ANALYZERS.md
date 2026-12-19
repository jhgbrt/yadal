# Analyzer warnings

The package includes a source generator and an analyzer. They report these diagnostics while you build:

| Id | Severity | Meaning |
|---|---|---|
| [`ADONET001`](#adonet001-unsupported-property-type) | Error | A `[MapFromDataRecord]` property has a type the generator cannot read. |
| [`ADONET002`](#adonet002-type-is-not-partial) | Warning | A `[MapFromDataRecord]` type, or a type that contains it, is not `partial`. |
| [`ADONET003`](#adonet003-sql-parameter-is-not-supplied) | Warning | The SQL uses a parameter that the call does not supply. |
| [`ADONET004`](#adonet004-supplied-parameter-is-not-used) | Warning | The call supplies a parameter that the SQL does not use. |
| [`ADONET005`](#adonet005-mapped-column-is-not-selected) | Warning | The `SELECT` list does not return a column that the target type maps. |

## ADONET001: unsupported property type

A property of a `[MapFromDataRecord]` type has a type that cannot be read from a data record, so no mapper is generated for the type.

```csharp fragment
[MapFromDataRecord]
public partial record Product(int Id, List<string> Tags); // ADONET001 on Tags
```

Fix: use a [supported type](SOURCE_GENERATOR.md#supported-property-types), or read the type with your own mapping function.

## ADONET002: type is not partial

The type, or a type that contains it, is not `partial`. `ProductMapper` is generated, but the type does not implement `IMapFromDataRecord<T>`, so `AsEnumerable<Product>()` does not compile.

```csharp fragment
public static class Queries // ADONET002: Queries is not partial
{
    [MapFromDataRecord]
    public partial record Product(int Id, string Name);
}
```

Fix: declare the type and every type that contains it `partial`. See [`partial` and ADONET002](SOURCE_GENERATOR.md#partial-and-adonet002).

## SQL checks

ADONET003, ADONET004 and ADONET005 check the SQL text against the rest of the call. They only run on a call chain that is one expression, from `db.Sql(...)` to the method that runs it, with only `WithParameter`, `WithParameters`, `WithTimeout` and `InTransaction` in between, and:

- the SQL is a constant string: a literal or a `const`, not interpolated or built at run time;
- each `WithParameter` has a constant name;
- each `WithParameters(arg)` has an `arg` whose properties are known at compile time: an anonymous type, a struct or a sealed class.

In every other case they report nothing. They also report nothing for SQL that may not be what it looks like: an unterminated string or comment, a backslash before a quote (a MySQL escape), a `#` that may start a MySQL comment, and `CREATE PROCEDURE`, `FUNCTION` or `TRIGGER` statements. A problem the analyzer misses still fails at run time.

Parameters in the SQL are `@name` and `:name`. Not parameters: text in strings, quoted identifiers and comments, `@@ROWCOUNT` and other globals, PostgreSQL `::` casts, a `:` after a quote (a JSON key, `'id':p.Id`), variables that the SQL declares or assigns itself (`DECLARE @x`, `SET @x`, `@x :=`, `INTO @x`), and named arguments of `EXEC` (`@arg =`). Names are compared without their prefix and ignoring case: `WithParameter("@id", 1)`, `WithParameter("id", 1)` and `WithParameter("ID", 1)` all supply `@id`.

### ADONET003: SQL parameter is not supplied

```csharp fragment
db.Sql("SELECT * FROM Person WHERE Age >= @age AND City = @city") // ADONET003: 'city' is not supplied
    .WithParameters(new { age = 18 })
    .AsEnumerable<Person>();
```

Fix: supply the parameter, for example `.WithParameters(new { age = 18, city = "Ghent" })`, or remove it from the SQL.

A MySQL user variable that an earlier command or the session sets, and this SQL only reads (`SELECT @rownum`), looks
the same as a parameter that is not supplied, and is reported. Suppress the warning on that line.

### ADONET004: supplied parameter is not used

```csharp fragment
db.Sql("DELETE FROM Person WHERE Id = @id")
    .WithParameter("id", 1)
    .WithParameter("name", "x") // ADONET004: 'name' is not used
    .AsNonQuery();
```

Fix: remove the parameter, or use it in the SQL. ADONET004 does not run when the SQL has positional parameters (`?`, `:1`, `$1`) or SQLite `$name` parameters.

### ADONET005: mapped column is not selected

```csharp fragment
[MapFromDataRecord]
public partial record Product(int Id, string Name, decimal Price);

db.Sql("SELECT Id, Name FROM Product") // ADONET005: 'Product' maps column 'Price'
    .AsEnumerable<Product>();
```

At run time this query fails, because the generated mapper looks up every column it maps. Fix: add the column to the `SELECT` list, or remove the property from the type.

ADONET005 runs when the chain reads into a `[MapFromDataRecord]` type with `AsEnumerable<T>()`, `Single<T>()`, their async forms, or `AsEnumerable(ProductMapper.ToProduct)`. The SQL must be one `SELECT` statement with a list it can read: it uses the same column names as the generated mapper (`[Column]` and `ColumnNamingConvention` included), takes the name of an item from `AS alias`, a trailing alias or the last part of `t.Column`, and compares names ignoring case. It reports nothing for `SELECT *`, `t.*`, an expression without an alias, or a statement that starts with `WITH`.

## Suppressing a warning

Suppress one occurrence with `#pragma`:

```csharp fragment
#pragma warning disable ADONET004 // say here why the parameter stays
db.Sql("DELETE FROM Person WHERE Id = @id").WithParameter("id", id).WithParameter("reason", reason).AsNonQuery();
#pragma warning restore ADONET004
```

Turn a rule off, or change its severity, for a whole project in `.editorconfig`:

```ini
[*.cs]
dotnet_diagnostic.ADONET004.severity = none
dotnet_diagnostic.ADONET003.severity = error
```

Or in the project file: `<NoWarn>$(NoWarn);ADONET004</NoWarn>`.
