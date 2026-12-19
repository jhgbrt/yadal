using System.Linq;
using System.Threading.Tasks;

using Net.Code.ADONet;
using Net.Code.ADONet.Extensions.SqlClient;
using Net.Code.ADONet.Tests.Integration.Data;
using Net.Code.ADONet.Tests.Integration.Databases;

using Xunit;

namespace IntegrationTests
{
    // Command recording (command-recording) on each provider: rows read everywhere, CRUD batches as one entry per
    // DbBatch where the CRUD helpers use DbBatch, one entry per command elsewhere (Oracle), bulk copy on SQL Server.
    public abstract partial class DatabaseTest<T>
    {
        static bool UsesBatches(IDatabaseImpl target) => target is SqlServerDb or PostgreSqlDb;

        [SkippableFact]
        public void Recording_RowsRead()
        {
            var db = _testHelper.Db;
            using var recording = db.StartRecording();
            var products = _testHelper.GetAllProducts();
            var people = _testHelper.GetAllPeopleGeneric();
            var count = _testHelper.GetCountOfPeople();

            Assert.Equal(
                [RecordedCommandKind.Reader, RecordedCommandKind.Reader, RecordedCommandKind.Scalar],
                recording.Commands.Select(c => c.Kind));
            Assert.Equal([products.Count], recording.Commands[0].RowsRead!);
            Assert.Equal([people.Count], recording.Commands[1].RowsRead!);
            Assert.NotNull(recording.Commands[2].ScalarValue);
            Assert.Equal(count, System.Convert.ToInt32(recording.Commands[2].ScalarValue));
        }

        [SkippableFact]
        public async Task Recording_RowsReadAsync()
        {
            var db = _testHelper.Db;
            using var recording = db.StartRecording();
            var products = await _testHelper.GetAllProductsAsync();
            Assert.Equal([products.Count], recording.Commands.Single().RowsRead!);
        }

        [SkippableFact]
        public async Task Recording_Insert()
        {
            var people = FakeData.People.List(3).ToArray();
            var db = _testHelper.Db;
            using var recording = db.StartRecording();
            await db.InsertAsync(people);

            if (UsesBatches(_testHelper.Target))
            {
                var entry = Assert.Single(recording.Commands);
                Assert.Equal(RecordedCommandKind.Batch, entry.Kind);
                Assert.Equal(3, entry.CommandCount);
                Assert.Equal(3, entry.ParameterSets.Count);
            }
            else if (_testHelper.Target is OracleDb)
            {
                Assert.Equal(3, recording.Commands.Count);
                Assert.All(recording.Commands, c =>
                {
                    Assert.Equal(RecordedCommandKind.NonQuery, c.Kind);
                    Assert.Equal(1, c.RowsAffected);
                });
            }
            Assert.All(recording.Commands, c => Assert.Null(c.ExceptionType));
            _testHelper.Delete(people);
        }

        [SkippableFact]
        public void Recording_BulkCopy()
        {
            Skip.IfNot(_testHelper.Target.SupportsBulkInsert, "bulk copy is SQL Server only");
            var people = FakeData.People.List(100).ToArray();
            var db = _testHelper.Db;
            using var recording = db.StartRecording();
            db.BulkCopy(people);

            var entry = Assert.Single(recording.Commands);
            Assert.Equal(RecordedCommandKind.BulkCopy, entry.Kind);
            Assert.Equal(_testHelper.GetTableName<Person>(), entry.CommandText);
            Assert.Contains(_testHelper.GetColumnName<Person>(nameof(Person.Email)), entry.Columns);
            Assert.Equal(100, entry.RowsAffected);
            Assert.Empty(entry.Parameters);
            Assert.DoesNotContain(people[0].Email!, recording.ToText());
        }
    }
}
