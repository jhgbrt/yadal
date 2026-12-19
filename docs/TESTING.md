# Testing: recording commands

When you review a change to data access code, you want to see what it does to the database: which commands ran, with which parameters, and how many rows they touched. A recording gives you that as stable text. Check the text into the repository next to the test, and the diff of a pull request shows how the change affects the database. This is called an approval test or a snapshot test.

## Start a recording

`StartRecording()` on a `Db` (or an `IDb`) returns a `CommandRecording`. Until you dispose it, every command that the `Db` runs is recorded. `ToText()` returns the recording as text:

```csharp
using System.Data;
using Microsoft.Data.Sqlite;
using Net.Code.ADONet;

using var db = new Db("Data Source=:memory:", SqliteFactory.Instance);
db.Execute("CREATE TABLE Product (Id INTEGER PRIMARY KEY, Name TEXT NOT NULL, Price REAL NOT NULL)");
db.Execute("INSERT INTO Product (Id, Name, Price) VALUES (1, 'Apple', 0.5), (2, 'Pear', 0.75)");

using (var recording = db.StartRecording())
{
    db.Sql("UPDATE Product SET Price = @price WHERE Id = @id")
        .WithParameter("price", 0.6, DbType.Double)
        .WithParameter("id", 1, DbType.Int32)
        .AsNonQuery();
    var products = db.Sql("SELECT Id, Name, Price FROM Product").AsEnumerable<Product>().ToList();
    var count = db.Sql("SELECT COUNT(*) FROM Product").AsScalar<int>();
    Console.Write(recording.ToText());
}
// #1 non-query Text: rows affected 1
// UPDATE Product SET Price = @price WHERE Id = @id
//   price (Double, Input) = 0.6
//   id (Int32, Input) = 1
//
// #2 reader Text: rows read 2
// SELECT Id, Name, Price FROM Product
//
// #3 scalar Text: value 2
// SELECT COUNT(*) FROM Product

[MapFromDataRecord]
public partial record Product(int Id, string Name, double Price);
```

Only one recording can be active on a `Db`; `StartRecording()` throws `InvalidOperationException` while one is. Commands that run after `Dispose()` are not recorded, and the entries recorded until then stay readable. A command is recorded when it runs, so a `CommandBuilder` created before `StartRecording()` is recorded too.

Each test has its own `Db`, so tests that run in parallel have separate recordings. A recording keeps every command in memory. It is meant for tests: do not leave one active in production code.

## What is recorded

`CommandRecording.Commands` gives the entries as `RecordedCommand` objects, in the order the commands started:

| Property | Contents |
| --- | --- |
| `Sequence` | the position in the recording, from 1 |
| `Kind` | `Reader`, `Scalar`, `NonQuery`, `Batch` or `BulkCopy` |
| `CommandType`, `CommandText` | as on the command; for a bulk copy, `TableDirect` and the destination table |
| `Parameters` | name, `DbType`, direction and value of each parameter |
| `ParameterSets` | for a batch, the parameters of each command |
| `Columns` | for a bulk copy, the destination columns |
| `RowsAffected` | for a non-query and a batch, the rows affected; for a bulk copy, the rows copied |
| `RowsRead` | for a reader, the rows read per result set; `null` when unknown |
| `ScalarValue` | for a scalar, the value as the provider returned it, before conversion to the type you asked for |
| `ExceptionType` | the type of the exception, when the command failed |
| `Elapsed` | the time from the start to the completion; not in the text |

Details:

- **Parameter names** are recorded as you gave them: `WithParameter("id", …)` gives `id`, `WithParameter("@id", …)` gives `@id`. The CRUD helpers use the property names.
- **`DbType`** is the type the provider reports. Microsoft.Data.Sqlite reports `String` for every parameter that you give without a type, so pass the type with `WithParameter(name, value, dbType)` when you want it in the recording.
- **Values** of input parameters are the values when the command started. Output, InputOutput and ReturnValue parameters show the value after execution, except after `AsReader()` and for a failed command, where they keep the value they had at the start.
- **Rows read** are counted by `AsEnumerable`, `Single`, `AsMultiResultSet`, their async forms and the CRUD helpers. The entry is complete when the enumeration ends, or when it stops early: `First()` records 1 row. For a reader from `AsReader()` or `AsReaderAsync()` the rows are unknown.
- **Failures** record the exception type, and the exception reaches your code as usual. A `MappingException` from the [check before the first row](MAPPING.md#checking-the-result) is recorded as a failure too.
- **Batches.** Each `DbBatch` that `Insert`, `Update` or `Delete` sends (up to 100 commands) is one entry. Where the helpers run one command per item (Oracle, SQLite), each command is an entry. See [Batching](CRUD.md#batching).
- **Bulk copy** (`BulkCopy`, `BulkCopyAsync`, see [SQL Server extras](SQL_SERVER.md)) is one entry with the table, the columns and the rows copied, without values.
- Commands that you run directly on `db.Connection` are not recorded.

Sync and async methods are recorded the same way, so a test gives the same text for both.

## The text format

`ToText()` writes one block per entry, separated by an empty line:

- A header: `#`, the sequence number, the kind (`reader`, `scalar`, `non-query`, `batch`, `bulk-copy`), the command type, and after a colon the outcome. A batch header also gives the number of commands: `#1 batch Text (3 commands): rows affected 3`.
- The command text.
- One line per parameter, indented by two spaces: `name (DbType, Direction) = value`. A batch lists the parameters of each command under `[1]`, `[2]`, and so on. A bulk copy has a line `columns: Id, Name` instead.

The outcome is one of `rows affected 1`, `rows read 3` (`rows read 3, 0` for two result sets, `rows read unknown` for `AsReader`), `value 42`, `rows copied 1000`, `failed Microsoft.Data.Sqlite.SqliteException` (the full name of the exception type) or `not completed`.

Values are written in the invariant culture, whatever the culture of the test machine:

| Value | Text |
| --- | --- |
| `null`, `DBNull.Value` | `NULL` |
| `string`, `char` | in single quotes, quotes doubled: `'O''Brien'` |
| `bool` | `true`, `false` |
| numbers | `12.5`, `-7` |
| `DateTime` | `2024-01-02T03:04:05`, with `Z` for UTC |
| `DateTimeOffset` | `2024-01-02T03:04:05+02:00` |
| `DateOnly`, `TimeOnly`, `TimeSpan` | `2024-01-02`, `13:04:05`, `1.02:03:04` |
| `Guid` | `0f8fad5b-d9cb-469f-a165-70867728950e` |
| `byte[]` | its length: `<16 bytes>` |
| an enum | its name |

Line endings are `\n`, also inside the command text and string values. Elapsed times are not written. The same commands with the same values give the same text on every run and every machine. The format is part of the public API: a change to it needs a major version.

## Generated keys, timestamps and secrets

Values that change on every run, such as a key the database generates or the current time, make the text change too. `RecordingOptions.ReplaceValue` replaces the text of a value. It gets the entry and the parameter name, or `null` for the scalar result of the entry, and returns the text to write, or `null` to write the value as usual:

```csharp
using System.Data;
using Microsoft.Data.Sqlite;
using Net.Code.ADONet;

using var db = new Db("Data Source=:memory:", SqliteFactory.Instance);
db.Execute("CREATE TABLE Note (Id INTEGER PRIMARY KEY AUTOINCREMENT, Text TEXT NOT NULL, CreatedAt TEXT NOT NULL)");

var options = new RecordingOptions
{
    ReplaceValue = (entry, name) => name switch
    {
        "createdAt" => "<now>",
        null when entry.CommandText.Contains("last_insert_rowid()") => "<id>",
        _ => null
    }
};

using (var recording = db.StartRecording(options))
{
    var id = db.Sql("INSERT INTO Note (Text, CreatedAt) VALUES (@text, @createdAt); SELECT last_insert_rowid()")
        .WithParameter("text", "Buy milk", DbType.String)
        .WithParameter("createdAt", DateTime.UtcNow, DbType.DateTime)
        .AsScalar<long>();
    Console.Write(recording.ToText());
}
// #1 scalar Text: value <id>
// INSERT INTO Note (Text, CreatedAt) VALUES (@text, @createdAt); SELECT last_insert_rowid()
//   text (String, Input) = 'Buy milk'
//   createdAt (DateTime, Input) = <now>
```

The replacement only changes the text; `Commands` still holds the real values. To leave out every value, for example when they contain personal data, set `IncludeValues = false`: each parameter value and scalar result is then written as `?`.

## An approval test with a file compare

You need no library for an approval test. Compare the text with a file that you checked in. When they differ, write the new text next to it and fail. Review the difference; when the change is right, replace the approved file with the received one.

```csharp
using System.Data;
using System.Runtime.CompilerServices;
using Microsoft.Data.Sqlite;
using Net.Code.ADONet;

using var db = new Db("Data Source=:memory:", SqliteFactory.Instance);
db.Execute("CREATE TABLE Product (Id INTEGER PRIMARY KEY, Name TEXT NOT NULL)");
db.Execute("INSERT INTO Product (Id, Name) VALUES (1, 'Apple')");

string text;
using (var recording = db.StartRecording())
{
    RenameProduct(db, 1, "Green apple");
    text = recording.ToText();
}

// the first run has no approved file
try
{
    Approve(text, "RenameProduct");
}
catch (Exception e)
{
    Console.WriteLine(e.Message);
}
// RenameProduct.received.txt differs from RenameProduct.approved.txt

// after review, the received file becomes the approved file
File.Move("RenameProduct.received.txt", "RenameProduct.approved.txt");
Approve(text, "RenameProduct");
Console.WriteLine("approved"); // approved

static void RenameProduct(IDb db, int id, string name)
    => db.Sql("UPDATE Product SET Name = @name WHERE Id = @id")
        .WithParameter("name", name, DbType.String)
        .WithParameter("id", id, DbType.Int32)
        .AsNonQuery();

// Keeps the files next to the test source file. With an empty path (no source file), the current folder.
static void Approve(string text, string name, [CallerFilePath] string sourceFile = "")
{
    var folder = Path.GetDirectoryName(sourceFile) ?? "";
    var approved = Path.Combine(folder, name + ".approved.txt");
    var received = Path.Combine(folder, name + ".received.txt");
    if (File.Exists(approved) && File.ReadAllText(approved).ReplaceLineEndings("\n") == text)
    {
        File.Delete(received);
        return;
    }
    File.WriteAllText(received, text);
    throw new Exception($"{received} differs from {approved}");
}
```

In a test project, call `Approve(recording.ToText(), nameof(YourTest))` at the end of the test. Mark `*.received.txt` in `.gitignore`. Approval test libraries such as Verify or ApprovalTests do the same with a diff tool; pass them the string from `ToText()`.
