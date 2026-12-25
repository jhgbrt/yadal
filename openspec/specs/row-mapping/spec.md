# row-mapping Specification

## Purpose
Maps the rows of a result to the caller's own types through generated mappers or hand-written functions, without
reflection or `dynamic`, so that reading is safe for trimming and AOT.

## Requirements

### Requirement: Generated types implement IMapFromDataRecord
For every `partial` class or record marked `[MapFromDataRecord]`, the source generator SHALL make the type implement
`IMapFromDataRecord<T>`, whose static `Map(IDataRecord)` returns the mapped instance with the same behaviour as the
generated `<Type>Mapper.To<Type>` method. The implementation SHALL be explicit, so that it adds no member to the
type's own public surface and cannot clash with a member the type already declares. The `<Type>Mapper` class SHALL
still be generated.

#### Scenario: Partial record gets the interface
- **WHEN** a project declares `[MapFromDataRecord] public partial record Product(int Id, string Name);`
- **THEN** `Product` implements `IMapFromDataRecord<Product>`, and a generic method constrained to
  `IMapFromDataRecord<T>` that calls `T.Map(record)` returns a value equal to `ProductMapper.ToProduct(record)`

#### Scenario: Type that already declares a Map member
- **WHEN** a `[MapFromDataRecord]` partial type declares its own `public static Product Map(IDataRecord r)`
- **THEN** the project compiles, and reading the type through `IMapFromDataRecord<Product>` uses the generated
  mapping

#### Scenario: Type that is not partial
- **WHEN** a type marked `[MapFromDataRecord]` is not declared `partial` (or a containing type is not)
- **THEN** the generator generates `<Type>Mapper` and reports a warning that names the type and says it must be
  `partial` to be read with `AsEnumerable<T>()`

### Requirement: Generic reading requires a generated mapper
`AsEnumerable<T>()`, `AsEnumerableAsync<T>()`, `Single<T>()`, `SingleAsync<T>()` and `AsMultiResultSet<T1, …>()` (two to five type arguments) and `AsMultiResultSetAsync<T1, …>()` SHALL constrain each type argument to `IMapFromDataRecord<T>` and map each row with `T.Map`, without reflection. They SHALL NOT carry `[RequiresUnreferencedCode]` or `[RequiresDynamicCode]`.

#### Scenario: Reading a generated type
- **WHEN** `db.Sql("SELECT Id, Name FROM Product").AsEnumerable<Product>()` is enumerated for a generated `Product`
- **THEN** each row is returned as a `Product` mapped through `IMapFromDataRecord<Product>.Map`

#### Scenario: Reading a type without a generated mapper
- **WHEN** code calls `AsEnumerable<T>()` with a `T` that does not implement `IMapFromDataRecord<T>`
- **THEN** the code does not compile

#### Scenario: Trimmed and AOT-published application
- **WHEN** an application that reads generated types with `AsEnumerableAsync<T>()` is published with Native AOT
- **THEN** the publish reports no trimming or AOT warnings for those calls

### Requirement: Hand-written mapping functions
`AsEnumerable(Func<IDataRecord, T>)` and `AsEnumerableAsync(Func<IDataRecord, T>, CancellationToken)` SHALL map each
row with the given function, for any `T`. `AsMultiResultSet` and `AsMultiResultSetAsync` SHALL have overloads that
take one `Func<IDataRecord, Tn>` per result set, for two to five result sets.

#### Scenario: Type from another assembly
- **WHEN** code reads a type it cannot annotate with `db.Sql(sql).AsEnumerable(r => new Point(r.GetInt32(0), r.GetInt32(1)))`
- **THEN** each row is returned as mapped by the function

#### Scenario: Two result sets with mapping functions
- **WHEN** a command returns two result sets and is read with `AsMultiResultSet(ProductMapper.ToProduct, r => r.GetInt32(0))`
- **THEN** the first collection holds the products and the second the integers, in result set order

### Requirement: No dynamic read API
The library SHALL NOT expose members that return `dynamic` or take a `Func<dynamic, T>`, and `CommandBuilder` SHALL
NOT expose `Select` methods.

#### Scenario: Public surface
- **WHEN** the public API of the 8.0 assembly is inspected
- **THEN** no public member has `dynamic` in its signature and `CommandBuilder` has no member named `Select`
