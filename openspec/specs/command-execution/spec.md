# command-execution Specification

## Purpose
Keeps the methods that run a command predictable: one asynchronous method per operation, with optional cancellation, and
the same operations in synchronous and asynchronous form.

## Requirements

### Requirement: One async method per operation with optional cancellation
Each asynchronous operation on `IDb`, `CommandBuilder` and the extension classes SHALL be a single method whose last
parameter is `CancellationToken cancellationToken = default`. There SHALL NOT be a second overload that differs only by
omitting the token.

#### Scenario: Call without a token
- **WHEN** code calls `db.Sql(sql).AsNonQueryAsync()`
- **THEN** it compiles and runs with `CancellationToken.None`

#### Scenario: Cancelled token
- **WHEN** code calls `db.Sql(sql).AsScalarAsync<int>(token)` with a cancelled token
- **THEN** the call throws `OperationCanceledException` (or a subclass) without returning a result

### Requirement: Sync and async forms mirror each other
Every read operation on `CommandBuilder` (`AsEnumerable`, `Single`, `AsMultiResultSet`, `AsScalar`, `AsNonQuery`, `AsReader`) SHALL exist in a synchronous form and an asynchronous form whose name adds the suffix `Async`, with the same parameters apart from the cancellation token.

#### Scenario: Matching pairs
- **WHEN** the public methods of `CommandBuilder` are listed
- **THEN** for each read method `X` there is a method `XAsync`, and for each `XAsync` there is an `X`, with the same
  type parameters, constraints and parameters apart from `cancellationToken`
