# mapping-validation Specification

## Purpose
TBD - created by archiving change strict-mapping-errors. Update Purpose after archive.
## Requirements
### Requirement: Generated types describe their columns
For every type that implements `IMapFromDataRecord<T>` through the source generator, the static `Columns` member SHALL return one `MappedColumn` per mapped property, with the column name as the generated mapper looks it up (after `[Column]` and the naming convention), the property's CLR type without `Nullable<>`, and whether the property accepts `NULL`.

#### Scenario: Record with a renamed, nullable column
- **WHEN** `[MapFromDataRecord(ColumnNamingConvention = NamingConvention.UPPERCASE)] public partial record Order(int OrderId, [property: Column("CUST")] string? Customer);` is compiled
- **THEN** `Order.Columns` (through the interface) holds `ORDER_ID` of type `int`, not nullable, and `CUST` of type
  `string`, nullable

### Requirement: Result schema is checked before the first row
`AsEnumerable<T>`, `AsEnumerableAsync<T>`, `Single<T>`, `SingleAsync<T>`, `AsMultiResultSet<…>` and `AsMultiResultSetAsync<…>` SHALL compare each result set's columns with `T.Columns` before reading its first row, also when the result set has no rows, and SHALL throw a `MappingException` when a mapped column is missing or its field type is incompatible with the property type. Column names SHALL be matched as the generated mapper matches them. Columns in the result that `T` does not map SHALL NOT cause an error.

#### Scenario: Missing column, empty result
- **WHEN** `SELECT Id FROM Product WHERE 1 = 0` is read with `AsEnumerable<Product>()` and `Product` also maps `Name`
- **THEN** enumeration throws `MappingException` before yielding anything, and the error lists `Name` as missing

#### Scenario: Extra column
- **WHEN** `SELECT * FROM Product` returns a column `CreatedAt` that `Product` does not map, and every mapped column is
  present and compatible
- **THEN** the rows are returned without error

#### Scenario: Several problems at once
- **WHEN** a result lacks two mapped columns and returns text for a property of type `int`
- **THEN** one `MappingException` lists both missing columns and the type mismatch

### Requirement: Type compatibility by category
A field type SHALL be compatible with a property type when both belong to the same category: numeric (all integer and floating-point types and `decimal`), text (`string`, `char`), date and time (`DateTime`, `DateTimeOffset`, `DateOnly`, `TimeOnly`, `TimeSpan`), boolean, binary (`byte[]`), or GUID. In addition, a numeric field SHALL be compatible with a `bool` or enum property, a boolean field with a numeric property, a binary field with a `Guid` property, and a text field with an enum, `Guid`, `char` or date and time property, because providers or yadal's getters convert these (for example Oracle `RAW(16)` and MySQL `BINARY(16)` read as `Guid`, MySQL `TINYINT(1)` arrives as `bool`). A field type outside these categories SHALL be compatible with any property type, and a property type outside them (for example `object` in the reflection mapping) SHALL be compatible with any field type.

#### Scenario: Binary GUID
- **WHEN** Oracle returns `byte[]` for a `RAW(16)` column read into a `Guid` property
- **THEN** no `MappingException` is thrown

#### Scenario: Provider-specific numeric type
- **WHEN** Oracle returns `decimal` for a `NUMBER` column read into an `int` property
- **THEN** no `MappingException` is thrown

#### Scenario: Incompatible category
- **WHEN** on SQL Server a `nvarchar` column is read into a `decimal` property
- **THEN** a `MappingException` reports the column, the field type `string` and the property type `decimal`

### Requirement: No type check on dynamically typed providers
For a `Db` whose configuration has `CheckColumnTypes` set to false, as `DbConfig.SQLite` has, the check SHALL report missing columns and SHALL NOT report type mismatches, because SQLite stores any value in any column and its getters convert between them. `DbConfig.FromProviderName` and `DbConfig.FromProviderFactory` SHALL return `DbConfig.SQLite` for `Microsoft.Data.Sqlite` and `System.Data.SQLite`, so that `Db(connectionString, factory)` selects it; `Db(dataSource)` SHALL select it too, also for the default data source that `DbProviderFactory.CreateDataSource` returns, by the type of the connection.

#### Scenario: Decimal stored as text in SQLite
- **WHEN** a SQLite column holds `'12.50'` as TEXT and is read into a `decimal` property
- **THEN** no `MappingException` is thrown and the value is `12.50m`

#### Scenario: Missing column in SQLite
- **WHEN** a SQLite query lacks a column the type maps
- **THEN** a `MappingException` lists the missing column

### Requirement: MappingException content
`MappingException` SHALL derive from `InvalidOperationException` and expose the target type, the missing column names, the type mismatches (column, field type and property type), the result's columns that the type does not map, and the command text. Its message SHALL name the target type, list every problem, list the result's columns that the type does not map (they often reveal a typo), and end with the command text. Parameter values SHALL NOT appear in it.

#### Scenario: Message
- **WHEN** `SELECT Id, Nme FROM Product` is read into `Product(int Id, string Name)`
- **THEN** the message names `Product`, says that column `Name` is missing, lists `Nme` as a result column that
  `Product` does not map, and contains `SELECT Id, Nme FROM Product`

### Requirement: Reflection mapping reports the same errors
The reflection mapping used by the CRUD helpers SHALL run the same check, with columns derived from the type's constructor parameters, or else its properties with a public getter and setter, and the mapping convention, matched exactly, then ignoring case, then through the convention's `FromDb`, and SHALL throw `MappingException` in the same cases.

#### Scenario: CRUD helper with an incompatible column
- **WHEN** `SelectAll<Person>()` runs on SQL Server against a table whose column `Salary` is `nvarchar` and `Person.Salary` is `decimal`
- **THEN** it throws `MappingException` that names `Person` and the column `Salary`

#### Scenario: Reflection mapping with a missing column
- **WHEN** the reflection mapping reads `SELECT Id FROM Person` into a `Person` that also maps `Name`
- **THEN** it throws `MappingException` that lists `Name` as missing

