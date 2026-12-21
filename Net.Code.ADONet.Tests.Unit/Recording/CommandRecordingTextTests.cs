#nullable enable

using System;
using System.Data;
using System.Globalization;
using System.Linq;
using Microsoft.Data.Sqlite;

namespace Net.Code.ADONet.Tests.Unit.Recording;

public class CommandRecordingTextTests
{
    private static RecordedParameter P(string name, DbType dbType, object? value, ParameterDirection direction = ParameterDirection.Input)
        => new(name, dbType, direction, value);

    private static RecordedCommand NonQuery(CommandRecording recording, string text, params RecordedParameter[] parameters)
        => recording.Begin(RecordedCommandKind.NonQuery, CommandType.Text, text, parameters)!;

    [Test]
    public async Task Empty_recording_is_empty_text()
    {
        var recording = new CommandRecording(null);
        await Assert.That(recording.ToText()).IsEqualTo("");
    }

    [Test]
    public async Task NonQuery_header_text_and_parameters()
    {
        var recording = new CommandRecording(null);
        NonQuery(recording, "UPDATE Person SET Name = @name WHERE Id = @id",
            P("name", DbType.String, "Jane"), P("id", DbType.Int32, 42)).CompleteNonQuery(1);

        await Assert.That(recording.ToText()).IsEqualTo("#1 non-query Text: rows affected 1\n" +
            "UPDATE Person SET Name = @name WHERE Id = @id\n" +
            "  name (String, Input) = 'Jane'\n" +
            "  id (Int32, Input) = 42\n");
    }

    [Test]
    public async Task Entries_in_order_separated_by_blank_line()
    {
        var recording = new CommandRecording(null);
        NonQuery(recording, "DELETE FROM A").CompleteNonQuery(0);
        recording.Begin(RecordedCommandKind.Reader, CommandType.Text, "SELECT * FROM Product", [])!.CompleteRowsRead([3]);
        recording.Begin(RecordedCommandKind.Scalar, CommandType.StoredProcedure, "GetCount", [])!.CompleteScalar(7L);

        await Assert.That(recording.ToText()).IsEqualTo("#1 non-query Text: rows affected 0\n" +
            "DELETE FROM A\n" +
            "\n" +
            "#2 reader Text: rows read 3\n" +
            "SELECT * FROM Product\n" +
            "\n" +
            "#3 scalar StoredProcedure: value 7\n" +
            "GetCount\n");
        await Assert.That(recording.Commands.Select(c => c.Sequence)).IsEquivalentTo([1, 2, 3], CollectionOrdering.Matching);
    }

    [Test]
    public async Task Reader_outcomes()
    {
        var recording = new CommandRecording(null);
        recording.Begin(RecordedCommandKind.Reader, CommandType.Text, "SELECT 1; SELECT 2", [])!.CompleteRowsRead([3, 0, 2]);
        recording.Begin(RecordedCommandKind.Reader, CommandType.Text, "SELECT 3", [])!.CompleteUnknown();

        await Assert.That(recording.ToText()).IsEqualTo("#1 reader Text: rows read 3, 0, 2\n" +
            "SELECT 1; SELECT 2\n" +
            "\n" +
            "#2 reader Text: rows read unknown\n" +
            "SELECT 3\n");
    }

    [Test]
    public async Task Failed_command_shows_exception_type()
    {
        var recording = new CommandRecording(null);
        NonQuery(recording, "INSERT INTO Nope VALUES (1)").Fail(new InvalidOperationException("boom"));

        await Assert.That(recording.ToText()).IsEqualTo("#1 non-query Text: failed System.InvalidOperationException\n" +
            "INSERT INTO Nope VALUES (1)\n");
        await Assert.That(recording.Commands[0].ExceptionType).IsEqualTo(typeof(InvalidOperationException));
    }

    [Test]
    public async Task Incomplete_entry()
    {
        var recording = new CommandRecording(null);
        NonQuery(recording, "SELECT 1");
        await Assert.That(recording.ToText()).IsEqualTo("#1 non-query Text: not completed\nSELECT 1\n");
        await Assert.That(recording.Commands[0].IsCompleted).IsFalse();
    }

    [Test]
    public async Task First_completion_wins()
    {
        var recording = new CommandRecording(null);
        var entry = recording.Begin(RecordedCommandKind.Reader, CommandType.Text, "SELECT 1", [])!;
        entry.CompleteRowsRead([2]);
        entry.CompleteRowsRead([5]);
        entry.Fail(new InvalidOperationException());
        await Assert.That(entry.RowsRead!).IsEquivalentTo([2], CollectionOrdering.Matching);
        await Assert.That(entry.ExceptionType).IsNull();
    }

    [Test]
    public async Task Batch_lists_every_parameter_set()
    {
        var recording = new CommandRecording(null);
        recording.BeginBatch(CommandType.Text, "INSERT INTO Person (Id, Name) VALUES (@Id, @Name)",
        [
            [P("Id", DbType.Int32, 1), P("Name", DbType.String, "A")],
            [P("Id", DbType.Int32, 2), P("Name", DbType.String, "B")],
            [P("Id", DbType.Int32, 3), P("Name", DbType.String, null)],
        ])!.CompleteNonQuery(3);

        await Assert.That(recording.ToText()).IsEqualTo("#1 batch Text (3 commands): rows affected 3\n" +
            "INSERT INTO Person (Id, Name) VALUES (@Id, @Name)\n" +
            "  [1]\n" +
            "    Id (Int32, Input) = 1\n" +
            "    Name (String, Input) = 'A'\n" +
            "  [2]\n" +
            "    Id (Int32, Input) = 2\n" +
            "    Name (String, Input) = 'B'\n" +
            "  [3]\n" +
            "    Id (Int32, Input) = 3\n" +
            "    Name (String, Input) = NULL\n");
        var entry = recording.Commands[0];
        await Assert.That(entry.CommandCount).IsEqualTo(3);
        await Assert.That(entry.ParameterSets.Count).IsEqualTo(3);
        await Assert.That(entry.Parameters).IsEmpty();
    }

    [Test]
    public async Task Bulk_copy_shows_table_columns_and_rows_without_values()
    {
        var recording = new CommandRecording(null);
        recording.BeginBulkCopy("dbo.Person", ["Id", "Name"])!.CompleteNonQuery(1000);

        await Assert.That(recording.ToText()).IsEqualTo("#1 bulk-copy TableDirect: rows copied 1000\n" +
            "dbo.Person\n" +
            "  columns: Id, Name\n");
        var entry = recording.Commands[0];
        await Assert.That(entry.Kind).IsEqualTo(RecordedCommandKind.BulkCopy);
        await Assert.That(entry.RowsAffected).IsEqualTo(1000);
        await Assert.That(entry.Columns).IsEquivalentTo(["Id", "Name"], CollectionOrdering.Matching);
        await Assert.That(entry.Parameters).IsEmpty();
    }

    [Test]
    public async Task Line_endings_in_command_text_are_normalized()
    {
        var recording = new CommandRecording(null);
        NonQuery(recording, "UPDATE A\r\nSET B = 1\rWHERE C = 'x\r\ny'\r\n", P("p", DbType.String, "line1\r\nline2")).CompleteNonQuery(1);

        var text = recording.ToText();
        await Assert.That(text).DoesNotContain("\r");
        await Assert.That(text).IsEqualTo("#1 non-query Text: rows affected 1\n" +
            "UPDATE A\nSET B = 1\nWHERE C = 'x\ny'\n" +
            "  p (String, Input) = 'line1\nline2'\n");
    }

    [Test]
    public async Task Elapsed_time_is_recorded_but_not_written()
    {
        var recording = new CommandRecording(null);
        var entry = NonQuery(recording, "SELECT 1");
        System.Threading.Thread.Sleep(5);
        entry.CompleteNonQuery(0);
        await Assert.That(entry.Elapsed > TimeSpan.Zero).IsTrue();
        await Assert.That(recording.ToText()).IsEqualTo("#1 non-query Text: rows affected 0\nSELECT 1\n");
    }

    public static TheoryData<object?, DbType, string> Values() => new()
    {
        { null, DbType.String, "NULL" },
        { DBNull.Value, DbType.Int32, "NULL" },
        { "Jane", DbType.String, "'Jane'" },
        { "O'Brien", DbType.String, "'O''Brien'" },
        { "", DbType.String, "''" },
        { 'x', DbType.StringFixedLength, "'x'" },
        { '\'', DbType.StringFixedLength, "''''" },
        { true, DbType.Boolean, "true" },
        { false, DbType.Boolean, "false" },
        { 42, DbType.Int32, "42" },
        { -7L, DbType.Int64, "-7" },
        { (byte)255, DbType.Byte, "255" },
        { 12.5m, DbType.Decimal, "12.5" },
        { 1234567.25d, DbType.Double, "1234567.25" },
        { 0.1f, DbType.Single, "0.1" },
        { new byte[16], DbType.Binary, "<16 bytes>" },
        { new byte[0], DbType.Binary, "<0 bytes>" },
        { new DateTime(2024, 1, 2, 3, 4, 5), DbType.DateTime, "2024-01-02T03:04:05" },
        { new DateTime(2024, 1, 2, 3, 4, 5, DateTimeKind.Utc), DbType.DateTime, "2024-01-02T03:04:05Z" },
        { new DateTime(2024, 1, 2, 3, 4, 5, DateTimeKind.Local), DbType.DateTime, "2024-01-02T03:04:05" },
        { new DateTime(2024, 1, 2, 3, 4, 5, 120), DbType.DateTime2, "2024-01-02T03:04:05.12" },
        { new DateTimeOffset(2024, 1, 2, 3, 4, 5, TimeSpan.FromHours(2)), DbType.DateTimeOffset, "2024-01-02T03:04:05+02:00" },
        { new DateTimeOffset(2024, 1, 2, 3, 4, 5, 500, TimeSpan.Zero), DbType.DateTimeOffset, "2024-01-02T03:04:05.5+00:00" },
        { new DateOnly(2024, 1, 2), DbType.Date, "2024-01-02" },
        { new TimeOnly(13, 4, 5), DbType.Time, "13:04:05" },
        { new TimeSpan(1, 2, 3, 4), DbType.Time, "1.02:03:04" },
        { new Guid("0f8fad5b-d9cb-469f-a165-70867728950e"), DbType.Guid, "0f8fad5b-d9cb-469f-a165-70867728950e" },
        { DayOfWeek.Monday, DbType.Int32, "Monday" },
    };

    [Test]
    [MethodDataSource(nameof(Values))]
    public async Task Value_formats(object? value, DbType dbType, string expected)
    {
        var recording = new CommandRecording(null);
        NonQuery(recording, "X", P("v", dbType, value)).CompleteNonQuery(0);
        await Assert.That(recording.ToText()).IsEqualTo($"#1 non-query Text: rows affected 0\nX\n  v ({dbType}, Input) = {expected}\n");
    }

    [Test]
    [MethodDataSource(nameof(Values))]
    public async Task Scalar_value_formats(object? value, DbType dbType, string expected)
    {
        _ = dbType;
        var recording = new CommandRecording(null);
        recording.Begin(RecordedCommandKind.Scalar, CommandType.Text, "X", [])!.CompleteScalar(value);
        await Assert.That(recording.ToText()).IsEqualTo($"#1 scalar Text: value {expected}\nX\n");
    }

    [Test]
    public async Task Directions_are_written()
    {
        var recording = new CommandRecording(null);
        recording.Begin(RecordedCommandKind.NonQuery, CommandType.StoredProcedure, "Proc",
        [
            P("a", DbType.Int32, 1, ParameterDirection.Input),
            P("b", DbType.Int32, null, ParameterDirection.Output),
            P("c", DbType.Int32, 2, ParameterDirection.InputOutput),
            P("d", DbType.Int32, null, ParameterDirection.ReturnValue),
        ])!.CompleteNonQuery(-1);

        await Assert.That(recording.ToText()).IsEqualTo("#1 non-query StoredProcedure: rows affected -1\n" +
            "Proc\n" +
            "  a (Int32, Input) = 1\n" +
            "  b (Int32, Output) = NULL\n" +
            "  c (Int32, InputOutput) = 2\n" +
            "  d (Int32, ReturnValue) = NULL\n");
    }

    [Test]
    public async Task Invariant_culture_under_comma_decimal_culture()
    {
        var previous = CultureInfo.CurrentCulture;
        var previousUi = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("nl-BE");
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("nl-BE");
            await Assert.That(12.5m.ToString(CultureInfo.CurrentCulture)).IsEqualTo("12,5"); // the culture really is comma-decimal

            var recording = new CommandRecording(null);
            NonQuery(recording, "X",
                P("price", DbType.Decimal, 12.5m),
                P("ratio", DbType.Double, 0.25d),
                P("big", DbType.Int64, 1234567890L),
                P("at", DbType.DateTime, new DateTime(2024, 12, 31, 23, 59, 59))).CompleteNonQuery(1);
            recording.Begin(RecordedCommandKind.Scalar, CommandType.Text, "Y", [])!.CompleteScalar(1.5d);
            recording.Begin(RecordedCommandKind.Reader, CommandType.Text, "Z", [])!.CompleteRowsRead([1000, 2]);

            await Assert.That(recording.ToText()).IsEqualTo("#1 non-query Text: rows affected 1\n" +
                "X\n" +
                "  price (Decimal, Input) = 12.5\n" +
                "  ratio (Double, Input) = 0.25\n" +
                "  big (Int64, Input) = 1234567890\n" +
                "  at (DateTime, Input) = 2024-12-31T23:59:59\n" +
                "\n" +
                "#2 scalar Text: value 1.5\n" +
                "Y\n" +
                "\n" +
                "#3 reader Text: rows read 1000, 2\n" +
                "Z\n");
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
            CultureInfo.CurrentUICulture = previousUi;
        }
    }

    [Test]
    public async Task Values_off_writes_question_marks()
    {
        var recording = new CommandRecording(new RecordingOptions { IncludeValues = false });
        NonQuery(recording, "UPDATE P SET N = @n WHERE Id = @id",
            P("n", DbType.String, "secret"), P("id", DbType.Int32, null)).CompleteNonQuery(1);
        recording.Begin(RecordedCommandKind.Scalar, CommandType.Text, "SELECT 1", [])!.CompleteScalar(1);
        recording.BeginBatch(CommandType.Text, "B", [[P("x", DbType.Int32, 1)]])!.CompleteNonQuery(1);

        await Assert.That(recording.ToText()).IsEqualTo("#1 non-query Text: rows affected 1\n" +
            "UPDATE P SET N = @n WHERE Id = @id\n" +
            "  n (String, Input) = ?\n" +
            "  id (Int32, Input) = ?\n" +
            "\n" +
            "#2 scalar Text: value ?\n" +
            "SELECT 1\n" +
            "\n" +
            "#3 batch Text (1 command): rows affected 1\n" +
            "B\n" +
            "  [1]\n" +
            "    x (Int32, Input) = ?\n");
        await Assert.That(recording.Commands[0].Parameters[0].Value).IsEqualTo("secret");
    }

    [Test]
    public async Task Values_are_included_by_default()
    {
        await Assert.That(new RecordingOptions().IncludeValues).IsTrue();
        await Assert.That(new RecordingOptions().ReplaceValue).IsNull();
        await Assert.That(new CommandRecording(null).Options.IncludeValues).IsTrue();
    }

    [Test]
    public async Task Replaced_parameter_value_affects_only_text()
    {
        var createdAt = new DateTime(2024, 5, 6, 7, 8, 9);
        var recording = new CommandRecording(new RecordingOptions
        {
            ReplaceValue = (entry, name) => name == "createdAt" ? "<now>" : null
        });
        NonQuery(recording, "INSERT INTO T (Name, CreatedAt) VALUES (@name, @createdAt)",
            P("name", DbType.String, "x"), P("createdAt", DbType.DateTime, createdAt)).CompleteNonQuery(1);

        await Assert.That(recording.ToText()).IsEqualTo("#1 non-query Text: rows affected 1\n" +
            "INSERT INTO T (Name, CreatedAt) VALUES (@name, @createdAt)\n" +
            "  name (String, Input) = 'x'\n" +
            "  createdAt (DateTime, Input) = <now>\n");
        await Assert.That(recording.Commands[0].Parameters[1].Value).IsEqualTo(createdAt);
    }

    [Test]
    public async Task Replaced_scalar_result()
    {
        async Task<string> Run(int generatedId)
        {
            var recording = new CommandRecording(new RecordingOptions
            {
                ReplaceValue = (entry, name) => name is null && entry.CommandText.Contains("SCOPE_IDENTITY") ? "<id>" : null
            });
            NonQuery(recording, "SELECT 1").CompleteNonQuery(0);
            recording.Begin(RecordedCommandKind.Scalar, CommandType.Text, "INSERT INTO T (N) VALUES (@n); SELECT SCOPE_IDENTITY()",
                [P("n", DbType.String, "a")])!.CompleteScalar(generatedId);
            recording.Begin(RecordedCommandKind.Scalar, CommandType.Text, "SELECT COUNT(*) FROM T", [])!.CompleteScalar(5);
            await Assert.That(recording.Commands[1].ScalarValue).IsEqualTo(generatedId);
            return recording.ToText();
        }

        var first = await Run(17);
        var second = await Run(18);
        await Assert.That(second).IsEqualTo(first);
        await Assert.That(first).IsEqualTo("#1 non-query Text: rows affected 0\n" +
            "SELECT 1\n" +
            "\n" +
            "#2 scalar Text: value <id>\n" +
            "INSERT INTO T (N) VALUES (@n); SELECT SCOPE_IDENTITY()\n" +
            "  n (String, Input) = 'a'\n" +
            "\n" +
            "#3 scalar Text: value 5\n" +
            "SELECT COUNT(*) FROM T\n");
    }

    [Test]
    public async Task Replace_applies_to_every_parameter_set_of_a_batch()
    {
        var recording = new CommandRecording(new RecordingOptions
        {
            ReplaceValue = (entry, name) => name == "Id" ? "<id>" : null
        });
        recording.BeginBatch(CommandType.Text, "B", [[P("Id", DbType.Int32, 1)], [P("Id", DbType.Int32, 2)]])!.CompleteNonQuery(2);
        await Assert.That(recording.ToText()).IsEqualTo("#1 batch Text (2 commands): rows affected 2\n" +
            "B\n" +
            "  [1]\n" +
            "    Id (Int32, Input) = <id>\n" +
            "  [2]\n" +
            "    Id (Int32, Input) = <id>\n");
    }

    [Test]
    public async Task Same_commands_same_text()
    {
        string Run()
        {
            var recording = new CommandRecording(null);
            NonQuery(recording, "UPDATE A SET B = @b", P("b", DbType.Decimal, 1.5m)).CompleteNonQuery(2);
            recording.Begin(RecordedCommandKind.Reader, CommandType.Text, "SELECT * FROM A", [])!.CompleteRowsRead([2]);
            return recording.ToText();
        }
        await Assert.That(Run()).IsEqualTo(Run());
    }

    [Test]
    public async Task Begin_from_command_captures_type_text_and_parameters()
    {
        using var command = new SqliteCommand("UPDATE Person SET Name = @name WHERE Id = @id");
        command.Parameters.Add(new SqliteParameter("@name", "Jane") { DbType = DbType.String });
        command.Parameters.Add(new SqliteParameter("@id", 42) { DbType = DbType.Int32 });

        var recording = new CommandRecording(null);
        var entry = recording.Begin(RecordedCommandKind.NonQuery, command)!;
        command.Parameters["@name"].Value = "changed later";

        await Assert.That(entry.CommandType).IsEqualTo(CommandType.Text);
        await Assert.That(entry.CommandText).IsEqualTo("UPDATE Person SET Name = @name WHERE Id = @id");
        await Assert.That(entry.Parameters.Select(p => p.Name)).IsEquivalentTo(["@name", "@id"], CollectionOrdering.Matching);
        await Assert.That(entry.Parameters[0].Value).IsEqualTo("Jane");
        await Assert.That(entry.Parameters[1].DbType).IsEqualTo(DbType.Int32);
        await Assert.That(entry.Parameters[1].Direction).IsEqualTo(ParameterDirection.Input);
        await Assert.That(entry.CommandCount).IsEqualTo(1);
    }

    [Test]
    public async Task Dispose_stops_recording_and_keeps_entries()
    {
        var disposed = 0;
        var recording = new CommandRecording(null, _ => disposed++);
        await Assert.That(recording.IsRecording).IsTrue();
        NonQuery(recording, "A").CompleteNonQuery(1);

        recording.Dispose();
        recording.Dispose();

        await Assert.That(disposed).IsEqualTo(1);
        await Assert.That(recording.IsRecording).IsFalse();
        await Assert.That(recording.Begin(RecordedCommandKind.NonQuery, CommandType.Text, "B", [])).IsNull();
        await Assert.That(recording.BeginBatch(CommandType.Text, "B", [])).IsNull();
        await Assert.That(recording.BeginBulkCopy("T", [])).IsNull();
        await Assert.That(recording.Commands).HasSingleItem();
        await Assert.That(recording.ToText()).IsEqualTo("#1 non-query Text: rows affected 1\nA\n");
    }

    [Test]
    public async Task Commands_is_a_snapshot()
    {
        var recording = new CommandRecording(null);
        NonQuery(recording, "A");
        var snapshot = recording.Commands;
        NonQuery(recording, "B");
        await Assert.That(snapshot).HasSingleItem();
        await Assert.That(recording.Commands.Count).IsEqualTo(2);
    }
}
