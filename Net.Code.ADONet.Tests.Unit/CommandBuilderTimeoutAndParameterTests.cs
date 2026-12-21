using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Data;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Net.Code.ADONet.Tests.Unit
{
    public class CommandBuilderTimeoutTests
    {
        private static CommandBuilder Create() => new(new FakeCommand(new FakeConnection()), DbConfig.Default);

        [Test]
        public async Task WithTimeout_SubSecond_RoundsUpInsteadOfDisablingTheTimeout()
        {
            var b = Create().WithTimeout(TimeSpan.FromMilliseconds(500));
            await Assert.That(b.Command.CommandTimeout).IsEqualTo(1);
        }

        [Test]
        public async Task WithTimeout_FractionalSeconds_RoundsUp()
        {
            var b = Create().WithTimeout(TimeSpan.FromSeconds(2.1));
            await Assert.That(b.Command.CommandTimeout).IsEqualTo(3);
        }

        [Test]
        public async Task WithTimeout_WholeSeconds_IsExact()
        {
            var b = Create().WithTimeout(TimeSpan.FromSeconds(30));
            await Assert.That(b.Command.CommandTimeout).IsEqualTo(30);
        }

        [Test]
        public async Task WithTimeout_Zero_MeansNoTimeout()
        {
            var b = Create().WithTimeout(TimeSpan.Zero);
            await Assert.That(b.Command.CommandTimeout).IsEqualTo(0);
        }

        [Test]
        public async Task WithTimeout_Negative_Throws()
        {
            await Assert.That(() => Create().WithTimeout(TimeSpan.FromSeconds(-1))).ThrowsExactly<ArgumentOutOfRangeException>();
        }
    }

    public class CommandBuilderParameterTests
    {
        public class WithIndexerAndWriteOnlyProperty
        {
            private string _secret = "";
            public int Id { get; set; }
            public string this[int i] => i.ToString();
            public string Secret { set => _secret = value; }
            public string PrivateGetter { private get; set; } = "";
            public override string ToString() => _secret + PrivateGetter;
        }

        private static CommandBuilder Create() => new(new FakeCommand(new FakeConnection()), DbConfig.Default);

        [Test]
        public async Task WithParameters_TypeWithIndexerAndNonReadableProperties_OnlyAddsReadableProperties()
        {
            var b = Create().WithParameters(new WithIndexerAndWriteOnlyProperty { Id = 5 });
            var p = b.Command.Parameters.Cast<IDbDataParameter>().Select(x => (x.ParameterName, x.Value)).ToArray();
            await Assert.That(p).IsEquivalentTo(new (string, object?)[] { ("Id", 5) }, CollectionOrdering.Matching);
        }

        [Test]
        public async Task WithParameter_WithDbTypeAndSize_SetsTypeAndSize()
        {
            var b = Create().WithParameter("name", "abc", DbType.AnsiString, 50);
            var p = (IDbDataParameter)b.Command.Parameters["name"];
            await Assert.That(p.DbType).IsEqualTo(DbType.AnsiString);
            await Assert.That(p.Size).IsEqualTo(50);
            await Assert.That(p.Value).IsEqualTo("abc");
        }

        [Test]
        public async Task WithParameter_WithDbTypeAndNull_SetsDbNull()
        {
            var b = Create().WithParameter("name", null, DbType.String);
            var p = (IDbDataParameter)b.Command.Parameters["name"];
            await Assert.That(p.DbType).IsEqualTo(DbType.String);
            await Assert.That(p.Value).IsEqualTo(DBNull.Value);
        }

        [Test]
        public async Task WithParameter_WithDbType_UpdatesExistingParameter()
        {
            var b = Create().WithParameter("id", 1).WithParameter("id", 2L, DbType.Int64);
            await Assert.That(b.Command.Parameters.Cast<IDbDataParameter>()).HasSingleItem();
            var p = (IDbDataParameter)b.Command.Parameters["id"];
            await Assert.That(p.DbType).IsEqualTo(DbType.Int64);
            await Assert.That(p.Value).IsEqualTo(2L);
        }
    }

    public class CommandBuilderCancellationTests
    {
        [Test]
        public async Task AsNonQueryAsync_CancelledToken_Throws()
        {
            var b = new CommandBuilder(new FakeCommand(new FakeConnection()), DbConfig.Default);
            await Assert.That(() => b.AsNonQueryAsync(new CancellationToken(true))).Throws<OperationCanceledException>();
        }

        [Test]
        public async Task AsScalarAsync_CancelledToken_Throws()
        {
            var b = new CommandBuilder(new FakeCommand(new FakeConnection()), DbConfig.Default);
            await Assert.That(() => b.AsScalarAsync<int>(new CancellationToken(true))).Throws<OperationCanceledException>();
        }

        [Test]
        public async Task AsEnumerableAsync_CancelledViaWithCancellation_Throws()
        {
            var command = new FakeCommand(new FakeConnection());
            command.SetResultSet(new[] { new Person { Id = 1 } });
            var b = new CommandBuilder(command, DbConfig.Default);
            await Assert.That(async () =>
            {
                await foreach (var _ in b.AsEnumerableAsync<Person>().WithCancellation(new CancellationToken(true))) { }
            }).Throws<OperationCanceledException>();
        }

        [Test]
        public async Task AsReaderAsync_ReturnsDbDataReader()
        {
            var command = new FakeCommand(new FakeConnection());
            command.SetResultSet(new[] { new Person { Id = 1 } });
            var b = new CommandBuilder(command, DbConfig.Default);
            await using var reader = await b.AsReaderAsync();
            await Assert.That(await reader.ReadAsync()).IsTrue();
        }

        [Test]
        public async Task AsEnumerableAsync_WithDataRecordSelector_MapsRows()
        {
            var command = new FakeCommand(new FakeConnection());
            command.SetResultSet(new[] { new Person { Id = 7 } });
            var b = new CommandBuilder(command, DbConfig.Default);
            var ids = new System.Collections.Generic.List<int>();
            await foreach (var id in b.AsEnumerableAsync((IDataRecord r) => r.GetInt32(r.GetOrdinal("Id")))) ids.Add(id);
            await Assert.That(ids).IsEquivalentTo(new[] { 7 }, CollectionOrdering.Matching);
        }
    }

    public class CaseInsensitiveMappingTests
    {
        public class Source
        {
            public int id { get; set; }
            public string? NAME { get; set; }
        }
        public class Target
        {
            public int Id { get; set; }
            public string? Name { get; set; }
        }
        public class TargetWithCaseVariants
        {
            public string? Name { get; set; }
            public string? NAME { get; set; }
        }

        [Test]
        public async Task AsEnumerable_ColumnNamesDifferInCase_AreMapped()
        {
            var command = new FakeCommand(new FakeConnection());
            command.SetResultSet(new[] { new Source { id = 3, NAME = "x" } });
            var result = new CommandBuilder(command, DbConfig.Default).AsEnumerableByReflection<Target>().Single();
            await Assert.That(result.Id).IsEqualTo(3);
            await Assert.That(result.Name).IsEqualTo("x");
        }

        [Test]
        public async Task AsEnumerable_ExactMatchIsPreferred()
        {
            var command = new FakeCommand(new FakeConnection());
            command.SetResultSet(new[] { new Source { id = 3, NAME = "x" } });
            var result = new CommandBuilder(command, DbConfig.Default).AsEnumerableByReflection<TargetWithCaseVariants>().Single();
            await Assert.That(result.NAME).IsEqualTo("x");
            await Assert.That(result.Name).IsNull();
        }
    }

    public class DbLazyConnectionTests
    {
        [Test]
        public async Task Sql_DoesNotOpenTheConnection()
        {
            var connection = new FakeConnection();
            var db = new Db(connection, DbConfig.Default);
            db.Sql("SELECT 1");
            await Assert.That(connection.State).IsEqualTo(ConnectionState.Closed);
        }

        [Test]
        public async Task Execute_OpensTheConnection()
        {
            var connection = new FakeConnection();
            var db = new Db(connection, DbConfig.Default);
            db.Execute("UPDATE x SET y = 1");
            await Assert.That(connection.State).IsEqualTo(ConnectionState.Open);
        }
    }

    public class CrudParameterTests
    {
        public class Item
        {
            [Key]
            [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
            public int Id { get; set; }
            public string? Name { get; set; }
            public string this[int i] => i.ToString();
        }

        private static (Db db, FakeConnection connection) CreateDb()
        {
            var connection = new FakeConnection();
            return (new Db(connection, DbConfig.Default), connection);
        }

        private static (string, object?)[][] Executed(FakeConnection connection)
            => connection.Commands.SelectMany(c => c.ExecutedNonQueries).Select(p => p.OrderBy(x => x.name).ToArray()).ToArray();

        [Test]
        public async Task Insert_DoesNotBindDatabaseGeneratedKey()
        {
            var (db, connection) = CreateDb();
            db.Insert(new[] { new Item { Id = 1, Name = "a" }, new Item { Id = 2, Name = "b" } });
            await Assert.That(Executed(connection)).IsEquivalentTo(new[] { new (string, object?)[] { ("Name", "a") }, new (string, object?)[] { ("Name", "b") } }, CollectionOrdering.Matching);
        }

        [Test]
        public async Task Update_BindsAllColumns()
        {
            var (db, connection) = CreateDb();
            db.Update(new[] { new Item { Id = 1, Name = "a" } });
            await Assert.That(Executed(connection)).IsEquivalentTo(new[] { new (string, object?)[] { ("Id", 1), ("Name", "a") } }, CollectionOrdering.Matching);
        }

        [Test]
        public async Task Delete_OnlyBindsKey()
        {
            var (db, connection) = CreateDb();
            db.Delete(new[] { new Item { Id = 1, Name = "a" } });
            await Assert.That(Executed(connection)).IsEquivalentTo(new[] { new (string, object?)[] { ("Id", 1) } }, CollectionOrdering.Matching);
        }

        [Test]
        public async Task InsertAsync_DoesNotBindDatabaseGeneratedKey()
        {
            var (db, connection) = CreateDb();
            await db.InsertAsync(new[] { new Item { Id = 1, Name = "a" } }, CancellationToken.None);
            await Assert.That(Executed(connection)).IsEquivalentTo(new[] { new (string, object?)[] { ("Name", "a") } }, CollectionOrdering.Matching);
        }

        [Test]
        public async Task Query_IgnoresIndexer()
        {
            var query = QueryFactory<Item>.Get(MappingConvention.Default);
            await Assert.That(query.Insert).IsEqualTo("INSERT INTO Item (Name) VALUES (@Name)");
            await Assert.That(query.SelectAll).IsEqualTo("SELECT Id, Name FROM Item");
        }
    }
}
