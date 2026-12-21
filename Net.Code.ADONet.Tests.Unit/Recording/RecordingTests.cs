#nullable enable

using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;
using Microsoft.Data.Sqlite;

namespace Net.Code.ADONet.Tests.Unit.Recording;

[MapFromDataRecord]
public partial record RecordedProduct(int Id, string Name, double Price);

[MapFromDataRecord]
public partial record RecordedName(string Name);

public class RecordedItem
{
    public int Id { get; set; }
    public string? Name { get; set; }
}

/// <summary>Starting and stopping a recording, and what one command records (SQLite).</summary>
public class RecordingTests
{
    static Db Sqlite()
    {
        var db = new Db("Data Source=:memory:", SqliteFactory.Instance);
        db.Execute("CREATE TABLE Product (Id INTEGER PRIMARY KEY, Name TEXT NOT NULL, Price REAL NOT NULL)");
        db.Execute("INSERT INTO Product (Id, Name, Price) VALUES (1, 'A', 1.5), (2, 'B', 2.5), (3, 'C', 3.5)");
        return db;
    }

    // 2.1 start, stop, order

    [Test]
    public async Task Recording_a_unit_of_work()
    {
        using var db = Sqlite();
        using (var recording = db.StartRecording())
        {
            db.Sql("INSERT INTO Product (Id, Name, Price) VALUES (@id, @name, @price)")
                .WithParameter("id", 4).WithParameter("name", "D").WithParameter("price", 4.5)
                .AsNonQuery();
            var products = db.Sql("SELECT Id, Name, Price FROM Product").AsEnumerable<RecordedProduct>().ToList();
            await Assert.That(products.Count).IsEqualTo(4);

            await Assert.That(recording.Commands.Select(c => (c.Sequence, c.Kind))).IsEquivalentTo([(1, RecordedCommandKind.NonQuery), (2, RecordedCommandKind.Reader)], CollectionOrdering.Matching);
        }
    }

    [Test]
    public async Task Commands_before_the_recording_are_not_recorded()
    {
        using var db = Sqlite();
        using var recording = db.StartRecording();
        await Assert.That(recording.Commands).IsEmpty();
    }

    [Test]
    public async Task Second_recording_throws_while_one_is_active()
    {
        using var db = Sqlite();
        using var first = db.StartRecording();
        await Assert.That(() => db.StartRecording()).ThrowsExactly<InvalidOperationException>();
        await Assert.That(first.IsRecording).IsTrue();
    }

    [Test]
    public async Task New_recording_after_dispose()
    {
        using var db = Sqlite();
        var first = db.StartRecording();
        first.Dispose();
        using var second = db.StartRecording();
        db.Execute("DELETE FROM Product WHERE Id = 3");
        await Assert.That(first.Commands).IsEmpty();
        await Assert.That(second.Commands).HasSingleItem();
    }

    [Test]
    public async Task Commands_after_dispose_are_not_recorded_and_entries_stay_readable()
    {
        using var db = Sqlite();
        var recording = db.StartRecording();
        db.Execute("DELETE FROM Product WHERE Id = 3");
        recording.Dispose();
        db.Execute("DELETE FROM Product WHERE Id = 2");

        var entry = await Assert.That(recording.Commands).HasSingleItem();
        await Assert.That(entry.CommandText).IsEqualTo("DELETE FROM Product WHERE Id = 3");
        await Assert.That(recording.ToText()).IsEqualTo("#1 non-query Text: rows affected 1\nDELETE FROM Product WHERE Id = 3\n");
    }

    [Test]
    public async Task A_command_built_before_the_recording_is_recorded_when_it_runs()
    {
        using var db = Sqlite();
        var command = db.Sql("DELETE FROM Product WHERE Id = 3");
        using var recording = db.StartRecording();
        command.AsNonQuery();
        await Assert.That(recording.Commands).HasSingleItem();
    }

    [Test]
    public async Task Each_Db_has_its_own_recording()
    {
        using var db1 = Sqlite();
        using var db2 = Sqlite();
        using var recording1 = db1.StartRecording();
        using var recording2 = db2.StartRecording();
        db1.Execute("DELETE FROM Product WHERE Id = 1");
        db2.Execute("DELETE FROM Product WHERE Id = 2");
        db2.Execute("DELETE FROM Product WHERE Id = 3");
        await Assert.That(recording1.Commands).HasSingleItem();
        await Assert.That(recording2.Commands.Count).IsEqualTo(2);
    }

    [Test]
    public async Task Recording_through_the_IDb_interface()
    {
        using var db = Sqlite();
        IDb idb = db;
        using var recording = idb.StartRecording(new RecordingOptions { IncludeValues = false });
        idb.Execute("DELETE FROM Product WHERE Id = 1");
        await Assert.That(recording.Commands).HasSingleItem();
        await Assert.That(recording.Options.IncludeValues).IsFalse();
    }

    [Test]
    public async Task A_builder_without_a_Db_is_not_recorded()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        using var command = new CommandBuilder(connection.CreateCommand(), DbConfig.SQLite).WithCommandText("SELECT 1");
        await Assert.That(command.AsScalar()).IsEqualTo(1L);
    }

    static void Work(Db db)
    {
        db.Sql("UPDATE Product SET Name = @name WHERE Id = @id").WithParameter("name", "X").WithParameter("id", 1).AsNonQuery();
        db.Sql("SELECT COUNT(*) FROM Product").AsScalar<int>();
        db.Sql("SELECT Id, Name, Price FROM Product").AsEnumerable<RecordedProduct>().ToList();
        db.Sql("SELECT Id, Name, Price FROM Product WHERE Id = @id").WithParameter("id", 2).Single<RecordedProduct>();
        db.Sql("SELECT Name FROM Product").AsEnumerable(r => r.GetString(0)).ToList();
        db.Sql("SELECT Id, Name, Price FROM Product; SELECT Name FROM Product WHERE Id > @id").WithParameter("id", 1)
            .AsMultiResultSet<RecordedProduct, RecordedName>();
        db.Sql("SELECT Id, Name, Price FROM Product; SELECT Name FROM Product WHERE Id > @id").WithParameter("id", 1)
            .AsMultiResultSet(r => r.GetInt32(0), r => r.GetString(0));
        using (var reader = db.Sql("SELECT Name FROM Product").AsReader()) { }
        try { db.Execute("DELETE FROM Missing"); } catch (SqliteException) { }
    }

    static async Task WorkAsync(Db db)
    {
        await db.Sql("UPDATE Product SET Name = @name WHERE Id = @id").WithParameter("name", "X").WithParameter("id", 1).AsNonQueryAsync();
        await db.Sql("SELECT COUNT(*) FROM Product").AsScalarAsync<int>();
        await db.Sql("SELECT Id, Name, Price FROM Product").AsEnumerableAsync<RecordedProduct>().ToListAsync();
        await db.Sql("SELECT Id, Name, Price FROM Product WHERE Id = @id").WithParameter("id", 2).SingleAsync<RecordedProduct>();
        await db.Sql("SELECT Name FROM Product").AsEnumerableAsync(r => r.GetString(0)).ToListAsync();
        await db.Sql("SELECT Id, Name, Price FROM Product; SELECT Name FROM Product WHERE Id > @id").WithParameter("id", 1)
            .AsMultiResultSetAsync<RecordedProduct, RecordedName>();
        await db.Sql("SELECT Id, Name, Price FROM Product; SELECT Name FROM Product WHERE Id > @id").WithParameter("id", 1)
            .AsMultiResultSetAsync(r => r.GetInt32(0), r => r.GetString(0));
        await using (var reader = await db.Sql("SELECT Name FROM Product").AsReaderAsync()) { }
        try { await db.Sql("DELETE FROM Missing").AsNonQueryAsync(); } catch (SqliteException) { }
    }

    [Test]
    public async Task Sync_and_async_are_recorded_the_same()
    {
        string sync, async;
        using (var db = Sqlite())
        using (var recording = db.StartRecording())
        {
            Work(db);
            sync = recording.ToText();
        }
        using (var db = Sqlite())
        using (var recording = db.StartRecording())
        {
            await WorkAsync(db);
            async = recording.ToText();
        }

        await Assert.That(async).IsEqualTo(sync);
        await Assert.That(sync).IsEqualTo("#1 non-query Text: rows affected 1\n" +
            "UPDATE Product SET Name = @name WHERE Id = @id\n" +
            "  name (String, Input) = 'X'\n" +
            "  id (String, Input) = 1\n" +
            "\n" +
            "#2 scalar Text: value 3\n" +
            "SELECT COUNT(*) FROM Product\n" +
            "\n" +
            "#3 reader Text: rows read 3\n" +
            "SELECT Id, Name, Price FROM Product\n" +
            "\n" +
            "#4 reader Text: rows read 1\n" +
            "SELECT Id, Name, Price FROM Product WHERE Id = @id\n" +
            "  id (String, Input) = 2\n" +
            "\n" +
            "#5 reader Text: rows read 3\n" +
            "SELECT Name FROM Product\n" +
            "\n" +
            "#6 reader Text: rows read 3, 2\n" +
            "SELECT Id, Name, Price FROM Product; SELECT Name FROM Product WHERE Id > @id\n" +
            "  id (String, Input) = 1\n" +
            "\n" +
            "#7 reader Text: rows read 3, 2\n" +
            "SELECT Id, Name, Price FROM Product; SELECT Name FROM Product WHERE Id > @id\n" +
            "  id (String, Input) = 1\n" +
            "\n" +
            "#8 reader Text: rows read unknown\n" +
            "SELECT Name FROM Product\n" +
            "\n" +
            "#9 non-query Text: failed Microsoft.Data.Sqlite.SqliteException\n" +
            "DELETE FROM Missing\n");
    }

    // 2.3 non-query, scalar, failure

    [Test]
    public async Task NonQuery_records_parameters_and_rows_affected()
    {
        using var db = Sqlite();
        using var recording = db.StartRecording();
        await db.Sql("UPDATE Product SET Name = @name WHERE Id = @id").WithParameter("name", "Jane").WithParameter("id", 2).AsNonQueryAsync();

        var entry = await Assert.That(recording.Commands).HasSingleItem();
        await Assert.That(entry.Kind).IsEqualTo(RecordedCommandKind.NonQuery);
        await Assert.That(entry.CommandType).IsEqualTo(CommandType.Text);
        await Assert.That(entry.RowsAffected).IsEqualTo(1);
        await Assert.That(entry.Parameters.Select(p => (p.Name, p.Value))).IsEquivalentTo([("name", (object?)"Jane"), ("id", 2)], CollectionOrdering.Matching);
        await Assert.That(entry.IsCompleted).IsTrue();
        await Assert.That(entry.ExceptionType).IsNull();
    }

    [Test]
    public async Task Parameter_names_are_recorded_as_given_to_the_command()
    {
        using var db = Sqlite();
        using var recording = db.StartRecording();
        db.Sql("UPDATE Product SET Name = @name WHERE Id = @id").WithParameter("@name", "Jane").WithParameter("id", 2).AsNonQuery();
        await Assert.That(recording.Commands[0].Parameters.Select(p => p.Name)).IsEquivalentTo(["@name", "id"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task Scalar_records_the_value_as_the_provider_returned_it()
    {
        using var db = Sqlite();
        using var recording = db.StartRecording();
        await Assert.That(db.Sql("SELECT COUNT(*) FROM Product").AsScalar<int>()).IsEqualTo(3);
        await Assert.That(await db.Sql("SELECT COUNT(*) FROM Product").AsScalarAsync<int>()).IsEqualTo(3);
        await Assert.That(db.Sql("SELECT Price FROM Product WHERE Id = 99").AsScalar<double?>()).IsNull();

        await Assert.That(recording.Commands.Select(c => c.ScalarValue)).IsEquivalentTo(new object?[] { 3L, 3L, null }, CollectionOrdering.Matching);
        foreach (var c in recording.Commands)
        {
            await Assert.That(c.Kind).IsEqualTo(RecordedCommandKind.Scalar);
        }
    }

    [Test]
    public async Task Failure_records_the_exception_type_and_the_exception_reaches_the_caller()
    {
        using var db = Sqlite();
        using var recording = db.StartRecording();
        var e = (await Assert.That(() => db.Sql("SELECT Id FROM Missing").AsScalar()).ThrowsExactly<SqliteException>())!;
        await Assert.That(() => db.Sql("SELECT Id FROM Missing").AsEnumerable(r => r.GetInt32(0)).ToList()).ThrowsExactly<SqliteException>();

        foreach (var c in recording.Commands)
        {
            await Assert.That(c.ExceptionType).IsEqualTo(typeof(SqliteException));
            await Assert.That(c.IsCompleted).IsTrue();
            await Assert.That(c.ScalarValue).IsNull();
            await Assert.That(c.RowsRead).IsNull();
        }
        await Assert.That(e.Message).Contains("no such table");
    }

    [Test]
    public async Task Async_failure_is_recorded()
    {
        using var db = Sqlite();
        using var recording = db.StartRecording();
        await Assert.That(() => db.Sql("DELETE FROM Missing").AsNonQueryAsync()).ThrowsExactly<SqliteException>();
        await Assert.That(() => db.Sql("SELECT Id FROM Missing").AsScalarAsync()).ThrowsExactly<SqliteException>();
        await Assert.That(async () => await db.Sql("SELECT Name FROM Missing").AsEnumerableAsync<RecordedName>().ToListAsync()).ThrowsExactly<SqliteException>();
        await Assert.That(recording.Commands.Count).IsEqualTo(3);
        foreach (var c in recording.Commands)
        {
            await Assert.That(c.ExceptionType).IsEqualTo(typeof(SqliteException));
        }
    }

    [Test]
    public async Task Output_parameters_are_recorded_with_their_value_after_execution()
    {
        using var connection = new FakeConnection();
        using var db = new Db(connection, DbConfig.Default);
        using var recording = db.StartRecording();
        var builder = db.StoredProcedure("GetNext")
            .WithParameter("in", 1, DbType.Int32)
            .WithParameter(new FakeParameter { ParameterName = "out", DbType = DbType.Int32, Direction = ParameterDirection.Output })
            .WithParameter(new FakeParameter { ParameterName = "ret", DbType = DbType.Int32, Direction = ParameterDirection.ReturnValue });
        var command = (FakeCommand)builder.Command;
        command.SetNonQueryResult(1);
        command.OnExecute = c =>
        {
            c.Parameters["out"].Value = 42;
            c.Parameters["ret"].Value = 0;
            c.Parameters["in"].Value = 99; // not what was sent: input values are taken at the start
        };
        builder.AsNonQuery();

        await Assert.That(recording.ToText()).IsEqualTo("#1 non-query StoredProcedure: rows affected 1\n" +
            "GetNext\n" +
            "  in (Int32, Input) = 1\n" +
            "  out (Int32, Output) = 42\n" +
            "  ret (Int32, ReturnValue) = 0\n");
    }

    [Test]
    public async Task Output_parameters_keep_their_start_value_when_the_command_fails()
    {
        using var connection = new FakeConnection();
        using var db = new Db(connection, DbConfig.Default);
        using var recording = db.StartRecording();
        var builder = db.StoredProcedure("GetNext")
            .WithParameter(new FakeParameter { ParameterName = "out", DbType = DbType.Int32, Direction = ParameterDirection.Output, Value = DBNull.Value });
        ((FakeCommand)builder.Command).OnExecute = c =>
        {
            c.Parameters["out"].Value = 42;
            throw new InvalidOperationException("boom");
        };
        await Assert.That(() => builder.AsScalar()).ThrowsExactly<InvalidOperationException>();

        await Assert.That(recording.ToText()).IsEqualTo("#1 scalar StoredProcedure: failed System.InvalidOperationException\n" +
            "GetNext\n" +
            "  out (Int32, Output) = NULL\n");
    }

    // 2.4 rows read

    [Test]
    public async Task Rows_read_by_AsEnumerable_to_the_end()
    {
        using var db = Sqlite();
        using var recording = db.StartRecording();
        await Assert.That(db.Sql("SELECT Id, Name, Price FROM Product").AsEnumerable<RecordedProduct>().Count()).IsEqualTo(3);
        var entry = await Assert.That(recording.Commands).HasSingleItem();
        await Assert.That(entry.Kind).IsEqualTo(RecordedCommandKind.Reader);
        await Assert.That(entry.RowsRead!).IsEquivalentTo([3], CollectionOrdering.Matching);
    }

    [Test]
    public async Task Rows_read_when_the_enumeration_stops_early()
    {
        using var db = Sqlite();
        using var recording = db.StartRecording();
        var first = db.Sql("SELECT Id, Name, Price FROM Product").AsEnumerable<RecordedProduct>().First();
        await Assert.That(first.Id).IsEqualTo(1);
        await Assert.That(recording.Commands[0].RowsRead!).IsEquivalentTo([1], CollectionOrdering.Matching);
    }

    [Test]
    public async Task Entry_is_not_completed_while_the_enumeration_runs()
    {
        using var db = Sqlite();
        using var recording = db.StartRecording();
        using (var enumerator = db.Sql("SELECT Name FROM Product").AsEnumerable(r => r.GetString(0)).GetEnumerator())
        {
            await Assert.That(enumerator.MoveNext()).IsTrue();
            await Assert.That(enumerator.MoveNext()).IsTrue();
            await Assert.That(recording.Commands[0].IsCompleted).IsFalse();
        }
        await Assert.That(recording.Commands[0].RowsRead!).IsEquivalentTo([2], CollectionOrdering.Matching);
    }

    [Test]
    public async Task Rows_read_async_when_the_enumeration_stops_early()
    {
        using var db = Sqlite();
        using var recording = db.StartRecording();
        await foreach (var _ in db.Sql("SELECT Id, Name, Price FROM Product").AsEnumerableAsync<RecordedProduct>())
            break;
        await Assert.That(recording.Commands[0].RowsRead!).IsEquivalentTo([1], CollectionOrdering.Matching);
    }

    [Test]
    public async Task Single_with_more_than_one_row_records_the_rows_it_read()
    {
        using var db = Sqlite();
        using var recording = db.StartRecording();
        await Assert.That(() => db.Sql("SELECT Id, Name, Price FROM Product").Single<RecordedProduct>()).ThrowsExactly<InvalidOperationException>();
        var entry = recording.Commands[0];
        await Assert.That(entry.RowsRead!).IsEquivalentTo([2], CollectionOrdering.Matching);
        await Assert.That(entry.ExceptionType).IsNull();
    }

    [Test]
    public async Task Rows_read_per_result_set()
    {
        using var db = Sqlite();
        using var recording = db.StartRecording();
        db.Sql("SELECT Id, Name, Price FROM Product; SELECT Name FROM Product WHERE Id = 99; SELECT Name FROM Product")
            .AsMultiResultSet<RecordedProduct, RecordedName, RecordedName>();
        await Assert.That(recording.Commands[0].RowsRead!).IsEquivalentTo([3, 0, 3], CollectionOrdering.Matching);
    }

    [Test]
    public async Task AsReader_outcome_is_unknown()
    {
        using var db = Sqlite();
        using var recording = db.StartRecording();
        using (var reader = db.Sql("SELECT Name FROM Product").AsReader())
            while (reader.Read()) { }
        var entry = recording.Commands[0];
        await Assert.That(entry.IsCompleted).IsTrue();
        await Assert.That(entry.RowsRead).IsNull();
        await Assert.That(recording.ToText()).IsEqualTo("#1 reader Text: rows read unknown\nSELECT Name FROM Product\n");
    }

    [Test]
    public async Task AsReaderAsync_outcome_is_unknown()
    {
        using var db = Sqlite();
        using var recording = db.StartRecording();
        await using (var reader = await db.Sql("SELECT Name FROM Product").AsReaderAsync()) { }
        await Assert.That(recording.Commands[0].IsCompleted).IsTrue();
        await Assert.That(recording.Commands[0].RowsRead).IsNull();
    }

    [Test]
    public async Task Schema_check_failure_completes_the_entry_as_failed()
    {
        using var db = Sqlite();
        using var recording = db.StartRecording();
        // the missing column is the point of the test
#pragma warning disable ADONET005
        await Assert.That(() => db.Sql("SELECT Id, Name FROM Product").AsEnumerable<RecordedProduct>().ToList()).ThrowsExactly<MappingException>();
        await Assert.That(() => db.Sql("SELECT Id, Name FROM Product").Single<RecordedProduct>()).ThrowsExactly<MappingException>();
        await Assert.That(() => db.Sql("SELECT Name FROM Product; SELECT Id, Name FROM Product").AsMultiResultSet<RecordedName, RecordedProduct>()).ThrowsExactly<MappingException>();
#pragma warning restore ADONET005

        await Assert.That(recording.Commands.Count).IsEqualTo(3);
        foreach (var c in recording.Commands)
        {
            await Assert.That(c.ExceptionType).IsEqualTo(typeof(MappingException));
            await Assert.That(c.RowsRead).IsNull();
        }
        await Assert.That(recording.ToText()).StartsWith("#1 reader Text: failed Net.Code.ADONet.MappingException\n");
    }

    [Test]
    public async Task Schema_check_failure_completes_the_entry_as_failed_async()
    {
        using var db = Sqlite();
        using var recording = db.StartRecording();
#pragma warning disable ADONET005
        await Assert.That(async () => await db.Sql("SELECT Id, Name FROM Product").AsEnumerableAsync<RecordedProduct>().ToListAsync()).ThrowsExactly<MappingException>();
        await Assert.That(() => db.Sql("SELECT Name FROM Product; SELECT Id, Name FROM Product").AsMultiResultSetAsync<RecordedName, RecordedProduct>()).ThrowsExactly<MappingException>();
#pragma warning restore ADONET005
        foreach (var c in recording.Commands)
        {
            await Assert.That(c.ExceptionType).IsEqualTo(typeof(MappingException));
        }
    }

    [Test]
    public async Task Mapping_function_failure_completes_the_entry_as_failed()
    {
        using var db = Sqlite();
        using var recording = db.StartRecording();
        await Assert.That(() => db.Sql("SELECT Name FROM Product").AsEnumerable<int>(r => throw new FormatException()).ToList()).ThrowsExactly<FormatException>();
        await Assert.That(recording.Commands[0].ExceptionType).IsEqualTo(typeof(FormatException));
    }

    [Test]
    public async Task CRUD_helper_reads_are_recorded()
    {
        using var db = Sqlite();
        db.Execute("CREATE TABLE RecordedItem (Id INTEGER PRIMARY KEY, Name TEXT)");
        db.Execute("INSERT INTO RecordedItem (Id, Name) VALUES (1, 'A'), (2, 'B')");
        using var recording = db.StartRecording();
        await Assert.That(db.SelectAll<RecordedItem>().Count).IsEqualTo(2);
        await Assert.That(db.SelectOne<RecordedItem>(2)!.Name).IsEqualTo("B");
        await Assert.That(db.Count<RecordedItem>()).IsEqualTo(2);

        await Assert.That(recording.Commands.Select(c => c.Kind)).IsEquivalentTo([RecordedCommandKind.Reader, RecordedCommandKind.Reader, RecordedCommandKind.Scalar], CollectionOrdering.Matching);
        await Assert.That(recording.Commands[0].RowsRead!).IsEquivalentTo([2], CollectionOrdering.Matching);
        await Assert.That(recording.Commands[1].RowsRead!).IsEquivalentTo([1], CollectionOrdering.Matching);
        await Assert.That(recording.Commands[2].ScalarValue).IsEqualTo(2L);
    }

    // 2.5 CRUD batches

    [Test]
    public async Task Single_command_fallback_records_one_entry_per_command()
    {
        // Microsoft.Data.Sqlite has no DbBatch: one command per item. It reports DbType String for a parameter
        // without an explicit type, whatever its value.
        using var db = Sqlite();
        db.Execute("CREATE TABLE RecordedItem (Id INTEGER PRIMARY KEY, Name TEXT)");
        using var recording = db.StartRecording();
        db.Insert([new RecordedItem { Id = 1, Name = "A" }, new RecordedItem { Id = 2, Name = "B" }]);

        await Assert.That(recording.ToText()).IsEqualTo("#1 non-query Text: rows affected 1\n" +
            "INSERT INTO RecordedItem (Id, Name) VALUES (@Id, @Name)\n" +
            "  Id (String, Input) = 1\n" +
            "  Name (String, Input) = 'A'\n" +
            "\n" +
            "#2 non-query Text: rows affected 1\n" +
            "INSERT INTO RecordedItem (Id, Name) VALUES (@Id, @Name)\n" +
            "  Id (String, Input) = 2\n" +
            "  Name (String, Input) = 'B'\n");
    }

    static RecordedItem[] Items(int count) => [.. Enumerable.Range(1, count).Select(i => new RecordedItem { Id = i, Name = "N" + i })];

    [Test]
    public async Task Batch_insert_is_one_entry_with_every_parameter_set()
    {
        // the fake parameters report DbType AnsiString
        using var connection = new FakeBatchConnection();
        using var db = new Db(connection, DbConfig.Default);
        using var recording = db.StartRecording();
        await db.InsertAsync(Items(3));

        var entry = await Assert.That(recording.Commands).HasSingleItem();
        await Assert.That(entry.Kind).IsEqualTo(RecordedCommandKind.Batch);
        await Assert.That(entry.CommandCount).IsEqualTo(3);
        await Assert.That(entry.RowsAffected).IsEqualTo(3);
        await Assert.That(recording.ToText()).IsEqualTo("#1 batch Text (3 commands): rows affected 3\n" +
            "INSERT INTO RecordedItem (Id, Name) VALUES (@Id, @Name)\n" +
            "  [1]\n" +
            "    Id (AnsiString, Input) = 1\n" +
            "    Name (AnsiString, Input) = 'N1'\n" +
            "  [2]\n" +
            "    Id (AnsiString, Input) = 2\n" +
            "    Name (AnsiString, Input) = 'N2'\n" +
            "  [3]\n" +
            "    Id (AnsiString, Input) = 3\n" +
            "    Name (AnsiString, Input) = 'N3'\n");
    }

    [Test]
    public async Task One_entry_per_batch_sent()
    {
        using var connection = new FakeBatchConnection();
        using var db = new Db(connection, DbConfig.Default);
        using var recording = db.StartRecording();
        db.Update(Items(Db.DefaultBatchSize + 1));

        await Assert.That(connection.Batches.Count).IsEqualTo(2);
        await Assert.That(recording.Commands.Select(c => c.CommandCount)).IsEquivalentTo([Db.DefaultBatchSize, 1], CollectionOrdering.Matching);
        foreach (var c in recording.Commands)
        {
            await Assert.That(c.Kind).IsEqualTo(RecordedCommandKind.Batch);
        }
    }

    [Test]
    public async Task Failed_batch_is_recorded()
    {
        using var connection = new FakeBatchConnection { BatchException = new InvalidOperationException("boom") };
        using var db = new Db(connection, DbConfig.Default);
        using var recording = db.StartRecording();
        await Assert.That(() => db.Delete(Items(2))).ThrowsExactly<InvalidOperationException>();
        await Assert.That(() => db.DeleteAsync(Items(2))).ThrowsExactly<InvalidOperationException>();

        await Assert.That(recording.Commands.Count).IsEqualTo(2);
        foreach (var c in recording.Commands)
        {
            await Assert.That(c.Kind).IsEqualTo(RecordedCommandKind.Batch);
            await Assert.That(c.ExceptionType).IsEqualTo(typeof(InvalidOperationException));
            await Assert.That(c.CommandCount).IsEqualTo(2);
        }
    }

    [Test]
    public async Task Batches_are_not_recorded_without_a_recording()
    {
        using var connection = new FakeBatchConnection();
        using var db = new Db(connection, DbConfig.Default);
        db.Insert(Items(2));
        await Assert.That(connection.Batches).HasSingleItem();
    }

    // 2.6 bulk copy (the copy itself needs SQL Server: see the integration tests)

    [Test]
    public async Task Bulk_copy_entry_names_the_table_and_the_columns()
    {
        using var connection = new SqlConnection();
        using var db = new Db(connection, DbConfig.Default);
        using var bcp = new SqlBulkCopy(connection) { DestinationTableName = "Person" };
        bcp.ColumnMappings.Add("Id", "Id");
        bcp.ColumnMappings.Add("Name", "FULL_NAME");

        await Assert.That(Net.Code.ADONet.Extensions.SqlClient.DbExtensions.BeginBulkCopy(db, bcp)).IsNull();

        using var recording = db.StartRecording();
        var entry = Net.Code.ADONet.Extensions.SqlClient.DbExtensions.BeginBulkCopy(db, bcp)!;
        entry.CompleteNonQuery(1000);

        await Assert.That(entry.Kind).IsEqualTo(RecordedCommandKind.BulkCopy);
        await Assert.That(entry.CommandText).IsEqualTo("Person");
        await Assert.That(entry.Columns).IsEquivalentTo(["Id", "FULL_NAME"], CollectionOrdering.Matching);
        await Assert.That(recording.ToText()).IsEqualTo("#1 bulk-copy TableDirect: rows copied 1000\n" +
            "Person\n" +
            "  columns: Id, FULL_NAME\n");
    }
}
