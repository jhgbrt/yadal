#nullable enable

using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using Xunit;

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

    [Fact]
    public void Class_Throws_NamingTheColumn()
    {
        using var db = CreateDb();
        var e = Assert.Throws<NullReferenceException>(() => db.Sql("SELECT Id, Age FROM Person").AsEnumerableByReflection<PersonClass>().ToList());
        Assert.Contains("'Age'", e.Message);
    }

    [Fact]
    public void Record_Throws_NamingTheColumn_LikeTheClass()
    {
        using var db = CreateDb();
        var e = Assert.Throws<NullReferenceException>(() => db.Sql("SELECT Id, Age FROM Person").AsEnumerableByReflection<PersonRecord>().ToList());
        Assert.Contains("'Age'", e.Message);
    }

    [Fact]
    public void Record_WithNullableParameter_GetsNull()
    {
        using var db = CreateDb();
        Assert.Null(db.Sql("SELECT Id, Age FROM Person").AsEnumerableByReflection<PersonRecordNullable>().Single().Age);
    }

    [Fact]
    public void Record_MissingColumn_ThrowsWithTheColumnName()
    {
        using var db = CreateDb();
        var e = Assert.Throws<InvalidOperationException>(() => db.Sql("SELECT Id FROM Person").AsEnumerableByReflection<PersonRecord>().ToList());
        Assert.Contains("'Age'", e.Message);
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

    [Fact]
    public void RunOfCapitals_IsOneWord()
    {
        var (connection, db) = Create("ORDER_ID INTEGER, XML_DATA TEXT");
        using (connection)
        {
            var order = db.Sql("SELECT * FROM ORDERS").AsEnumerableByReflection<Order>().Single();
            Assert.Equal((7, "<x/>"), (order.OrderID, order.XMLData));
            var record = db.Sql("SELECT * FROM ORDERS").AsEnumerableByReflection<OrderRecord>().Single();
            Assert.Equal(new OrderRecord(7, "<x/>"), record);
        }
    }

    [Fact]
    public void ColumnsNamedTheOldWay_AreFoundThroughFromDb()
    {
        // before 7.2, OrderID mapped to ORDER_I_D; FromDb (ToPascalCase) still matches such columns
        var (connection, db) = Create("ORDER_I_D INTEGER, X_M_L_DATA TEXT");
        using (connection)
        {
            var order = db.Sql("SELECT * FROM ORDERS").AsEnumerableByReflection<Order>().Single();
            Assert.Equal((7, "<x/>"), (order.OrderID, order.XMLData));
            var record = db.Sql("SELECT * FROM ORDERS").AsEnumerableByReflection<OrderRecord>().Single();
            Assert.Equal(new OrderRecord(7, "<x/>"), record);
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

    [Fact]
    public void InsertUpdateDelete_AttachTheTransaction()
    {
        var connection = new FakeConnection();
        var db = new Db(connection, DbConfig.Default);
        db.Connect();
        using var transaction = connection.BeginTransaction();
        Item[] items = [new() { Id = 1, Name = "a" }, new() { Id = 2, Name = "b" }];

        db.Insert(items, transaction);
        db.Update(items, transaction);
        db.Delete(items, transaction);

        Assert.Equal(3, connection.Commands.Count);
        Assert.All(connection.Commands, c => Assert.Same(transaction, c.Transaction));
    }

    [Fact]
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

        Assert.Equal(3, connection.Commands.Count);
        Assert.All(connection.Commands, c => Assert.Same(transaction, c.Transaction));
    }

    [Fact]
    public void WithoutTransaction_NoneIsAttached()
    {
        var connection = new FakeConnection();
        var db = new Db(connection, DbConfig.Default);
        db.Insert([new Item { Id = 1 }]);
        Assert.Null(Assert.Single(connection.Commands).Transaction);
    }

    [Fact]
    public void Reads_RunInTheTransaction()
    {
        using var db = new Db("Data Source=:memory:", SqliteFactory.Instance);
        db.Execute("CREATE TABLE Item (Id INTEGER PRIMARY KEY, Name TEXT)");
        db.Connect();
        using var transaction = db.Connection.BeginTransaction();
        db.Insert([new Item { Id = 1, Name = "a" }], transaction);

        Assert.Equal(1, db.Count<Item>(transaction));
        Assert.Equal("a", db.SelectOne<Item>(1, transaction)?.Name);
        Assert.Single(db.SelectAll<Item>(transaction));

        transaction.Rollback();
        Assert.Equal(0, db.Count<Item>());
    }

    [Fact]
    public async Task AsyncReads_RunInTheTransaction()
    {
        await using var db = new Db("Data Source=:memory:", SqliteFactory.Instance);
        await db.Sql("CREATE TABLE Item (Id INTEGER PRIMARY KEY, Name TEXT)").AsNonQueryAsync();
        await db.ConnectAsync();
        await using var transaction = await db.Connection.BeginTransactionAsync();
        await db.InsertAsync([new Item { Id = 1, Name = "a" }], transaction, CancellationToken.None);

        Assert.Equal(1, await db.CountAsync<Item>(transaction, CancellationToken.None));
        Assert.Equal("a", (await db.SelectOneAsync<Item>(1, transaction, CancellationToken.None))?.Name);
        Assert.Single(await db.SelectAllAsync<Item>(transaction, CancellationToken.None).ToListAsync());
    }
}

public class ConventionCacheTests
{
    public class Thing
    {
        public int Id { get; set; }
    }

    [Fact]
    public void ConventionsWithCapturingLambdas_DoNotGrowTheCachesWithoutLimit()
    {
        for (var i = 0; i < 200; i++)
        {
            var prefix = "t" + i; // captured: every convention has new delegates, so it is a new cache key
            var convention = new MappingConvention(name => prefix + name, name => name, '@');
            QueryFactory<Thing>.Get(convention);
            FastReflection<Thing>.Instance.GetSettersForType(convention);
        }

        Assert.InRange(QueryFactory<Thing>.CacheCount, 1, BoundedCache.MaxEntries);
        Assert.InRange(FastReflection<Thing>.Instance.SetterCacheCount, 1, BoundedCache.MaxEntries);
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

    [Theory]
    [InlineData(false, "{ @secret: ? }")]
    [InlineData(true, "{ @secret: \"hunter2\" }")]
    public async Task ParameterValues_AreLoggedOnlyWhenAskedFor(bool logValues, string expected)
    {
        var logger = new ListLogger();
        await using var db = new Db("Data Source=:memory:", SqliteFactory.Instance, logger) { LogParameterValues = logValues };

        db.Sql("SELECT @secret").WithParameter("@secret", "hunter2").AsScalar<string>();
        await db.Sql("SELECT @secret").WithParameter("@secret", "hunter2").AsScalarAsync<string>();

        Assert.Equal(2, logger.Messages.Count(m => m == $"Parameters: {expected}"));
        Assert.Equal(logValues, logger.Messages.Any(m => m.Contains("hunter2")));
    }
}
