using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Markup;
using Net.Code.ADONet;
using Net.Code.ADONet.Tests.Integration.Data;
using Net.Code.ADONet.Tests.Integration.Databases;
using Net.Code.ADONet.Tests.Integration.TestSupport;

// ReSharper disable UnusedMember.Local
// ReSharper disable InconsistentNaming
namespace IntegrationTests
{
    // Every test sets up and cleans up the same tables of its database: the database tests run one at a time.
    [NotInParallel(DatabaseFixture.NotInParallelKey)]
    public abstract partial class DatabaseTest<T>(DatabaseFixture<T> fixture) : IDisposable where T : IDatabaseImpl, new()
    {
        protected DbTestHelper<T> _testHelper = null!;
        private Person[] _people = null!;
        private Address[] _addresses = null!;
        private Product[] _products = null!;
        private readonly TextWriter _output = Console.Out;

        [Before(Test)]
        public async Task Initialize()
        {
            fixture.EnsureCreated();
            // In CI, YADAL_REQUIRE_DATABASES lists the targets that must be reachable (e.g. "SqlServer,Oracle"):
            // for those, an unreachable database fails the test instead of skipping it.
            var required = (Environment.GetEnvironmentVariable("YADAL_REQUIRE_DATABASES") ?? "")
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (!fixture.IsAvailable && required.Contains(fixture.Target.Name, StringComparer.OrdinalIgnoreCase))
                throw new InvalidOperationException($"{fixture.Target.Name} is required but not reachable", fixture.ConnectionFailureException);
            Skip.Unless(fixture.IsAvailable, fixture.ConnectionFailureException?.Message ?? "");
            _output.WriteLine($"{GetType()} - initialize");
            _people = FakeData.People.List(10).ToArray();
            _addresses = FakeData.Addresses.List(10);
            _products = FakeData.Products.List(10);
            _testHelper = new DbTestHelper<T>(fixture.Target, fixture.CreateDb(TestLogger.CreateLogger(_output)));
            try
            {
                _testHelper.Initialize();
                _testHelper.Insert(
                    people: _people.Take(5),
                    addresses: _addresses,
                    products: _products);
                await _testHelper.InsertAsync(
                    people: _people.Skip(5)
                    );
            }
            catch (Exception e)
            {
                _output.WriteLine(e.ToString());
                throw;
            }
        }

        public void Dispose()
        {
            // null when the test was skipped before the setup
            _testHelper?.Cleanup();
        }

        [Test]
        public async Task UpdateAll()
        {
            var people = _testHelper.GetAllPeopleGeneric();
            foreach (var p in people)
            {
                p.RequiredNumber = 9999;
            }
            _testHelper.Update(people);
            people = _testHelper.GetAllPeopleGeneric();
            await Assert.That(people.All(p => p.RequiredNumber == 9999)).IsTrue();
        }

        [Test]
        public async Task Delete()
        {
            var people = _testHelper.GetAllPeopleGeneric();
            var first = people.Take(1);
            _testHelper.Delete(first);
            var people2 = _testHelper.GetAllPeopleGeneric();
            await Assert.That(people2).DoesNotContain(first.Single());
        }

        [Test]
        public async Task DeleteAsync()
        {
            var people = _testHelper.GetAllPeopleGeneric();
            var first = people.Take(1);
            await _testHelper.DeleteAsync(people);
            var people2 = _testHelper.GetAllPeopleGeneric();
            await Assert.That(people2).DoesNotContain(first.Single());
        }

        [Test]
        public async Task SelectOne()
        {
            var key = _people.First().Id;
            var person = _testHelper.SelectOne(key);
            await Assert.That(_people.First()).IsEqualTo(person);
        }


        [Test]
        public async Task CountIsExpected()
        {
            var count = _testHelper.GetCountOfPeople();
            await Assert.That(count).IsEqualTo(10);
        }

        [Test]
        public async Task CountIsExpectedAsync()
        {
            var count = await _testHelper.GetCountOfPeopleAsync();
            await Assert.That(count).IsEqualTo(10);
        }

        [Test]
        public async Task GetAllPeopleGeneric()
        {
            var result = _testHelper.GetAllPeopleGeneric();
            await Assert.That(result).IsEquivalentTo(_people, EqualityComparer<Person>.Default, CollectionOrdering.Matching);
        }

        [Test]
        public async Task GetAllPeopleWithMappingFunction()
        {
            var result = _testHelper.GetAllPeopleWithMappingFunction();
            await Assert.That(result).IsEquivalentTo(_people, EqualityComparer<Person>.Default, CollectionOrdering.Matching);
        }

        [Test]
        public async Task GetAllPeopleWithMappingFunctionAsync()
        {
            var result = await _testHelper.GetAllPeopleWithMappingFunctionAsync();
            await Assert.That(result).IsEquivalentTo(_people, EqualityComparer<Person>.Default, CollectionOrdering.Matching);
        }

        [Test]
        public async Task GetAllProducts()
        {
            var result = _testHelper.GetAllProducts();
            await Assert.That(result).IsEquivalentTo(_products, EqualityComparer<Product>.Default, CollectionOrdering.Matching);
        }

        [Test]
        public async Task GetAllAddresses()
        {
            var result = _testHelper.GetAllAddresses();
            await Assert.That(result).IsEquivalentTo(_addresses, EqualityComparer<Address>.Default, CollectionOrdering.Matching);
        }

        [Test]
        public async Task AsDataTable()
        {
            var result = _testHelper.PeopleAsDataTable();
            await Assert.That(result.Rows.OfType<DataRow>().Select(dr => (int)dr["Id"]).ToArray()).IsEquivalentTo(_people.Select(p => p.Id).ToArray(), CollectionOrdering.Matching);
            var columnName = _testHelper.GetColumnName<Person>(nameof(Person.OptionalNumber));
            await Assert.That(result.Rows.OfType<DataRow>().Select(dr => dr.Field<int?>(columnName)).ToArray()).IsEquivalentTo(_people.Select(p => p.OptionalNumber).ToArray(), CollectionOrdering.Matching);
        }

        [Test]
        public async Task MultiResultSet()
        {
            var result = _testHelper.AsMultiResultSet();
            await Assert.That(result.Item1.ToArray()).IsEquivalentTo(_people, EqualityComparer<Person>.Default, CollectionOrdering.Matching);
            await Assert.That(result.Item2.ToArray()).IsEquivalentTo(_addresses, EqualityComparer<Address>.Default, CollectionOrdering.Matching);
        }

        [Test]
        public async Task MultiResultSetAsync()
        {
            var result = await _testHelper.AsMultiResultSetAsync();
            await Assert.That(result.Item1.ToArray()).IsEquivalentTo(_people, EqualityComparer<Person>.Default, CollectionOrdering.Matching);
            await Assert.That(result.Item2.ToArray()).IsEquivalentTo(_addresses, EqualityComparer<Address>.Default, CollectionOrdering.Matching);
        }

        [Test]
        public async Task MultiResultSet_GeneratedTypes()
        {
            var (first, second) = _testHelper.ProductsAsMultiResultSet();
            await Assert.That(first.ToArray()).IsEquivalentTo(_products, EqualityComparer<Product>.Default, CollectionOrdering.Matching);
            await Assert.That(second.ToArray()).IsEquivalentTo(_products, EqualityComparer<Product>.Default, CollectionOrdering.Matching);
        }

        [Test]
        public async Task MultiResultSetAsync_GeneratedTypes()
        {
            var (first, second) = await _testHelper.ProductsAsMultiResultSetAsync();
            await Assert.That(first.ToArray()).IsEquivalentTo(_products, EqualityComparer<Product>.Default, CollectionOrdering.Matching);
            await Assert.That(second.ToArray()).IsEquivalentTo(_products, EqualityComparer<Product>.Default, CollectionOrdering.Matching);
        }

        [Test]
        public async Task GetSchemaTable()
        {
            var dt = _testHelper.GetSchemaTable();
            await Assert.That(dt).IsNotNull();
            foreach (DataColumn dc in dt.Columns)
            {
                _output.WriteLine($"{dc.ColumnName} ({dc.DataType})");
            }
        }

        [Test]
        public async Task InsertAndGet()
        {
            var person = FakeData.People.One();
            _testHelper.Insert(people: new[] { person });
            var result = _testHelper.Get(person.Id);
            await Assert.That(result).IsEqualTo(person);
        }

        [Test]
        public async Task InsertAndGetAsync()
        {
            var person = FakeData.People.One();
            await _testHelper.InsertAsync(people: new[] { person });
            var result = await _testHelper.GetAsync(person.Id);
            await Assert.That(result).IsEqualTo(person);
        }

        [Test]
        public async Task GetByIdList()
        {
            var (ids, result) = _testHelper.GetByIdList();
            await Assert.That(result.Select(p => p.Id).ToList()).IsEquivalentTo(ids, CollectionOrdering.Matching);
        }

        [Test]
        public void BulkCopy()
        {
            _testHelper.BulkInsert(FakeData.People.List(100));
        }
        [Test]
        public async Task BulkCopyAsync()
        {
            await _testHelper.BulkInsertAsync(FakeData.People.List(100));
        }

        // more items than fit in one DbBatch (Db.DefaultBatchSize), for providers that support batching
        [Test]
        public async Task InsertUpdateDelete_ManyItems()
        {
            var people = FakeData.People.List(250).ToArray();
            var before = _testHelper.GetCountOfPeople();

            _testHelper.Insert(people: people);
            await Assert.That(_testHelper.GetCountOfPeople()).IsEqualTo(before + people.Length);

            foreach (var p in people) p.Email = $"updated{p.Id}@example.com";
            _testHelper.Update(people);
            await Assert.That(_testHelper.SelectOne(people.Last().Id)!.Email).IsEqualTo(people.Last().Email);

            _testHelper.Delete(people);
            await Assert.That(_testHelper.GetCountOfPeople()).IsEqualTo(before);
        }

        [Test]
        public async Task InsertDeleteAsync_ManyItems()
        {
            var people = FakeData.People.List(250).ToArray();
            var before = await _testHelper.GetCountOfPeopleAsync();

            await _testHelper.InsertAsync(people: people);
            await Assert.That(await _testHelper.GetCountOfPeopleAsync()).IsEqualTo(before + people.Length);

            await _testHelper.DeleteAsync(people);
            await Assert.That(await _testHelper.GetCountOfPeopleAsync()).IsEqualTo(before);
        }
    }

    namespace Database
    {
        [Property("Database", "SQLSERVER")]
        [InheritsTests]
        [ClassDataSource<DatabaseFixture<SqlServerDb>>(Shared = SharedType.PerClass)]
        public class SqlServer(DatabaseFixture<SqlServerDb> fixture) : DatabaseTest<SqlServerDb>(fixture)
        {

        }
        [Property("Database", "ORACLE")]
        [InheritsTests]
        [ClassDataSource<DatabaseFixture<OracleDb>>(Shared = SharedType.PerClass)]
        public class Oracle(DatabaseFixture<OracleDb> fixture) : DatabaseTest<OracleDb>(fixture)
        {
        }
        [Property("Database", "SQLITE")]
        [InheritsTests]
        [ClassDataSource<DatabaseFixture<SqLiteDb>>(Shared = SharedType.PerClass)]
        public class SqLite(DatabaseFixture<SqLiteDb> fixture) : DatabaseTest<SqLiteDb>(fixture)
        {
        }
        [Property("Database", "MSSQLITE")]
        [InheritsTests]
        [ClassDataSource<DatabaseFixture<SqLiteDb>>(Shared = SharedType.PerClass)]
        public class MSSqLite(DatabaseFixture<SqLiteDb> fixture) : DatabaseTest<SqLiteDb>(fixture)
        {
        }
        [Property("Database", "MYSQL")]
        [InheritsTests]
        [ClassDataSource<DatabaseFixture<MySqlDb>>(Shared = SharedType.PerClass)]
        public class MySql(DatabaseFixture<MySqlDb> fixture) : DatabaseTest<MySqlDb>(fixture)
        {
        }
        [Property("Database", "POSTGRES")]
        [InheritsTests]
        [ClassDataSource<DatabaseFixture<PostgreSqlDb>>(Shared = SharedType.PerClass)]
        public class Postgres(DatabaseFixture<PostgreSqlDb> fixture) : DatabaseTest<PostgreSqlDb>(fixture)
        {
            private readonly DatabaseFixture<PostgreSqlDb> _fixture = fixture;

            [Test]
            public async Task Db_FromNpgsqlDataSource_UsesPostgresConventionAndExecutesQueries()
            {
                await using var dataSource = Npgsql.NpgsqlDataSource.Create(Net.Code.ADONet.Tests.Integration.Configuration.ConnectionStrings[_fixture.Target.Name]);
                await using var db = new Db(dataSource);

                await Assert.That(db.MappingConvention).IsEqualTo(DbConfig.PostGreSQL.MappingConvention);

                await db.ConnectAsync(System.Threading.CancellationToken.None);
                var result = await db.Sql("SELECT @a + @b").WithParameters(new { a = 1, b = 2 }).AsScalarAsync<int>(System.Threading.CancellationToken.None);
                await Assert.That(result).IsEqualTo(3);
            }
        }
        //[Property("Database", "DB2")]
        //[InheritsTests]
        //[ClassDataSource<DatabaseFixture<DB2Db>>(Shared = SharedType.PerClass)]
        //public class DB2(DatabaseFixture<DB2Db> fixture) : DatabaseTest<DB2Db>(fixture);
    }
}

