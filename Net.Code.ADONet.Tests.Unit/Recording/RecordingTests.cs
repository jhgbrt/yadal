#nullable enable

using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;
using Microsoft.Data.Sqlite;
using Xunit;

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

    [Fact]
    public void Recording_a_unit_of_work()
    {
        using var db = Sqlite();
        using (var recording = db.StartRecording())
        {
            db.Sql("INSERT INTO Product (Id, Name, Price) VALUES (@id, @name, @price)")
                .WithParameter("id", 4).WithParameter("name", "D").WithParameter("price", 4.5)
                .AsNonQuery();
            var products = db.Sql("SELECT Id, Name, Price FROM Product").AsEnumerable<RecordedProduct>().ToList();
            Assert.Equal(4, products.Count);

            Assert.Equal(
                [(1, RecordedCommandKind.NonQuery), (2, RecordedCommandKind.Reader)],
                recording.Commands.Select(c => (c.Sequence, c.Kind)));
        }
    }

    [Fact]
    public void Commands_before_the_recording_are_not_recorded()
    {
        using var db = Sqlite();
        using var recording = db.StartRecording();
        Assert.Empty(recording.Commands);
    }

    [Fact]
    public void Second_recording_throws_while_one_is_active()
    {
        using var db = Sqlite();
        using var first = db.StartRecording();
        Assert.Throws<InvalidOperationException>(() => db.StartRecording());
        Assert.True(first.IsRecording);
    }

    [Fact]
    public void New_recording_after_dispose()
    {
        using var db = Sqlite();
        var first = db.StartRecording();
        first.Dispose();
        using var second = db.StartRecording();
        db.Execute("DELETE FROM Product WHERE Id = 3");
        Assert.Empty(first.Commands);
        Assert.Single(second.Commands);
    }

    [Fact]
    public void Commands_after_dispose_are_not_recorded_and_entries_stay_readable()
    {
        using var db = Sqlite();
        var recording = db.StartRecording();
        db.Execute("DELETE FROM Product WHERE Id = 3");
        recording.Dispose();
        db.Execute("DELETE FROM Product WHERE Id = 2");

        var entry = Assert.Single(recording.Commands);
        Assert.Equal("DELETE FROM Product WHERE Id = 3", entry.CommandText);
        Assert.Equal("#1 non-query Text: rows affected 1\nDELETE FROM Product WHERE Id = 3\n", recording.ToText());
    }

    [Fact]
    public void A_command_built_before_the_recording_is_recorded_when_it_runs()
    {
        using var db = Sqlite();
        var command = db.Sql("DELETE FROM Product WHERE Id = 3");
        using var recording = db.StartRecording();
        command.AsNonQuery();
        Assert.Single(recording.Commands);
    }

    [Fact]
    public void Each_Db_has_its_own_recording()
    {
        using var db1 = Sqlite();
        using var db2 = Sqlite();
        using var recording1 = db1.StartRecording();
        using var recording2 = db2.StartRecording();
        db1.Execute("DELETE FROM Product WHERE Id = 1");
        db2.Execute("DELETE FROM Product WHERE Id = 2");
        db2.Execute("DELETE FROM Product WHERE Id = 3");
        Assert.Single(recording1.Commands);
        Assert.Equal(2, recording2.Commands.Count);
    }

    [Fact]
    public void Recording_through_the_IDb_interface()
    {
        using var db = Sqlite();
        IDb idb = db;
        using var recording = idb.StartRecording(new RecordingOptions { IncludeValues = false });
        idb.Execute("DELETE FROM Product WHERE Id = 1");
        Assert.Single(recording.Commands);
        Assert.False(recording.Options.IncludeValues);
    }

    [Fact]
    public void A_builder_without_a_Db_is_not_recorded()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        using var command = new CommandBuilder(connection.CreateCommand(), DbConfig.SQLite).WithCommandText("SELECT 1");
        Assert.Equal(1L, command.AsScalar());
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

    [Fact]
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

        Assert.Equal(sync, async);
        Assert.Equal(
            "#1 non-query Text: rows affected 1\n" +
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
            "DELETE FROM Missing\n",
            sync);
    }

    // 2.3 non-query, scalar, failure

    [Fact]
    public async Task NonQuery_records_parameters_and_rows_affected()
    {
        using var db = Sqlite();
        using var recording = db.StartRecording();
        await db.Sql("UPDATE Product SET Name = @name WHERE Id = @id").WithParameter("name", "Jane").WithParameter("id", 2).AsNonQueryAsync();

        var entry = Assert.Single(recording.Commands);
        Assert.Equal(RecordedCommandKind.NonQuery, entry.Kind);
        Assert.Equal(CommandType.Text, entry.CommandType);
        Assert.Equal(1, entry.RowsAffected);
        Assert.Equal([("name", (object?)"Jane"), ("id", 2)], entry.Parameters.Select(p => (p.Name, p.Value)));
        Assert.True(entry.IsCompleted);
        Assert.Null(entry.ExceptionType);
    }

    [Fact]
    public void Parameter_names_are_recorded_as_given_to_the_command()
    {
        using var db = Sqlite();
        using var recording = db.StartRecording();
        db.Sql("UPDATE Product SET Name = @name WHERE Id = @id").WithParameter("@name", "Jane").WithParameter("id", 2).AsNonQuery();
        Assert.Equal(["@name", "id"], recording.Commands[0].Parameters.Select(p => p.Name));
    }

    [Fact]
    public async Task Scalar_records_the_value_as_the_provider_returned_it()
    {
        using var db = Sqlite();
        using var recording = db.StartRecording();
        Assert.Equal(3, db.Sql("SELECT COUNT(*) FROM Product").AsScalar<int>());
        Assert.Equal(3, await db.Sql("SELECT COUNT(*) FROM Product").AsScalarAsync<int>());
        Assert.Null(db.Sql("SELECT Price FROM Product WHERE Id = 99").AsScalar<double?>());

        Assert.Equal([3L, 3L, null], recording.Commands.Select(c => c.ScalarValue));
        Assert.All(recording.Commands, c => Assert.Equal(RecordedCommandKind.Scalar, c.Kind));
    }

    [Fact]
    public void Failure_records_the_exception_type_and_the_exception_reaches_the_caller()
    {
        using var db = Sqlite();
        using var recording = db.StartRecording();
        var e = Assert.Throws<SqliteException>(() => db.Sql("SELECT Id FROM Missing").AsScalar());
        Assert.Throws<SqliteException>(() => db.Sql("SELECT Id FROM Missing").AsEnumerable(r => r.GetInt32(0)).ToList());

        Assert.All(recording.Commands, c =>
        {
            Assert.Equal(typeof(SqliteException), c.ExceptionType);
            Assert.True(c.IsCompleted);
            Assert.Null(c.ScalarValue);
            Assert.Null(c.RowsRead);
        });
        Assert.Contains("no such table", e.Message);
    }

    [Fact]
    public async Task Async_failure_is_recorded()
    {
        using var db = Sqlite();
        using var recording = db.StartRecording();
        await Assert.ThrowsAsync<SqliteException>(() => db.Sql("DELETE FROM Missing").AsNonQueryAsync());
        await Assert.ThrowsAsync<SqliteException>(() => db.Sql("SELECT Id FROM Missing").AsScalarAsync());
        await Assert.ThrowsAsync<SqliteException>(async () => await db.Sql("SELECT Name FROM Missing").AsEnumerableAsync<RecordedName>().ToListAsync());
        Assert.Equal(3, recording.Commands.Count);
        Assert.All(recording.Commands, c => Assert.Equal(typeof(SqliteException), c.ExceptionType));
    }

    [Fact]
    public void Output_parameters_are_recorded_with_their_value_after_execution()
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

        Assert.Equal(
            "#1 non-query StoredProcedure: rows affected 1\n" +
            "GetNext\n" +
            "  in (Int32, Input) = 1\n" +
            "  out (Int32, Output) = 42\n" +
            "  ret (Int32, ReturnValue) = 0\n",
            recording.ToText());
    }

    [Fact]
    public void Output_parameters_keep_their_start_value_when_the_command_fails()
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
        Assert.Throws<InvalidOperationException>(() => builder.AsScalar());

        Assert.Equal(
            "#1 scalar StoredProcedure: failed System.InvalidOperationException\n" +
            "GetNext\n" +
            "  out (Int32, Output) = NULL\n",
            recording.ToText());
    }

    // 2.4 rows read

    [Fact]
    public void Rows_read_by_AsEnumerable_to_the_end()
    {
        using var db = Sqlite();
        using var recording = db.StartRecording();
        Assert.Equal(3, db.Sql("SELECT Id, Name, Price FROM Product").AsEnumerable<RecordedProduct>().Count());
        var entry = Assert.Single(recording.Commands);
        Assert.Equal(RecordedCommandKind.Reader, entry.Kind);
        Assert.Equal([3], entry.RowsRead!);
    }

    [Fact]
    public void Rows_read_when_the_enumeration_stops_early()
    {
        using var db = Sqlite();
        using var recording = db.StartRecording();
        var first = db.Sql("SELECT Id, Name, Price FROM Product").AsEnumerable<RecordedProduct>().First();
        Assert.Equal(1, first.Id);
        Assert.Equal([1], recording.Commands[0].RowsRead!);
    }

    [Fact]
    public void Entry_is_not_completed_while_the_enumeration_runs()
    {
        using var db = Sqlite();
        using var recording = db.StartRecording();
        using (var enumerator = db.Sql("SELECT Name FROM Product").AsEnumerable(r => r.GetString(0)).GetEnumerator())
        {
            Assert.True(enumerator.MoveNext());
            Assert.True(enumerator.MoveNext());
            Assert.False(recording.Commands[0].IsCompleted);
        }
        Assert.Equal([2], recording.Commands[0].RowsRead!);
    }

    [Fact]
    public async Task Rows_read_async_when_the_enumeration_stops_early()
    {
        using var db = Sqlite();
        using var recording = db.StartRecording();
        await foreach (var _ in db.Sql("SELECT Id, Name, Price FROM Product").AsEnumerableAsync<RecordedProduct>())
            break;
        Assert.Equal([1], recording.Commands[0].RowsRead!);
    }

    [Fact]
    public void Single_with_more_than_one_row_records_the_rows_it_read()
    {
        using var db = Sqlite();
        using var recording = db.StartRecording();
        Assert.Throws<InvalidOperationException>(() => db.Sql("SELECT Id, Name, Price FROM Product").Single<RecordedProduct>());
        var entry = recording.Commands[0];
        Assert.Equal([2], entry.RowsRead!);
        Assert.Null(entry.ExceptionType);
    }

    [Fact]
    public void Rows_read_per_result_set()
    {
        using var db = Sqlite();
        using var recording = db.StartRecording();
        db.Sql("SELECT Id, Name, Price FROM Product; SELECT Name FROM Product WHERE Id = 99; SELECT Name FROM Product")
            .AsMultiResultSet<RecordedProduct, RecordedName, RecordedName>();
        Assert.Equal([3, 0, 3], recording.Commands[0].RowsRead!);
    }

    [Fact]
    public void AsReader_outcome_is_unknown()
    {
        using var db = Sqlite();
        using var recording = db.StartRecording();
        using (var reader = db.Sql("SELECT Name FROM Product").AsReader())
            while (reader.Read()) { }
        var entry = recording.Commands[0];
        Assert.True(entry.IsCompleted);
        Assert.Null(entry.RowsRead);
        Assert.Equal("#1 reader Text: rows read unknown\nSELECT Name FROM Product\n", recording.ToText());
    }

    [Fact]
    public async Task AsReaderAsync_outcome_is_unknown()
    {
        using var db = Sqlite();
        using var recording = db.StartRecording();
        await using (var reader = await db.Sql("SELECT Name FROM Product").AsReaderAsync()) { }
        Assert.True(recording.Commands[0].IsCompleted);
        Assert.Null(recording.Commands[0].RowsRead);
    }

    [Fact]
    public void Schema_check_failure_completes_the_entry_as_failed()
    {
        using var db = Sqlite();
        using var recording = db.StartRecording();
        // the missing column is the point of the test
#pragma warning disable ADONET005
        Assert.Throws<MappingException>(() => db.Sql("SELECT Id, Name FROM Product").AsEnumerable<RecordedProduct>().ToList());
        Assert.Throws<MappingException>(() => db.Sql("SELECT Id, Name FROM Product").Single<RecordedProduct>());
        Assert.Throws<MappingException>(() => db.Sql("SELECT Name FROM Product; SELECT Id, Name FROM Product").AsMultiResultSet<RecordedName, RecordedProduct>());
#pragma warning restore ADONET005

        Assert.Equal(3, recording.Commands.Count);
        Assert.All(recording.Commands, c =>
        {
            Assert.Equal(typeof(MappingException), c.ExceptionType);
            Assert.Null(c.RowsRead);
        });
        Assert.StartsWith("#1 reader Text: failed Net.Code.ADONet.MappingException\n", recording.ToText());
    }

    [Fact]
    public async Task Schema_check_failure_completes_the_entry_as_failed_async()
    {
        using var db = Sqlite();
        using var recording = db.StartRecording();
#pragma warning disable ADONET005
        await Assert.ThrowsAsync<MappingException>(async () => await db.Sql("SELECT Id, Name FROM Product").AsEnumerableAsync<RecordedProduct>().ToListAsync());
        await Assert.ThrowsAsync<MappingException>(() => db.Sql("SELECT Name FROM Product; SELECT Id, Name FROM Product").AsMultiResultSetAsync<RecordedName, RecordedProduct>());
#pragma warning restore ADONET005
        Assert.All(recording.Commands, c => Assert.Equal(typeof(MappingException), c.ExceptionType));
    }

    [Fact]
    public void Mapping_function_failure_completes_the_entry_as_failed()
    {
        using var db = Sqlite();
        using var recording = db.StartRecording();
        Assert.Throws<FormatException>(() => db.Sql("SELECT Name FROM Product").AsEnumerable<int>(r => throw new FormatException()).ToList());
        Assert.Equal(typeof(FormatException), recording.Commands[0].ExceptionType);
    }

    [Fact]
    public void CRUD_helper_reads_are_recorded()
    {
        using var db = Sqlite();
        db.Execute("CREATE TABLE RecordedItem (Id INTEGER PRIMARY KEY, Name TEXT)");
        db.Execute("INSERT INTO RecordedItem (Id, Name) VALUES (1, 'A'), (2, 'B')");
        using var recording = db.StartRecording();
        Assert.Equal(2, db.SelectAll<RecordedItem>().Count);
        Assert.Equal("B", db.SelectOne<RecordedItem>(2)!.Name);
        Assert.Equal(2, db.Count<RecordedItem>());

        Assert.Equal([RecordedCommandKind.Reader, RecordedCommandKind.Reader, RecordedCommandKind.Scalar], recording.Commands.Select(c => c.Kind));
        Assert.Equal([2], recording.Commands[0].RowsRead!);
        Assert.Equal([1], recording.Commands[1].RowsRead!);
        Assert.Equal(2L, recording.Commands[2].ScalarValue);
    }

    // 2.5 CRUD batches

    [Fact]
    public void Single_command_fallback_records_one_entry_per_command()
    {
        // Microsoft.Data.Sqlite has no DbBatch: one command per item. It reports DbType String for a parameter
        // without an explicit type, whatever its value.
        using var db = Sqlite();
        db.Execute("CREATE TABLE RecordedItem (Id INTEGER PRIMARY KEY, Name TEXT)");
        using var recording = db.StartRecording();
        db.Insert([new RecordedItem { Id = 1, Name = "A" }, new RecordedItem { Id = 2, Name = "B" }]);

        Assert.Equal(
            "#1 non-query Text: rows affected 1\n" +
            "INSERT INTO RecordedItem (Id, Name) VALUES (@Id, @Name)\n" +
            "  Id (String, Input) = 1\n" +
            "  Name (String, Input) = 'A'\n" +
            "\n" +
            "#2 non-query Text: rows affected 1\n" +
            "INSERT INTO RecordedItem (Id, Name) VALUES (@Id, @Name)\n" +
            "  Id (String, Input) = 2\n" +
            "  Name (String, Input) = 'B'\n",
            recording.ToText());
    }

    static RecordedItem[] Items(int count) => [.. Enumerable.Range(1, count).Select(i => new RecordedItem { Id = i, Name = "N" + i })];

    [Fact]
    public async Task Batch_insert_is_one_entry_with_every_parameter_set()
    {
        // the fake parameters report DbType AnsiString
        using var connection = new FakeBatchConnection();
        using var db = new Db(connection, DbConfig.Default);
        using var recording = db.StartRecording();
        await db.InsertAsync(Items(3));

        var entry = Assert.Single(recording.Commands);
        Assert.Equal(RecordedCommandKind.Batch, entry.Kind);
        Assert.Equal(3, entry.CommandCount);
        Assert.Equal(3, entry.RowsAffected);
        Assert.Equal(
            "#1 batch Text (3 commands): rows affected 3\n" +
            "INSERT INTO RecordedItem (Id, Name) VALUES (@Id, @Name)\n" +
            "  [1]\n" +
            "    Id (AnsiString, Input) = 1\n" +
            "    Name (AnsiString, Input) = 'N1'\n" +
            "  [2]\n" +
            "    Id (AnsiString, Input) = 2\n" +
            "    Name (AnsiString, Input) = 'N2'\n" +
            "  [3]\n" +
            "    Id (AnsiString, Input) = 3\n" +
            "    Name (AnsiString, Input) = 'N3'\n",
            recording.ToText());
    }

    [Fact]
    public void One_entry_per_batch_sent()
    {
        using var connection = new FakeBatchConnection();
        using var db = new Db(connection, DbConfig.Default);
        using var recording = db.StartRecording();
        db.Update(Items(Db.DefaultBatchSize + 1));

        Assert.Equal(2, connection.Batches.Count);
        Assert.Equal([Db.DefaultBatchSize, 1], recording.Commands.Select(c => c.CommandCount));
        Assert.All(recording.Commands, c => Assert.Equal(RecordedCommandKind.Batch, c.Kind));
    }

    [Fact]
    public async Task Failed_batch_is_recorded()
    {
        using var connection = new FakeBatchConnection { BatchException = new InvalidOperationException("boom") };
        using var db = new Db(connection, DbConfig.Default);
        using var recording = db.StartRecording();
        Assert.Throws<InvalidOperationException>(() => db.Delete(Items(2)));
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.DeleteAsync(Items(2)));

        Assert.Equal(2, recording.Commands.Count);
        Assert.All(recording.Commands, c =>
        {
            Assert.Equal(RecordedCommandKind.Batch, c.Kind);
            Assert.Equal(typeof(InvalidOperationException), c.ExceptionType);
            Assert.Equal(2, c.CommandCount);
        });
    }

    [Fact]
    public void Batches_are_not_recorded_without_a_recording()
    {
        using var connection = new FakeBatchConnection();
        using var db = new Db(connection, DbConfig.Default);
        db.Insert(Items(2));
        Assert.Single(connection.Batches);
    }

    // 2.6 bulk copy (the copy itself needs SQL Server: see the integration tests)

    [Fact]
    public void Bulk_copy_entry_names_the_table_and_the_columns()
    {
        using var connection = new SqlConnection();
        using var db = new Db(connection, DbConfig.Default);
        using var bcp = new SqlBulkCopy(connection) { DestinationTableName = "Person" };
        bcp.ColumnMappings.Add("Id", "Id");
        bcp.ColumnMappings.Add("Name", "FULL_NAME");

        Assert.Null(Net.Code.ADONet.Extensions.SqlClient.DbExtensions.BeginBulkCopy(db, bcp));

        using var recording = db.StartRecording();
        var entry = Net.Code.ADONet.Extensions.SqlClient.DbExtensions.BeginBulkCopy(db, bcp)!;
        entry.CompleteNonQuery(1000);

        Assert.Equal(RecordedCommandKind.BulkCopy, entry.Kind);
        Assert.Equal("Person", entry.CommandText);
        Assert.Equal(["Id", "FULL_NAME"], entry.Columns);
        Assert.Equal(
            "#1 bulk-copy TableDirect: rows copied 1000\n" +
            "Person\n" +
            "  columns: Id, FULL_NAME\n",
            recording.ToText());
    }
}
