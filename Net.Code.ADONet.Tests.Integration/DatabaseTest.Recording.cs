using System.Linq;
using System.Threading.Tasks;

using Net.Code.ADONet;
using Net.Code.ADONet.Extensions.SqlClient;
using Net.Code.ADONet.Tests.Integration.Data;
using Net.Code.ADONet.Tests.Integration.Databases;


namespace IntegrationTests
{
    // Command recording (command-recording) on each provider: rows read everywhere, CRUD batches as one entry per
    // DbBatch where the CRUD helpers use DbBatch, one entry per command elsewhere (Oracle), bulk copy on SQL Server.
    public abstract partial class DatabaseTest<T>
    {
        static bool UsesBatches(IDatabaseImpl target) => target is SqlServerDb or PostgreSqlDb;

        [Test]
        public async Task Recording_RowsRead()
        {
            var db = _testHelper.Db;
            using var recording = db.StartRecording();
            var products = _testHelper.GetAllProducts();
            var people = _testHelper.GetAllPeopleGeneric();
            var count = _testHelper.GetCountOfPeople();

            await Assert.That(recording.Commands.Select(c => c.Kind)).IsEquivalentTo([RecordedCommandKind.Reader, RecordedCommandKind.Reader, RecordedCommandKind.Scalar], CollectionOrdering.Matching);
            await Assert.That(recording.Commands[0].RowsRead!).IsEquivalentTo([products.Count], CollectionOrdering.Matching);
            await Assert.That(recording.Commands[1].RowsRead!).IsEquivalentTo([people.Count], CollectionOrdering.Matching);
            await Assert.That(recording.Commands[2].ScalarValue).IsNotNull();
            await Assert.That(System.Convert.ToInt32(recording.Commands[2].ScalarValue)).IsEqualTo(count);
        }

        [Test]
        public async Task Recording_RowsReadAsync()
        {
            var db = _testHelper.Db;
            using var recording = db.StartRecording();
            var products = await _testHelper.GetAllProductsAsync();
            await Assert.That(recording.Commands.Single().RowsRead!).IsEquivalentTo([products.Count], CollectionOrdering.Matching);
        }

        [Test]
        public async Task Recording_Insert()
        {
            var people = FakeData.People.List(3).ToArray();
            var db = _testHelper.Db;
            using var recording = db.StartRecording();
            await db.InsertAsync(people);

            if (UsesBatches(_testHelper.Target))
            {
                var entry = await Assert.That(recording.Commands).HasSingleItem();
                await Assert.That(entry.Kind).IsEqualTo(RecordedCommandKind.Batch);
                await Assert.That(entry.CommandCount).IsEqualTo(3);
                await Assert.That(entry.ParameterSets.Count).IsEqualTo(3);
            }
            else if (_testHelper.Target is OracleDb)
            {
                await Assert.That(recording.Commands.Count).IsEqualTo(3);
                foreach (var c in recording.Commands)
                {
                    await Assert.That(c.Kind).IsEqualTo(RecordedCommandKind.NonQuery);
                    await Assert.That(c.RowsAffected).IsEqualTo(1);
                }
            }
            foreach (var c in recording.Commands)
                await Assert.That(c.ExceptionType).IsNull();
            _testHelper.Delete(people);
        }

        [Test]
        public async Task Recording_BulkCopy()
        {
            Skip.Unless(_testHelper.Target.SupportsBulkInsert, "bulk copy is SQL Server only");
            var people = FakeData.People.List(100).ToArray();
            var db = _testHelper.Db;
            using var recording = db.StartRecording();
            db.BulkCopy(people);

            var entry = await Assert.That(recording.Commands).HasSingleItem();
            await Assert.That(entry.Kind).IsEqualTo(RecordedCommandKind.BulkCopy);
            await Assert.That(entry.CommandText).IsEqualTo(_testHelper.GetTableName<Person>());
            await Assert.That(entry.Columns).Contains(_testHelper.GetColumnName<Person>(nameof(Person.Email)));
            await Assert.That(entry.RowsAffected).IsEqualTo(100);
            await Assert.That(entry.Parameters).IsEmpty();
            await Assert.That(recording.ToText()).DoesNotContain(people[0].Email!);
        }
    }
}
