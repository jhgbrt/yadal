using System.Linq;
using System.Threading.Tasks;

using Net.Code.ADONet;
using Net.Code.ADONet.Tests.Integration.Data;


namespace IntegrationTests
{
    // A transaction begun through the Db (spec transactions) on each provider: commands, CRUD helpers and (SQL Server)
    // bulk copy run in it without being given it; SQL Server and MySQL refuse a command that lacks it.
    public abstract partial class DatabaseTest<T>
    {
        [Test]
        public async Task Transaction_UnitOfWork_Rollback()
        {
            var db = _testHelper.Db;
            var before = _testHelper.GetCountOfPeople();
            var bulk = FakeData.People.List(20).ToArray();
            using (var tx = db.BeginTransaction())
            {
                _testHelper.Insert(people: FakeData.People.List(3));
                db.Sql("DELETE FROM " + _testHelper.GetTableName<Person>()).AsNonQuery();
                _testHelper.BulkInsert(bulk);
                await Assert.That(_testHelper.GetCountOfPeople()).IsEqualTo(bulk.Length);
                tx.Rollback();
            }
            await Assert.That(_testHelper.GetCountOfPeople()).IsEqualTo(before);
        }

        [Test]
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
                await Assert.That(await db.Sql(delete).AsNonQueryAsync()).IsEqualTo(1);
                await _testHelper.BulkInsertAsync(bulk);
                await tx.CommitAsync();
            }
            await Assert.That(await _testHelper.GetCountOfPeopleAsync()).IsEqualTo(before + 2 + bulk.Length);
        }

        // design D1: once the scope ends the transaction, the Db no longer attaches it, also on providers that keep
        // DbTransaction.Connection after completion (Npgsql, MySqlConnector)
        [Test]
        [Arguments("commit")]
        [Arguments("rollback")]
        [Arguments("dispose")]
        public async Task Transaction_AfterCompletion_IsNoLongerAttached(string completion)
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

            await Assert.That(count.AsScalar<int>()).IsEqualTo(inside);
            await Assert.That(_testHelper.GetCountOfPeople()).IsEqualTo(inside);
            using var next = db.BeginTransaction();
            await Assert.That(count.AsScalar<int>()).IsEqualTo(inside);
            await Assert.That(count.Command.Transaction).IsSameReferenceAs(next.Transaction);
            next.Rollback();
        }

        // Npgsql reuses the transaction object of a connection for its next transaction
        [Test]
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
                await Assert.That(await _testHelper.GetCountOfPeopleAsync()).IsEqualTo(before + 5);
                await second.RollbackAsync();
            }
            await Assert.That(await _testHelper.GetCountOfPeopleAsync()).IsEqualTo(before + 2);
        }
    }
}
