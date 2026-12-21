using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;

using Microsoft.Extensions.Logging.Abstractions;

using Net.Code.ADONet.Tests.Integration.Data;
using Net.Code.ADONet.Tests.Integration.Databases;
using Net.Code.ADONet.Tests.Integration.TestSupport;

namespace IntegrationTests.Performance
{

    [NotInParallel(DatabaseFixture.NotInParallelKey)]
    public abstract class PerformanceTest<T>(DatabaseFixture<T> target) : IDisposable where T : IDatabaseImpl, new()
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
        public async Task WhenMappingWithCachedSetterMap_ThenMappingIsFaster()
        {
            _testHelper.GetAllPeopleGeneric();
            _testHelper.GetAllPeopleGenericLegacy();
            _testHelper.GetAllPeopleWithDataReaderMapper();

            var fast = Measure(
                () => { for (int i = 0; i < 100; i++) _testHelper.GetAllPeopleGeneric(); }
                );
            _output.WriteLine(fast.ToString());

            var slow = Measure(
                () => { for (int i = 0; i < 100; i++) _testHelper.GetAllPeopleGenericLegacy(); }
            );
            _output.WriteLine(slow.ToString());

            var evenfaster = Measure(
                () => { for (int i = 0; i < 100; i++) _testHelper.GetAllPeopleWithDataReaderMapper(); }
                );
            _output.WriteLine(evenfaster.ToString());

            //Assert.True(slow > fast, $"Mapping using cached setters is slower! (old method: {slow}, new method: {fast})");
            await Assert.That(fast > evenfaster).IsTrue().Because($"Mapping using cached setters is faster than source generated datarecord mapper!");
        }

        private static TimeSpan Measure(Action action)
        {
            var sw = Stopwatch.StartNew();
            action();
            return sw.Elapsed;
        }
    }

    namespace Performance
    {
        [Property("Database", "SQLITE")]
        [InheritsTests]
        [ClassDataSource<DatabaseFixture<SqLiteDb>>(Shared = SharedType.PerClass)]
        public class SqLite(DatabaseFixture<SqLiteDb> fixture) : PerformanceTest<SqLiteDb>(fixture);
        [Property("Database", "SQLSERVER")]
        [InheritsTests]
        [ClassDataSource<DatabaseFixture<SqlServerDb>>(Shared = SharedType.PerClass)]
        public class SqlServer(DatabaseFixture<SqlServerDb> fixture) : PerformanceTest<SqlServerDb>(fixture);
    }
}
