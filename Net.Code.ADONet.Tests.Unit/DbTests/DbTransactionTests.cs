#nullable enable

using System;
using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;

namespace Net.Code.ADONet.Tests.Unit.DbTests;

public record TransactionItem([property: Key] int Id, string Name);

/// <summary>A transaction begun through the Db, attached to the commands it executes (spec transactions, SQLite).</summary>
public class DbTransactionTests
{
    static Db Sqlite()
    {
        var db = new Db("Data Source=:memory:", SqliteFactory.Instance);
        db.Execute("CREATE TABLE TransactionItem (Id INTEGER PRIMARY KEY, Name TEXT NOT NULL)");
        return db;
    }

    static long Count(Db db) => db.Sql("SELECT COUNT(*) FROM TransactionItem").AsScalar<long>();

    // 1.1 begin, commit, rollback, one at a time

    [Test]
    public async Task BeginTransaction_opens_the_connection()
    {
        using var db = new Db("Data Source=:memory:", SqliteFactory.Instance);
        using var tx = db.BeginTransaction();
        await Assert.That(db.Connection.State).IsEqualTo(ConnectionState.Open);
        await Assert.That(tx.Transaction.Connection).IsSameReferenceAs(db.Connection);
    }

    [Test]
    public async Task Commit_stores_a_command_run_without_InTransaction()
    {
        using var db = Sqlite();
        using (var tx = db.BeginTransaction())
        {
            db.Execute("INSERT INTO TransactionItem VALUES (1, 'a')");
            tx.Commit();
        }
        await Assert.That(Count(db)).IsEqualTo(1);
    }

    [Test]
    public async Task Rollback_discards_a_command_run_without_InTransaction()
    {
        using var db = Sqlite();
        using (var tx = db.BeginTransaction())
        {
            var command = db.Sql("INSERT INTO TransactionItem VALUES (1, 'a')");
            command.AsNonQuery();
            await Assert.That(command.Command.Transaction).IsSameReferenceAs(tx.Transaction);
            tx.Rollback();
        }
        await Assert.That(Count(db)).IsEqualTo(0);
    }

    [Test]
    public async Task BeginTransactionAsync_commit_and_rollback()
    {
        await using var db = Sqlite();
        await using (var tx = await db.BeginTransactionAsync())
        {
            await db.Sql("INSERT INTO TransactionItem VALUES (1, 'a')").AsNonQueryAsync();
            await tx.CommitAsync();
        }
        await using (var tx = await db.BeginTransactionAsync())
        {
            await db.Sql("INSERT INTO TransactionItem VALUES (2, 'b')").AsNonQueryAsync();
            await tx.RollbackAsync();
        }
        await Assert.That(await db.Sql("SELECT COUNT(*) FROM TransactionItem").AsScalarAsync<long>()).IsEqualTo(1);
    }

    [Test]
    public async Task Second_transaction_while_active_throws()
    {
        using var db = Sqlite();
        using var tx = db.BeginTransaction();
        await Assert.That(() => db.BeginTransaction()).ThrowsExactly<InvalidOperationException>();
    }

    [Test]
    public async Task Second_transaction_while_active_throws_async()
    {
        await using var db = Sqlite();
        await using var tx = await db.BeginTransactionAsync();
        await Assert.That(async () => await db.BeginTransactionAsync()).ThrowsExactly<InvalidOperationException>();
    }

    [Test]
    [Arguments("commit")]
    [Arguments("rollback")]
    [Arguments("dispose")]
    public async Task After_completion_commands_run_without_it_and_a_new_one_can_begin(string completion)
    {
        using var db = Sqlite();
        var tx = db.BeginTransaction();
        var command = db.Sql("INSERT INTO TransactionItem VALUES (1, 'a')");
        command.AsNonQuery();
        switch (completion)
        {
            case "commit": tx.Commit(); break;
            case "rollback": tx.Rollback(); break;
            default: tx.Dispose(); break;
        }

        var after = db.Sql("SELECT COUNT(*) FROM TransactionItem");
        after.AsScalar<long>();
        await Assert.That(after.Command.Transaction).IsNull();

        // a command that ran in the transaction runs without it afterwards
        command.Command.CommandText = "INSERT INTO TransactionItem VALUES (2, 'b')";
        command.AsNonQuery();
        await Assert.That(command.Command.Transaction).IsNull();

        using var next = db.BeginTransaction();
        await Assert.That(next).IsNotSameReferenceAs(tx);
    }

    [Test]
    [Arguments(IsolationLevel.Serializable)]
    [Arguments(IsolationLevel.ReadUncommitted)]
    public async Task The_isolation_level_reaches_the_provider(IsolationLevel isolationLevel)
    {
        // Microsoft.Data.Sqlite supports these two (ReadCommitted and RepeatableRead are promoted to Serializable)
        using var db = new Db("Data Source=:memory:;Cache=Shared", SqliteFactory.Instance);
        using var tx = db.BeginTransaction(isolationLevel);
        await Assert.That(tx.Transaction.IsolationLevel).IsEqualTo(isolationLevel);
    }

    [Test]
    public async Task A_Db_on_an_external_connection_tracks_its_transaction()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        using var db = new Db(connection, DbConfig.Default);
        db.Execute("CREATE TABLE TransactionItem (Id INTEGER PRIMARY KEY, Name TEXT NOT NULL)");
        using (var tx = db.BeginTransaction())
        {
            var command = db.Sql("INSERT INTO TransactionItem VALUES (1, 'a')");
            command.AsNonQuery();
            await Assert.That(command.Command.Transaction).IsSameReferenceAs(tx.Transaction);
            tx.Rollback();
        }
        await Assert.That(Count(db)).IsEqualTo(0);
        await Assert.That(connection.State).IsEqualTo(ConnectionState.Open);
    }

    // 2.1 commands run in the transaction

    [Test]
    public async Task Sql_and_Execute_sync_and_async_run_in_the_transaction()
    {
        await using var db = Sqlite();
        await using (var tx = await db.BeginTransactionAsync())
        {
            db.Execute("INSERT INTO TransactionItem VALUES (1, 'a')");
            db.Sql("INSERT INTO TransactionItem VALUES (2, 'b')").AsNonQuery();
            await db.Sql("INSERT INTO TransactionItem VALUES (3, 'c')").AsNonQueryAsync();
            var read = db.Sql("SELECT Name FROM TransactionItem ORDER BY Id");
            await Assert.That(read.AsEnumerable(r => r.GetString(0))).IsEquivalentTo(["a", "b", "c"], CollectionOrdering.Matching);
            await Assert.That(read.Command.Transaction).IsSameReferenceAs(tx.Transaction);
            var readAsync = db.Sql("SELECT COUNT(*) FROM TransactionItem");
            await Assert.That(await readAsync.AsScalarAsync<long>()).IsEqualTo(3);
            await Assert.That(readAsync.Command.Transaction).IsSameReferenceAs(tx.Transaction);
            await tx.RollbackAsync();
        }
        await Assert.That(Count(db)).IsEqualTo(0);
    }

    [Test]
    public async Task A_command_built_before_the_transaction_runs_in_it()
    {
        using var db = Sqlite();
        var command = db.Sql("INSERT INTO TransactionItem VALUES (1, 'a')");
        using (var tx = db.BeginTransaction())
        {
            command.AsNonQuery();
            await Assert.That(command.Command.Transaction).IsSameReferenceAs(tx.Transaction);
            tx.Rollback();
        }
        await Assert.That(Count(db)).IsEqualTo(0);
    }

    [Test]
    public async Task Crud_helpers_without_a_transaction_run_in_it()
    {
        await using var db = Sqlite();
        await using (var tx = await db.BeginTransactionAsync())
        {
            db.Insert([new TransactionItem(1, "a"), new TransactionItem(2, "b")]);
            await db.InsertAsync([new TransactionItem(3, "c")]);
            db.Update([new TransactionItem(1, "A")]);
            await db.DeleteAsync([new TransactionItem(2, "b")]);
            await Assert.That(db.Count<TransactionItem>()).IsEqualTo(2);
            await Assert.That(db.SelectOne<TransactionItem>(1)?.Name).IsEqualTo("A");
            await tx.RollbackAsync();
        }
        await Assert.That(Count(db)).IsEqualTo(0);
    }

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task ExecuteForEach_runs_in_the_transaction_batched_or_not(bool batched)
    {
        // a config that prepares commands disables DbBatch, so this covers both paths of the CRUD helpers
        var config = batched ? DbConfig.Default : new DbConfig(_ => { }, DbConfig.Default.MappingConvention);
        await Assert.That(config.HasNoCommandPreparation).IsEqualTo(batched);
        await using var db = new Db(new SqliteConnection("Data Source=:memory:"), config);
        db.Execute("CREATE TABLE TransactionItem (Id INTEGER PRIMARY KEY, Name TEXT NOT NULL)");
        await using (var tx = await db.BeginTransactionAsync())
        {
            db.ExecuteForEach("INSERT INTO TransactionItem VALUES (@id, @name)", [[("id", 1), ("name", "a")], [("id", 2), ("name", "b")]]);
            await db.ExecuteForEachAsync("INSERT INTO TransactionItem VALUES (@id, @name)", [[("id", 3), ("name", "c")]], null, default);
            await Assert.That(Count(db)).IsEqualTo(3);
            await tx.RollbackAsync();
        }
        await Assert.That(Count(db)).IsEqualTo(0);
        db.Connection.Dispose();
    }

    // 2.3 explicit transactions

    [Test]
    public async Task The_same_transaction_passed_explicitly_is_allowed()
    {
        await using var db = Sqlite();
        await using var tx = await db.BeginTransactionAsync();
        db.Sql("INSERT INTO TransactionItem VALUES (1, 'a')").InTransaction(tx.Transaction).AsNonQuery();
        await db.InsertAsync([new TransactionItem(2, "b")], tx.Transaction);
        await Assert.That(await db.CountAsync<TransactionItem>(tx.Transaction)).IsEqualTo(2);
    }

    [Test]
    public async Task A_different_transaction_throws_and_the_command_is_not_executed()
    {
        using var db = Sqlite();
        using var other = new SqliteConnection("Data Source=:memory:");
        other.Open();
        using var otherTransaction = other.BeginTransaction();
        using var tx = db.BeginTransaction();

        await Assert.That(() => db.Sql("INSERT INTO TransactionItem VALUES (1, 'a')").InTransaction(otherTransaction).AsNonQuery()).ThrowsExactly<InvalidOperationException>();
        await Assert.That(() => db.Insert([new TransactionItem(2, "b")], otherTransaction)).ThrowsExactly<InvalidOperationException>();
        await Assert.That(Count(db)).IsEqualTo(0);
    }

    [Test]
    public async Task A_different_transaction_throws_async()
    {
        await using var db = Sqlite();
        await using var other = new SqliteConnection("Data Source=:memory:");
        await other.OpenAsync();
        await using var otherTransaction = await other.BeginTransactionAsync();
        await using var tx = await db.BeginTransactionAsync();

        await Assert.That(() => db.Sql("INSERT INTO TransactionItem VALUES (1, 'a')").InTransaction(otherTransaction).AsNonQueryAsync()).ThrowsExactly<InvalidOperationException>();
        await Assert.That(async () => await db.InsertAsync([new TransactionItem(2, "b")], otherTransaction)).ThrowsExactly<InvalidOperationException>();
        await Assert.That(Count(db)).IsEqualTo(0);
    }

    [Test]
    public async Task A_transaction_from_the_connection_is_not_attached()
    {
        // Microsoft.Data.Sqlite itself gives new commands the connection's transaction, so ask the Db directly
        using var db = Sqlite();
        using var tx = db.Connection.BeginTransaction();
        await Assert.That(db.TransactionFor(null)).IsNull();
        await Assert.That(db.TransactionFor(tx)).IsSameReferenceAs(tx);
    }

    // 1.2 the scope

    [Test]
    public async Task The_scope_ends_once()
    {
        using var db = Sqlite();
        var tx = db.BeginTransaction();
        await Assert.That(tx.IsCompleted).IsFalse();
        tx.Commit();
        await Assert.That(tx.IsCompleted).IsTrue();
        await Assert.That(() => tx.Commit()).ThrowsExactly<InvalidOperationException>();
        await Assert.That(() => tx.Rollback()).ThrowsExactly<InvalidOperationException>();
        tx.Dispose();
    }

    [Test]
    public async Task Disposing_the_Db_forgets_its_transaction()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        var db = new Db(connection, DbConfig.Default);
        db.BeginTransaction();
        db.Dispose();
        using var again = new Db(connection, DbConfig.Default);
        await Assert.That(again.TransactionFor(null)).IsNull();
    }

    // Npgsql and MySqlConnector keep a transaction's Connection after it ends, as FakeTransaction does: the Db
    // notices the end through the scope.

    [Test]
    [Arguments("commit")]
    [Arguments("rollback")]
    [Arguments("dispose")]
    [Arguments("commitAsync")]
    [Arguments("rollbackAsync")]
    [Arguments("disposeAsync")]
    public async Task A_transaction_that_keeps_its_connection_ends_with_its_scope(string completion)
    {
        var connection = new FakeConnection();
        await using var db = new Db(connection, DbConfig.Default);
        var tx = await db.BeginTransactionAsync();
        var command = db.Sql("UPDATE x SET y = 1");
        command.AsNonQuery();
        await Assert.That(command.Command.Transaction).IsSameReferenceAs(tx.Transaction);
        switch (completion)
        {
            case "commit": tx.Commit(); break;
            case "rollback": tx.Rollback(); break;
            case "dispose": tx.Dispose(); break;
            case "commitAsync": await tx.CommitAsync(); break;
            case "rollbackAsync": await tx.RollbackAsync(); break;
            default: await tx.DisposeAsync(); break;
        }
        await Assert.That(tx.Transaction.Connection).IsNotNull();

        command.AsNonQuery();
        await Assert.That(command.Command.Transaction).IsNull();
        using var next = db.BeginTransaction();
        command.AsNonQuery();
        await Assert.That(command.Command.Transaction).IsSameReferenceAs(next.Transaction);
    }

    [Test]
    public async Task An_ended_scope_does_not_end_the_next_transaction()
    {
        var connection = new FakeConnection();
        using var db = new Db(connection, DbConfig.Default);
        var first = db.BeginTransaction();
        first.Commit();
        using var second = db.BeginTransaction();
        first.Dispose();
        await Assert.That(db.TransactionFor(null)).IsSameReferenceAs(second.Transaction);
    }

    [Test]
    public async Task A_different_transaction_throws_on_the_unbatched_path()
    {
        // a config that prepares commands disables DbBatch
        var config = new DbConfig(_ => { }, DbConfig.Default.MappingConvention);
        using var db = new Db(new SqliteConnection("Data Source=:memory:"), config);
        db.Execute("CREATE TABLE TransactionItem (Id INTEGER PRIMARY KEY, Name TEXT NOT NULL)");
        using var other = new SqliteConnection("Data Source=:memory:");
        other.Open();
        using var otherTransaction = other.BeginTransaction();
        using var tx = db.BeginTransaction();
        await Assert.That(() => db.ExecuteForEach("INSERT INTO TransactionItem VALUES (@id, @name)", [[("id", 1), ("name", "a")]], otherTransaction)).ThrowsExactly<InvalidOperationException>();
        await Assert.That(Count(db)).IsEqualTo(0);
        db.Connection.Dispose();
    }
}
