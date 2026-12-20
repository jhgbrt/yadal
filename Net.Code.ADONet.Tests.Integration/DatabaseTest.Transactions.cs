using System.Linq;
using System.Threading.Tasks;

using Net.Code.ADONet;
using Net.Code.ADONet.Tests.Integration.Data;

using Xunit;

namespace IntegrationTests
{
    // A transaction begun through the Db (spec transactions) on each provider: commands, CRUD helpers and (SQL Server)
    // bulk copy run in it without being given it; SQL Server and MySQL refuse a command that lacks it.
    public abstract partial class DatabaseTest<T>
    {
        [SkippableFact]
        public void Transaction_UnitOfWork_Rollback()
        {
            var db = _testHelper.Db;
            var before = _testHelper.GetCountOfPeople();
            var bulk = FakeData.People.List(20).ToArray();
            using (var tx = db.BeginTransaction())
            {
                _testHelper.Insert(people: FakeData.People.List(3));
                db.Sql("DELETE FROM " + _testHelper.GetTableName<Person>()).AsNonQuery();
                _testHelper.BulkInsert(bulk);
                Assert.Equal(bulk.Length, _testHelper.GetCountOfPeople());
                tx.Rollback();
            }
            Assert.Equal(before, _testHelper.GetCountOfPeople());
        }

        [SkippableFact]
        public async Task Transaction_UnitOfWork_CommitAsync()
        {
            var db = _testHelper.Db;
            var before = await _testHelper.GetCountOfPeopleAsync();
            var people = FakeData.People.List(3).ToArray();
            var bulk = FakeData.People.List(20).ToArray();
            await using (var tx = await db.BeginTransactionAsync())
            {
                await _testHelper.InsertAsync(people);
                var delete = "DELETE FROM " + _testHelper.GetTableName<Person>()
                    + " WHERE " + _testHelper.GetColumnName<Person>(nameof(Person.Id)) + " = " + people[0].Id;
                Assert.Equal(1, await db.Sql(delete).AsNonQueryAsync());
                await _testHelper.BulkInsertAsync(bulk);
                await tx.CommitAsync();
            }
            Assert.Equal(before + 2 + bulk.Length, await _testHelper.GetCountOfPeopleAsync());
        }

        // design D1: once the scope ends the transaction, the Db no longer attaches it, also on providers that keep
        // DbTransaction.Connection after completion (Npgsql, MySqlConnector)
        [SkippableTheory]
        [InlineData("commit")]
        [InlineData("rollback")]
        [InlineData("dispose")]
        public void Transaction_AfterCompletion_IsNoLongerAttached(string completion)
        {
            var db = _testHelper.Db;
            var tx = db.BeginTransaction();
            var count = db.Sql("SELECT COUNT(*) FROM " + _testHelper.GetTableName<Person>());
            var inside = count.AsScalar<int>();
            switch (completion)
            {
                case "commit": tx.Commit(); break;
                case "rollback": tx.Rollback(); break;
                default: tx.Dispose(); break;
            }

            Assert.Equal(inside, count.AsScalar<int>());
            Assert.Equal(inside, _testHelper.GetCountOfPeople());
            using var next = db.BeginTransaction();
            Assert.Equal(inside, count.AsScalar<int>());
            Assert.Same(next.Transaction, count.Command.Transaction);
            next.Rollback();
        }

        // Npgsql reuses the transaction object of a connection for its next transaction
        [SkippableFact]
        public async Task Transaction_CommitThenBeginAgain_RunsInTheNewOne()
        {
            var db = _testHelper.Db;
            var before = await _testHelper.GetCountOfPeopleAsync();
            await using (var first = await db.BeginTransactionAsync())
            {
                await _testHelper.InsertAsync(FakeData.People.List(2));
                await first.CommitAsync();
            }
            await using (var second = await db.BeginTransactionAsync())
            {
                await _testHelper.InsertAsync(FakeData.People.List(3));
                Assert.Equal(before + 5, await _testHelper.GetCountOfPeopleAsync());
                await second.RollbackAsync();
            }
            Assert.Equal(before + 2, await _testHelper.GetCountOfPeopleAsync());
        }
    }
}
