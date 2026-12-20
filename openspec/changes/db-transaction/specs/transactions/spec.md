## Purpose

Lets a unit of work begin a transaction through the `Db` so that every command the `Db` executes runs in it, without
passing the transaction to each command, CRUD helper or bulk copy.

## ADDED Requirements

### Requirement: Begin a transaction through the Db
`IDb.BeginTransaction` and `IDb.BeginTransactionAsync` SHALL open the connection if it is not open, begin a transaction
on it with the requested isolation level (the provider's default when unspecified) and return the provider's
`DbTransaction`. The transaction SHALL stay active for the `Db` until it is committed, rolled back or disposed. Beginning
a transaction while one begun through the same `Db` is active SHALL throw `InvalidOperationException`. A `Db` created on
an external connection SHALL behave the same way.

#### Scenario: Commit
- **WHEN** a caller begins a transaction through the `Db`, executes an insert without `InTransaction`, and commits
- **THEN** the row is stored

#### Scenario: Rollback
- **WHEN** a caller begins a transaction through the `Db`, executes an insert without `InTransaction`, and rolls back
- **THEN** the row is not stored

#### Scenario: Second transaction
- **WHEN** `BeginTransaction` is called while a transaction begun through the same `Db` is active
- **THEN** it throws `InvalidOperationException`

#### Scenario: After completion
- **WHEN** a transaction begun through the `Db` has been committed, rolled back or disposed
- **THEN** a new transaction can be begun, and commands executed in between run without a transaction

### Requirement: Commands run in the Db's transaction
While a transaction begun through the `Db` is active, every command the `Db` executes SHALL run in it: commands from
`Sql`, `StoredProcedure` and `Execute`, sync and async, including commands built before the transaction began; the CRUD
helpers, including their batched statements, when called without a transaction; and SQL Server bulk copy when called
without a transaction. On SQL Server and MySQL, such a command SHALL NOT fail for lacking the transaction.

#### Scenario: SQL Server unit of work
- **WHEN** on SQL Server a caller begins a transaction through the `Db` and runs `Sql(...).AsNonQuery()`, `InsertAsync`
  and `BulkCopy` without passing the transaction, then commits
- **THEN** all three succeed and their rows are stored

#### Scenario: Command built before the transaction
- **WHEN** a caller creates `db.Sql(...)`, then begins a transaction through the `Db`, then executes the command and
  rolls back
- **THEN** the command's change is rolled back

### Requirement: Explicit transactions
`InTransaction` and the `transaction` parameters of the CRUD helpers and bulk copy SHALL keep their behaviour. A
transaction started on `db.Connection` directly SHALL NOT be attached to commands automatically. While a transaction
begun through the `Db` is active, executing a command with a different transaction SHALL throw
`InvalidOperationException`; passing the same transaction SHALL be allowed.

#### Scenario: Same transaction passed explicitly
- **WHEN** a caller passes the transaction returned by `BeginTransaction` to `InTransaction` or a CRUD helper
- **THEN** the command executes in that transaction

#### Scenario: Different transaction
- **WHEN** a transaction begun through the `Db` is active and a command is executed with `InTransaction` on another
  transaction
- **THEN** it throws `InvalidOperationException` and the command is not executed

#### Scenario: Transaction from the connection
- **WHEN** a caller starts a transaction with `db.Connection.BeginTransaction()` and executes a command without
  `InTransaction`
- **THEN** the command does not get the transaction, as before this change
