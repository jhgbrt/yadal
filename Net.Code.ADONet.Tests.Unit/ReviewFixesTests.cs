#nullable enable

using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;

namespace Net.Code.ADONet.Tests.Unit;

public class NullInNonNullableValueTypeTests
{
    public class PersonClass
    {
        public int Id { get; set; }
        public int Age { get; set; }
    }

    public record PersonRecord(int Id, int Age);

    public record PersonRecordNullable(int Id, int? Age);

    private static Db CreateDb()
    {
        var db = new Db("Data Source=:memory:", SqliteFactory.Instance);
        db.Execute("CREATE TABLE Person (Id INTEGER, Age INTEGER); INSERT INTO Person VALUES (1, NULL)");
        return db;
    }

    [Test]
    public async Task Class_Throws_NamingTheColumn()
    {
        using var db = CreateDb();
        var e = (await Assert.That(() => db.Sql("SELECT Id, Age FROM Person").AsEnumerableByReflection<PersonClass>().ToList()).ThrowsExactly<NullReferenceException>())!;
        await Assert.That(e.Message).Contains("'Age'");
    }

    [Test]
    public async Task Record_Throws_NamingTheColumn_LikeTheClass()
    {
        using var db = CreateDb();
        var e = (await Assert.That(() => db.Sql("SELECT Id, Age FROM Person").AsEnumerableByReflection<PersonRecord>().ToList()).ThrowsExactly<NullReferenceException>())!;
        await Assert.That(e.Message).Contains("'Age'");
    }

    [Test]
    public async Task Record_WithNullableParameter_GetsNull()
    {
        using var db = CreateDb();
        await Assert.That(db.Sql("SELECT Id, Age FROM Person").AsEnumerableByReflection<PersonRecordNullable>().Single().Age).IsNull();
    }

    [Test]
    public async Task Record_MissingColumn_ThrowsWithTheColumnName()
    {
        using var db = CreateDb();
        var e = (await Assert.That(() => db.Sql("SELECT Id FROM Person").AsEnumerableByReflection<PersonRecord>().ToList()).ThrowsExactly<MappingException>())!;
        await Assert.That(e.Message).Contains("'Age'");
    }
}

public class AcronymNamingTests
{
    public class Order
    {
        public int OrderID { get; set; }
        public string? XMLData { get; set; }
    }

    public record OrderRecord(int OrderID, string? XMLData);

    private static readonly DbConfig UpperCase = new(
        _ => { },
        new MappingConvention(StringExtensions.ToUpperWithUnderscores, StringExtensions.ToPascalCase, '@'));

    private static (SqliteConnection, Db) Create(string columns)
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        var db = new Db(connection, UpperCase);
        db.Execute($"CREATE TABLE ORDERS ({columns}); INSERT INTO ORDERS VALUES (7, '<x/>')");
        return (connection, db);
    }

    [Test]
    public async Task RunOfCapitals_IsOneWord()
    {
        var (connection, db) = Create("ORDER_ID INTEGER, XML_DATA TEXT");
        using (connection)
        {
            var order = db.Sql("SELECT * FROM ORDERS").AsEnumerableByReflection<Order>().Single();
            await Assert.That((order.OrderID, order.XMLData)).IsEqualTo((7, "<x/>"));
            var record = db.Sql("SELECT * FROM ORDERS").AsEnumerableByReflection<OrderRecord>().Single();
            await Assert.That(record).IsEqualTo(new OrderRecord(7, "<x/>"));
        }
    }

    [Test]
    public async Task ColumnsNamedTheOldWay_AreFoundThroughFromDb()
    {
        // before 7.2, OrderID mapped to ORDER_I_D; FromDb (ToPascalCase) still matches such columns
        var (connection, db) = Create("ORDER_I_D INTEGER, X_M_L_DATA TEXT");
        using (connection)
        {
            var order = db.Sql("SELECT * FROM ORDERS").AsEnumerableByReflection<Order>().Single();
            await Assert.That((order.OrderID, order.XMLData)).IsEqualTo((7, "<x/>"));
            var record = db.Sql("SELECT * FROM ORDERS").AsEnumerableByReflection<OrderRecord>().Single();
            await Assert.That(record).IsEqualTo(new OrderRecord(7, "<x/>"));
        }
    }
}

public class CrudInTransactionTests
{
    public class Item
    {
        public int Id { get; set; }
        public string? Name { get; set; }
    }

    [Test]
    public async Task InsertUpdateDelete_AttachTheTransaction()
    {
        var connection = new FakeConnection();
        var db = new Db(connection, DbConfig.Default);
        db.Connect();
        using var transaction = connection.BeginTransaction();
        Item[] items = [new() { Id = 1, Name = "a" }, new() { Id = 2, Name = "b" }];

        db.Insert(items, transaction);
        db.Update(items, transaction);
        db.Delete(items, transaction);

        await Assert.That(connection.Commands.Count).IsEqualTo(3);
        foreach (var c in connection.Commands)
        {
            await Assert.That(c.Transaction).IsSameReferenceAs(transaction);
        }
    }

    [Test]
    public async Task InsertUpdateDeleteAsync_AttachTheTransaction()
    {
        var connection = new FakeConnection();
        var db = new Db(connection, DbConfig.Default);
        db.Connect();
        using var transaction = connection.BeginTransaction();
        Item[] items = [new() { Id = 1, Name = "a" }];

        await db.InsertAsync(items, transaction, CancellationToken.None);
        await db.UpdateAsync(items, transaction, CancellationToken.None);
        await db.DeleteAsync(items, transaction, CancellationToken.None);

        await Assert.That(connection.Commands.Count).IsEqualTo(3);
        foreach (var c in connection.Commands)
        {
            await Assert.That(c.Transaction).IsSameReferenceAs(transaction);
        }
    }

    [Test]
    public async Task WithoutTransaction_NoneIsAttached()
    {
        var connection = new FakeConnection();
        var db = new Db(connection, DbConfig.Default);
        db.Insert([new Item { Id = 1 }]);
        await Assert.That((await Assert.That(connection.Commands).HasSingleItem()).Transaction).IsNull();
    }

    [Test]
    public async Task Reads_RunInTheTransaction()
    {
        using var db = new Db("Data Source=:memory:", SqliteFactory.Instance);
        db.Execute("CREATE TABLE Item (Id INTEGER PRIMARY KEY, Name TEXT)");
        db.Connect();
        using var transaction = db.Connection.BeginTransaction();
        db.Insert([new Item { Id = 1, Name = "a" }], transaction);

        await Assert.That(db.Count<Item>(transaction)).IsEqualTo(1);
        await Assert.That(db.SelectOne<Item>(1, transaction)?.Name).IsEqualTo("a");
        await Assert.That(db.SelectAll<Item>(transaction)).HasSingleItem();

        transaction.Rollback();
        await Assert.That(db.Count<Item>()).IsEqualTo(0);
    }

    [Test]
    public async Task AsyncReads_RunInTheTransaction()
    {
        await using var db = new Db("Data Source=:memory:", SqliteFactory.Instance);
        await db.Sql("CREATE TABLE Item (Id INTEGER PRIMARY KEY, Name TEXT)").AsNonQueryAsync();
        await db.ConnectAsync();
        await using var transaction = await db.Connection.BeginTransactionAsync();
        await db.InsertAsync([new Item { Id = 1, Name = "a" }], transaction, CancellationToken.None);

        await Assert.That(await db.CountAsync<Item>(transaction, CancellationToken.None)).IsEqualTo(1);
        await Assert.That((await db.SelectOneAsync<Item>(1, transaction, CancellationToken.None))?.Name).IsEqualTo("a");
        await Assert.That(await db.SelectAllAsync<Item>(transaction, CancellationToken.None).ToListAsync()).HasSingleItem();
    }
}

public class ConventionCacheTests
{
    public class Thing
    {
        public int Id { get; set; }
    }

    [Test]
    public async Task ConventionsWithCapturingLambdas_DoNotGrowTheCachesWithoutLimit()
    {
        for (var i = 0; i < 200; i++)
        {
            var prefix = "t" + i; // captured: every convention has new delegates, so it is a new cache key
            var convention = new MappingConvention(name => prefix + name, name => name, '@');
            QueryFactory<Thing>.Get(convention);
            FastReflection<Thing>.Instance.GetSettersForType(convention);
        }

        await Assert.That(QueryFactory<Thing>.CacheCount).IsBetween(1, BoundedCache.MaxEntries);
        await Assert.That(FastReflection<Thing>.Instance.SetterCacheCount).IsBetween(1, BoundedCache.MaxEntries);
    }
}

public class ParameterLoggingTests
{
    private sealed class ListLogger : Microsoft.Extensions.Logging.ILogger
    {
        public System.Collections.Generic.List<string> Messages { get; } = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(Microsoft.Extensions.Logging.LogLevel logLevel) => true;
        public void Log<TState>(Microsoft.Extensions.Logging.LogLevel logLevel, Microsoft.Extensions.Logging.EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            => Messages.Add(formatter(state, exception));
    }

    [Test]
    [Arguments(false, "{ @secret: ? }")]
    [Arguments(true, "{ @secret: \"hunter2\" }")]
    public async Task ParameterValues_AreLoggedOnlyWhenAskedFor(bool logValues, string expected)
    {
        var logger = new ListLogger();
        await using var db = new Db("Data Source=:memory:", SqliteFactory.Instance, logger) { LogParameterValues = logValues };

        db.Sql("SELECT @secret").WithParameter("@secret", "hunter2").AsScalar<string>();
        await db.Sql("SELECT @secret").WithParameter("@secret", "hunter2").AsScalarAsync<string>();

        await Assert.That(logger.Messages.Count(m => m == $"Parameters: {expected}")).IsEqualTo(2);
        await Assert.That(logger.Messages.Any(m => m.Contains("hunter2"))).IsEqualTo(logValues);
    }
}
