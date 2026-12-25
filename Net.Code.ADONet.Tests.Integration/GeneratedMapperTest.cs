using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

using Microsoft.Extensions.Logging.Abstractions;

using Net.Code.ADONet.Tests.Integration.Data;
using Net.Code.ADONet.Tests.Integration.Databases;
using Net.Code.ADONet.Tests.Integration.TestSupport;

namespace IntegrationTests.Mapping
{

    [NotInParallel(DatabaseFixture.NotInParallelKey)]
    public abstract class GeneratedMapperTest<T>(DatabaseFixture<T> target) : IDisposable where T : IDatabaseImpl, new()
    {
        private readonly TextWriter _output = Console.Out;

        [Before(Test)]
        public void Initialize()
        {
            target.EnsureCreated();
            Skip.Unless(target.IsAvailable, target.ConnectionFailureException?.Message ?? "");
            _testHelper = new DbTestHelper<T>(target.Target, target.CreateDb(NullLogger.Instance));
            _testHelper.Initialize();
            _testHelper.BulkInsert(FakeData.People.List(1000));
        }

        private DbTestHelper<T> _testHelper = null!;

        public void Dispose()
        {
            _output.WriteLine($"{GetType()} - cleanup");
            // null when the test was skipped before the setup
            _testHelper?.Cleanup();
        }

        [Test]
        public async Task GeneratedMapperReadsTheSameValuesAsReflection()
        {
            var byReflection = _testHelper.GetAllPeopleGeneric().Select(Values);
            var generated = _testHelper.GetAllPeopleWithDataReaderMapper().Select(Values).ToList();

            await Assert.That(generated.Count).IsEqualTo(1000);
            await Assert.That(generated.SequenceEqual(byReflection)).IsTrue();
        }

        // Person.Equals compares only the Id
        private static (int, string?, string?, int, int?, DateTime, DateTime) Values(Person p)
            => (p.Id, p.Email, p.Name, p.RequiredNumber, p.OptionalNumber, p.RegisteredAt, p.BirthDate);
    }

    namespace GeneratedMapper
    {
        [Property("Database", "SQLITE")]
        [InheritsTests]
        [ClassDataSource<DatabaseFixture<SqLiteDb>>(Shared = SharedType.PerClass)]
        public class SqLite(DatabaseFixture<SqLiteDb> fixture) : GeneratedMapperTest<SqLiteDb>(fixture);
        [Property("Database", "SQLSERVER")]
        [InheritsTests]
        [ClassDataSource<DatabaseFixture<SqlServerDb>>(Shared = SharedType.PerClass)]
        public class SqlServer(DatabaseFixture<SqlServerDb> fixture) : GeneratedMapperTest<SqlServerDb>(fixture);
    }
}
