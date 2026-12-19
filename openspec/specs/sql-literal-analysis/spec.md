# sql-literal-analysis Specification

## Purpose
TBD - created by archiving change sql-literal-analyzer. Update Purpose after archive.
## Requirements
### Requirement: Analysable call chains
The analyzer SHALL analyse a call chain only when it is a single expression that starts with `IDb.Sql(sql)` where `sql` is a compile-time constant, ends in an execution method of `CommandBuilder` (`AsEnumerable`, `Single`, `AsMultiResultSet`, `AsScalar`, `AsNonQuery`, `AsReader`, or their async forms), contains between them only `WithParameter`, `WithParameters`, `WithTimeout` and `InTransaction` calls, and every parameter call in it is `WithParameter` with a constant name (any overload, including the SQL Server table-valued overload) or `WithParameters(arg)` where the static type of `arg` is an anonymous type, a struct or a sealed class. For any other chain it SHALL report nothing.

#### Scenario: Chain split over statements
- **WHEN** code writes `var c = db.Sql("DELETE FROM T WHERE Id = @id"); c.WithParameter("id", 1); c.AsNonQuery();`
- **THEN** no ADONET003, ADONET004 or ADONET005 is reported

#### Scenario: Variable SQL
- **WHEN** code calls `db.Sql(query).WithParameter("id", 1).AsNonQuery()` with a non-constant `query`
- **THEN** no ADONET003, ADONET004 or ADONET005 is reported

#### Scenario: Parameter object of an unsealed class
- **WHEN** the chain calls `WithParameters(person)` and `person`'s static type is an unsealed class
- **THEN** no ADONET003 or ADONET004 is reported

#### Scenario: Prebuilt parameter
- **WHEN** the chain calls `WithParameter(new SqlParameter(...))`
- **THEN** no ADONET003 or ADONET004 is reported

### Requirement: Parameter recognition in SQL
In the SQL text the analyzer SHALL treat `@name` and `:name` as parameters, and SHALL NOT treat as parameters: text inside string literals, quoted identifiers (`"…"`, `[…]`, `` `…` ``) and comments; `@@name`; `::` casts and `:=`; a `:` preceded by an identifier character, digit, `]`, `)` or a closing quote (`'`, `"`, `` ` ``); names the SQL declares itself (`DECLARE @x`, `SET @x`, `@x :=`, `INTO @x`); and, in a statement that starts with `EXEC` or `EXECUTE`, an `@name` directly followed by `=` (a named argument of the procedure). Parameter names SHALL be compared case-insensitively, without their prefix, with the names supplied in the chain (from which a leading `@`, `:` or `?` is removed).

#### Scenario: T-SQL local variable
- **WHEN** the SQL is `DECLARE @n int = 5; SELECT TOP (@n) * FROM T WHERE Id > @id` and the chain supplies `id`
- **THEN** no diagnostic is reported

#### Scenario: Named procedure argument
- **WHEN** the SQL is `EXEC dbo.Archive @before = @cutoff` and the chain supplies `cutoff`
- **THEN** no diagnostic is reported

#### Scenario: PostgreSQL cast
- **WHEN** the SQL is `SELECT @v::int` and the chain supplies `v`
- **THEN** no diagnostic is reported

#### Scenario: Prefix in the supplied name
- **WHEN** the SQL uses `@id` and the chain calls `WithParameter("@id", 1)`
- **THEN** no diagnostic is reported

#### Scenario: Supplied parameter that the SQL assigns
- **WHEN** the SQL is `SET @p = @p + 1; SELECT @p` and the chain supplies `p`
- **THEN** no diagnostic is reported: a name the SQL declares or assigns is neither required nor unused

#### Scenario: JSON key and value
- **WHEN** the SQL is `SELECT JSON_OBJECT('id':p.Id) FROM Product p WHERE p.Id = @id` and the chain supplies `id`
- **THEN** no diagnostic is reported

#### Scenario: Oracle alternative quoting
- **WHEN** the SQL is `SELECT q'[it's :p]' FROM dual WHERE Id = :id` and the chain supplies `id`
- **THEN** no diagnostic is reported: `q'[…]'` (and `nq'…'`, with any delimiter) is a string

### Requirement: SQL the analyzer does not understand
The analyzer SHALL report nothing for SQL that it cannot lex reliably: SQL with an unterminated string, quoted identifier or comment; SQL that contains a backslash directly before a quote (`\'` or `\"`, a MySQL escape); SQL with a `#` that is not directly followed by a name character (a possible MySQL comment); and SQL that contains `CREATE` or `ALTER` followed within eight tokens by `PROCEDURE`, `PROC`, `FUNCTION`, `TRIGGER` or `PACKAGE`. A `#name` that does not follow `FROM`, `INTO`, `JOIN`, `TABLE`, `UPDATE`, `INSERT`, `DELETE`, `EXISTS` or `APPLY` and is not followed by `.` may start a MySQL comment: ADONET003 SHALL NOT report parameters on the rest of its line, and ADONET005 SHALL report nothing when a select item name starts with `#`.

#### Scenario: Malformed SQL
- **WHEN** the SQL is `SELECT 'unterminated, @x` and the chain supplies `y`
- **THEN** no diagnostic is reported

#### Scenario: MySQL backslash escape
- **WHEN** the SQL is `SELECT 'a\' @y \'b' FROM T WHERE Id = @id` and the chain supplies `id`
- **THEN** no diagnostic is reported

#### Scenario: MySQL hash comment
- **WHEN** the SQL is `SELECT Id FROM T WHERE Id = @id # see @x` or `… @id #see @x`, and the chain supplies `id`
- **THEN** no diagnostic is reported

#### Scenario: T-SQL temporary table
- **WHEN** the SQL is `INSERT INTO #t VALUES (@a)` and, on the next line, `SELECT * FROM #t WHERE b = @b`, and the chain supplies only `a`
- **THEN** ADONET003 is reported, naming `b`

#### Scenario: Routine definition
- **WHEN** the SQL is `CREATE PROCEDURE p @a int AS SELECT @a, @b` and the chain supplies `unused`
- **THEN** no diagnostic is reported

### Requirement: ADONET003 unsupplied parameter
The analyzer SHALL report warning ADONET003 at the SQL argument for each parameter the SQL uses that the chain does not supply, naming the parameter.

#### Scenario: Missing parameter
- **WHEN** the SQL is `SELECT * FROM Person WHERE Age >= @age AND City = @city` and the chain calls only `WithParameters(new { age = 18 })`
- **THEN** ADONET003 is reported once, naming `city`

### Requirement: ADONET004 unused parameter
The analyzer SHALL report warning ADONET004 at the parameter call for each supplied parameter that the SQL does not use, naming the parameter. It SHALL NOT run when the SQL uses positional parameters or may use SQLite `$name` parameters, which it does not recognise.

#### Scenario: Unused parameter
- **WHEN** the SQL is `DELETE FROM Person WHERE Id = @id` and the chain calls `WithParameter("id", 1).WithParameter("name", "x")`
- **THEN** ADONET004 is reported at `WithParameter("name", "x")`, naming `name`

#### Scenario: Positional parameters
- **WHEN** the SQL contains `?`, `:1` or `$1` outside strings and comments
- **THEN** no ADONET004 is reported

#### Scenario: SQLite dollar parameters
- **WHEN** a supplied name starts with `$`, or the SQL contains `$name` outside strings and comments
- **THEN** no ADONET004 is reported; ADONET003 still runs

### Requirement: ADONET005 column missing from SELECT list
When the chain reads the result into a `[MapFromDataRecord]` type (`AsEnumerable<T>`, `Single<T>`, their async forms, or `AsEnumerable` with that type's generated `To<Type>` method), and the SQL is a single statement that starts with `SELECT` and has an explicit select list, the analyzer SHALL report warning ADONET005 at the SQL argument for each column the type maps (with the same names the generated mapper uses) that the select list does not return. It SHALL report nothing when the statement starts with `WITH`, when the select list contains `*` or `alias.*`, or when any select item has no name it can determine (an expression without an alias).

#### Scenario: Missing column
- **WHEN** `db.Sql("SELECT Id, Name FROM Product").AsEnumerable<Product>()` is compiled and `Product` also maps `Price`
- **THEN** ADONET005 is reported, naming `Price` and `Product`

#### Scenario: Alias and qualified names
- **WHEN** the SQL is `SELECT p.Id, p.ProductName AS Name, p.Price FROM Product p` and `Product` maps `Id`, `Name` and `Price`
- **THEN** no diagnostic is reported

#### Scenario: Star
- **WHEN** the SQL is `SELECT * FROM Product`
- **THEN** no ADONET005 is reported

#### Scenario: Naming convention
- **WHEN** `Order` is `[MapFromDataRecord(ColumnNamingConvention = NamingConvention.UPPERCASE)]` with property `OrderId`, and the SQL is `SELECT ORDER_ID FROM ORDERS`
- **THEN** no diagnostic is reported for `OrderId`

