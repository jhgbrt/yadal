using System;
using System.Data;
using System.Linq;
using System.Threading.Tasks;
using Net.Code.ADONet.Tests.Integration.Data;
using Net.Code.ADONet.Tests.Integration.Databases;
using Net.Code.ADONet.Tests.Integration.TestSupport;
using Xunit;
using Xunit.Abstractions;
using Net.Code.ADONet;
using System.Windows.Markup;

// ReSharper disable UnusedMember.Local
// ReSharper disable InconsistentNaming
namespace IntegrationTests
{
    [CollectionDefinition("Database collection")]
    public class DatabaseCollection
    {
    }

    [Collection("Database collection")]
    public abstract partial class DatabaseTest<T> : IDisposable where T : IDatabaseImpl, new()
    {
        protected readonly DbTestHelper<T> _testHelper;
        private readonly Person[] _people;
        private readonly Address[] _addresses;
        private readonly Product[] _products;
        private readonly ITestOutputHelper _output;


        protected DatabaseTest(ITestOutputHelper output, DatabaseFixture<T> fixture)
        {
            // In CI, YADAL_REQUIRE_DATABASES lists the targets that must be reachable (e.g. "SqlServer,Oracle"):
            // for those, an unreachable database fails the test instead of skipping it.
            var required = (Environment.GetEnvironmentVariable("YADAL_REQUIRE_DATABASES") ?? "")
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (!fixture.IsAvailable && required.Contains(fixture.Target.Name, StringComparer.OrdinalIgnoreCase))
                throw new InvalidOperationException($"{fixture.Target.Name} is required but not reachable", fixture.ConnectionFailureException);
            Skip.IfNot(fixture.IsAvailable, fixture.ConnectionFailureException?.Message);
            _output = output;
            _output.WriteLine($"{GetType()} - initialize");
            _people = FakeData.People.List(10).ToArray();
            _addresses = FakeData.Addresses.List(10);
            _products = FakeData.Products.List(10);
            _testHelper = new DbTestHelper<T>(fixture.Target, fixture.CreateDb(XUnitLogger.CreateLogger(output)));
            try
            {
                _testHelper.Initialize();
                _testHelper.Insert(
                    people: _people.Take(5),
                    addresses: _addresses,
                    products: _products);
                _testHelper.InsertAsync(
                    people: _people.Skip(5)
                    ).Wait();
            }
            catch (Exception e)
            {
                _output.WriteLine(e.ToString());
                throw;
            }
        }

        public void Dispose()
        {
            _testHelper.Cleanup();
        }

        [SkippableFact]
        public void UpdateAll()
        {
            var people = _testHelper.GetAllPeopleGeneric();
            foreach (var p in people)
            {
                p.RequiredNumber = 9999;
            }
            _testHelper.Update(people);
            people = _testHelper.GetAllPeopleGeneric();
            Assert.True(people.All(p => p.RequiredNumber == 9999));
        }

        [SkippableFact]
        public void Delete()
        {
            var people = _testHelper.GetAllPeopleGeneric();
            var first = people.Take(1);
            _testHelper.Delete(first);
            var people2 = _testHelper.GetAllPeopleGeneric();
            Assert.DoesNotContain(first.Single(), people2);
        }

        [SkippableFact]
        public async Task DeleteAsync()
        {
            var people = _testHelper.GetAllPeopleGeneric();
            var first = people.Take(1);
            await _testHelper.DeleteAsync(people);
            var people2 = _testHelper.GetAllPeopleGeneric();
            Assert.DoesNotContain(first.Single(), people2);
        }

        [SkippableFact]
        public void SelectOne()
        {
            var key = _people.First().Id;
            var person = _testHelper.SelectOne(key);
            Assert.Equal(person, _people.First());
        }


        [SkippableFact]
        public void CountIsExpected()
        {
            var count = _testHelper.GetCountOfPeople();
            Assert.Equal(10, count);
        }

        [SkippableFact]
        public async Task CountIsExpectedAsync()
        {
            var count = await _testHelper.GetCountOfPeopleAsync();
            Assert.Equal(10, count);
        }

        [SkippableFact]
        public void GetAllPeopleGeneric()
        {
            var result = _testHelper.GetAllPeopleGeneric();
            Assert.Equal(_people, result);
        }

        [SkippableFact]
        public void GetAllPeopleWithMappingFunction()
        {
            var result = _testHelper.GetAllPeopleWithMappingFunction();
            Assert.Equal(_people, result);
        }

        [SkippableFact]
        public async Task GetAllPeopleWithMappingFunctionAsync()
        {
            var result = await _testHelper.GetAllPeopleWithMappingFunctionAsync();
            Assert.Equal(_people, result);
        }

        [SkippableFact]
        public void GetAllProducts()
        {
            var result = _testHelper.GetAllProducts();
            Assert.Equal(_products, result);
        }

        [SkippableFact]
        public void GetAllAddresses()
        {
            var result = _testHelper.GetAllAddresses();
            Assert.Equal(_addresses, result);
        }

        [SkippableFact]
        public void AsDataTable()
        {
            var result = _testHelper.PeopleAsDataTable();
            Assert.Equal(_people.Select(p => p.Id).ToArray(), result.Rows.OfType<DataRow>().Select(dr => (int)dr["Id"]).ToArray());
            var columnName = _testHelper.GetColumnName<Person>(nameof(Person.OptionalNumber));
            Assert.Equal(_people.Select(p => p.OptionalNumber).ToArray(), result.Rows.OfType<DataRow>().Select(dr => dr.Field<int?>(columnName)).ToArray());
        }

        [SkippableFact]
        public void MultiResultSet()
        {
            var result = _testHelper.AsMultiResultSet();
            Assert.Equal(_people, result.Item1.ToArray());
            Assert.Equal(_addresses, result.Item2.ToArray());
        }

        [SkippableFact]
        public async Task MultiResultSetAsync()
        {
            var result = await _testHelper.AsMultiResultSetAsync();
            Assert.Equal(_people, result.Item1.ToArray());
            Assert.Equal(_addresses, result.Item2.ToArray());
        }

        [SkippableFact]
        public void MultiResultSet_GeneratedTypes()
        {
            var (first, second) = _testHelper.ProductsAsMultiResultSet();
            Assert.Equal(_products, first.ToArray());
            Assert.Equal(_products, second.ToArray());
        }

        [SkippableFact]
        public async Task MultiResultSetAsync_GeneratedTypes()
        {
            var (first, second) = await _testHelper.ProductsAsMultiResultSetAsync();
            Assert.Equal(_products, first.ToArray());
            Assert.Equal(_products, second.ToArray());
        }

        [SkippableFact]
        public void GetSchemaTable()
        {
            var dt = _testHelper.GetSchemaTable();
            Assert.NotNull(dt);
            foreach (DataColumn dc in dt.Columns)
            {
                _output.WriteLine($"{dc.ColumnName} ({dc.DataType})");
            }
        }

        [SkippableFact]
        public void InsertAndGet()
        {
            var person = FakeData.People.One();
            _testHelper.Insert(people: new[] { person });
            var result = _testHelper.Get(person.Id);
            Assert.Equal(person, result);
        }

        [SkippableFact]
        public async Task InsertAndGetAsync()
        {
            var person = FakeData.People.One();
            await _testHelper.InsertAsync(people: new[] { person });
            var result = await _testHelper.GetAsync(person.Id);
            Assert.Equal(person, result);
        }

        [SkippableFact]
        public void GetByIdList()
        {
            var (ids, result) = _testHelper.GetByIdList();
            Assert.Equal(ids, result.Select(p => p.Id).ToList());
        }

        [SkippableFact]
        public void BulkCopy()
        {
            _testHelper.BulkInsert(FakeData.People.List(100));
        }
        [SkippableFact]
        public async Task BulkCopyAsync()
        {
            await _testHelper.BulkInsertAsync(FakeData.People.List(100));
        }

        // more items than fit in one DbBatch (Db.DefaultBatchSize), for providers that support batching
        [SkippableFact]
        public void InsertUpdateDelete_ManyItems()
        {
            var people = FakeData.People.List(250).ToArray();
            var before = _testHelper.GetCountOfPeople();

            _testHelper.Insert(people: people);
            Assert.Equal(before + people.Length, _testHelper.GetCountOfPeople());

            foreach (var p in people) p.Email = $"updated{p.Id}@example.com";
            _testHelper.Update(people);
            Assert.Equal(people.Last().Email, _testHelper.SelectOne(people.Last().Id)!.Email);

            _testHelper.Delete(people);
            Assert.Equal(before, _testHelper.GetCountOfPeople());
        }

        [SkippableFact]
        public async Task InsertDeleteAsync_ManyItems()
        {
            var people = FakeData.People.List(250).ToArray();
            var before = await _testHelper.GetCountOfPeopleAsync();

            await _testHelper.InsertAsync(people: people);
            Assert.Equal(before + people.Length, await _testHelper.GetCountOfPeopleAsync());

            await _testHelper.DeleteAsync(people);
            Assert.Equal(before, await _testHelper.GetCountOfPeopleAsync());
        }
    }

    namespace Database
    {
        [Trait("Database", "SQLSERVER")]
        public class SqlServer : DatabaseTest<SqlServerDb>, IClassFixture<DatabaseFixture<SqlServerDb>>
        {
            public SqlServer(DatabaseFixture<SqlServerDb> fixture, ITestOutputHelper output)
            : base(output, fixture) { }
            
        }
        [Trait("Database", "ORACLE")]
        public class Oracle : DatabaseTest<OracleDb>, IClassFixture<DatabaseFixture<OracleDb>>
        {
            public Oracle(DatabaseFixture<OracleDb> fixture, ITestOutputHelper output)
            : base(output, fixture) { }
        }
        [Trait("Database", "SQLITE")]
        public class SqLite : DatabaseTest<SqLiteDb>, IClassFixture<DatabaseFixture<SqLiteDb>>
        {
            public SqLite(DatabaseFixture<SqLiteDb> fixture, ITestOutputHelper output)
            : base(output, fixture) { }
        }
        [Trait("Database", "MSSQLITE")]
        public class MSSqLite : DatabaseTest<SqLiteDb>, IClassFixture<DatabaseFixture<SqLiteDb>>
        {
            public MSSqLite(DatabaseFixture<SqLiteDb> fixture, ITestOutputHelper output)
            : base(output, fixture) { }
        }
        [Trait("Database", "MYSQL")]
        public class MySql : DatabaseTest<MySqlDb>, IClassFixture<DatabaseFixture<MySqlDb>>
        {
            public MySql(DatabaseFixture<MySqlDb> fixture, ITestOutputHelper output)
            : base(output, fixture) { }
        }
        [Trait("Database", "POSTGRES")]
        public class Postgres : DatabaseTest<PostgreSqlDb>, IClassFixture<DatabaseFixture<PostgreSqlDb>>
        {
            private readonly DatabaseFixture<PostgreSqlDb> _fixture;
            public Postgres(DatabaseFixture<PostgreSqlDb> fixture, ITestOutputHelper output)
            : base(output, fixture) { _fixture = fixture; }

            [SkippableFact]
            public async Task Db_FromNpgsqlDataSource_UsesPostgresConventionAndExecutesQueries()
            {
                await using var dataSource = Npgsql.NpgsqlDataSource.Create(Net.Code.ADONet.Tests.Integration.Configuration.ConnectionStrings[_fixture.Target.Name]);
                await using var db = new Db(dataSource);

                Assert.Equal(DbConfig.PostGreSQL.MappingConvention, db.MappingConvention);

                await db.ConnectAsync(System.Threading.CancellationToken.None);
                var result = await db.Sql("SELECT @a + @b").WithParameters(new { a = 1, b = 2 }).AsScalarAsync<int>(System.Threading.CancellationToken.None);
                Assert.Equal(3, result);
            }
        }
        //[Trait("Database", "DB2")]
        //public class DB2 : DatabaseTest<DB2Db>, IClassFixture<DatabaseFixture<DB2Db>>
        //{
        //    public DB2(DatabaseFixture<DB2Db> fixture, ITestOutputHelper output)
        //    : base(output, fixture) { }
        //}
    }
}

