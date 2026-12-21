#nullable enable

using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;

namespace Net.Code.ADONet.Tests.Unit;

[MapFromDataRecord]
public partial record GeneratedItem(int Id, string Name);

[MapFromDataRecord]
public partial class GeneratedNumber
{
    public int Value { get; set; }
}

/// <summary>
/// Reading with generated mappers (IMapFromDataRecord&lt;T&gt;) and with mapping functions, on SQLite.
/// </summary>
public class GeneratedMapperReadTests
{
    private static Db CreateDb()
    {
        var db = new Db("Data Source=:memory:", SqliteFactory.Instance);
        db.Execute("""
            CREATE TABLE Item (Id INTEGER, Name TEXT);
            INSERT INTO Item VALUES (1, 'one'), (2, 'two');
            CREATE TABLE Number (Value INTEGER);
            INSERT INTO Number VALUES (10), (20), (30);
            """);
        return db;
    }

    const string Items = "SELECT Id, Name FROM Item ORDER BY Id";
    const string Numbers = "SELECT Value FROM Number ORDER BY Value";
    static string Multi(int count) => string.Join(";", Enumerable.Range(0, count).Select(i => i % 2 == 0 ? Items : Numbers));

    static readonly GeneratedItem[] ExpectedItems = [new(1, "one"), new(2, "two")];
    static readonly int[] ExpectedNumbers = [10, 20, 30];

    static async Task AssertItems(IEnumerable<GeneratedItem> items) => await Assert.That(items).IsEquivalentTo(ExpectedItems, CollectionOrdering.Matching);
    static async Task AssertNumbers(IEnumerable<GeneratedNumber> numbers) => await Assert.That(numbers.Select(n => n.Value)).IsEquivalentTo(ExpectedNumbers, CollectionOrdering.Matching);
    static async Task AssertNumbers(IEnumerable<int> numbers) => await Assert.That(numbers).IsEquivalentTo(ExpectedNumbers, CollectionOrdering.Matching);

    static int ToInt(IDataRecord r) => r.GetInt32(0);

    [Test]
    public async Task AsEnumerable_GeneratedType_MapsEachRow()
    {
        using var db = CreateDb();
        await AssertItems(db.Sql(Items).AsEnumerable<GeneratedItem>().ToList());
    }

    [Test]
    public async Task AsEnumerableAsync_GeneratedType_MapsEachRow()
    {
        using var db = CreateDb();
        var items = new List<GeneratedItem>();
        await foreach (var item in db.Sql(Items).AsEnumerableAsync<GeneratedItem>()) items.Add(item);
        await AssertItems(items);
    }

    [Test]
    public async Task Single_GeneratedType_ReturnsTheRow()
    {
        using var db = CreateDb();
        await Assert.That(db.Sql("SELECT Id, Name FROM Item WHERE Id = 2").Single<GeneratedItem>()).IsEqualTo(new GeneratedItem(2, "two"));
        await Assert.That(await db.Sql("SELECT Id, Name FROM Item WHERE Id = 2").SingleAsync<GeneratedItem>()).IsEqualTo(new GeneratedItem(2, "two"));
        await Assert.That(() => db.Sql(Items).Single<GeneratedItem>()).ThrowsExactly<InvalidOperationException>();
        await Assert.That(async () => await db.Sql(Items).SingleAsync<GeneratedItem>()).ThrowsExactly<InvalidOperationException>();
    }

    [Test]
    public async Task AsEnumerable_MappingFunction_TypeFromAnotherAssembly()
    {
        using var db = CreateDb();
        var result = db.Sql(Items).AsEnumerable(r => new KeyValuePair<int, string>(r.GetInt32(0), r.GetString(1))).ToList();
        await Assert.That(result).IsEquivalentTo(new KeyValuePair<int, string>[] { new(1, "one"), new(2, "two") }, CollectionOrdering.Matching);
    }

    [Test]
    public async Task AsMultiResultSet_GeneratedTypes()
    {
        using var db = CreateDb();
        var (a, b) = db.Sql(Multi(2)).AsMultiResultSet<GeneratedItem, GeneratedNumber>();
        await AssertItems(a); await AssertNumbers(b);
        var (c, d, e) = db.Sql(Multi(3)).AsMultiResultSet<GeneratedItem, GeneratedNumber, GeneratedItem>();
        await AssertItems(c); await AssertNumbers(d); await AssertItems(e);
        var (f, g, h, i) = db.Sql(Multi(4)).AsMultiResultSet<GeneratedItem, GeneratedNumber, GeneratedItem, GeneratedNumber>();
        await AssertItems(f); await AssertNumbers(g); await AssertItems(h); await AssertNumbers(i);
        var (j, k, l, m, n) = db.Sql(Multi(5)).AsMultiResultSet<GeneratedItem, GeneratedNumber, GeneratedItem, GeneratedNumber, GeneratedItem>();
        await AssertItems(j); await AssertNumbers(k); await AssertItems(l); await AssertNumbers(m); await AssertItems(n);
    }

    [Test]
    public async Task AsMultiResultSetAsync_GeneratedTypes()
    {
        using var db = CreateDb();
        var (a, b) = await db.Sql(Multi(2)).AsMultiResultSetAsync<GeneratedItem, GeneratedNumber>();
        await AssertItems(a); await AssertNumbers(b);
        var (c, d, e) = await db.Sql(Multi(3)).AsMultiResultSetAsync<GeneratedItem, GeneratedNumber, GeneratedItem>();
        await AssertItems(c); await AssertNumbers(d); await AssertItems(e);
        var (f, g, h, i) = await db.Sql(Multi(4)).AsMultiResultSetAsync<GeneratedItem, GeneratedNumber, GeneratedItem, GeneratedNumber>();
        await AssertItems(f); await AssertNumbers(g); await AssertItems(h); await AssertNumbers(i);
        var (j, k, l, m, n) = await db.Sql(Multi(5)).AsMultiResultSetAsync<GeneratedItem, GeneratedNumber, GeneratedItem, GeneratedNumber, GeneratedItem>();
        await AssertItems(j); await AssertNumbers(k); await AssertItems(l); await AssertNumbers(m); await AssertItems(n);
    }

    [Test]
    public async Task AsMultiResultSet_MappingFunctions()
    {
        using var db = CreateDb();
        var (a, b) = db.Sql(Multi(2)).AsMultiResultSet(GeneratedItemMapper.ToGeneratedItem, ToInt);
        await AssertItems(a); await AssertNumbers(b);
        var (c, d, e) = db.Sql(Multi(3)).AsMultiResultSet(GeneratedItemMapper.ToGeneratedItem, ToInt, GeneratedItemMapper.ToGeneratedItem);
        await AssertItems(c); await AssertNumbers(d); await AssertItems(e);
        var (f, g, h, i) = db.Sql(Multi(4)).AsMultiResultSet(GeneratedItemMapper.ToGeneratedItem, ToInt, GeneratedItemMapper.ToGeneratedItem, ToInt);
        await AssertItems(f); await AssertNumbers(g); await AssertItems(h); await AssertNumbers(i);
        var (j, k, l, m, n) = db.Sql(Multi(5)).AsMultiResultSet(GeneratedItemMapper.ToGeneratedItem, ToInt, GeneratedItemMapper.ToGeneratedItem, ToInt, GeneratedItemMapper.ToGeneratedItem);
        await AssertItems(j); await AssertNumbers(k); await AssertItems(l); await AssertNumbers(m); await AssertItems(n);
    }

    [Test]
    public async Task AsMultiResultSetAsync_MappingFunctions()
    {
        using var db = CreateDb();
        var (a, b) = await db.Sql(Multi(2)).AsMultiResultSetAsync(GeneratedItemMapper.ToGeneratedItem, ToInt);
        await AssertItems(a); await AssertNumbers(b);
        var (c, d, e) = await db.Sql(Multi(3)).AsMultiResultSetAsync(GeneratedItemMapper.ToGeneratedItem, ToInt, GeneratedItemMapper.ToGeneratedItem);
        await AssertItems(c); await AssertNumbers(d); await AssertItems(e);
        var (f, g, h, i) = await db.Sql(Multi(4)).AsMultiResultSetAsync(GeneratedItemMapper.ToGeneratedItem, ToInt, GeneratedItemMapper.ToGeneratedItem, ToInt);
        await AssertItems(f); await AssertNumbers(g); await AssertItems(h); await AssertNumbers(i);
        var (j, k, l, m, n) = await db.Sql(Multi(5)).AsMultiResultSetAsync(GeneratedItemMapper.ToGeneratedItem, ToInt, GeneratedItemMapper.ToGeneratedItem, ToInt, GeneratedItemMapper.ToGeneratedItem);
        await AssertItems(j); await AssertNumbers(k); await AssertItems(l); await AssertNumbers(m); await AssertItems(n);
    }

    [Test]
    public async Task AsyncMethods_WithoutToken_Run()
    {
        using var db = CreateDb();
        await Assert.That(await db.Sql("INSERT INTO Number VALUES (40)").AsNonQueryAsync()).IsEqualTo(1);
        await Assert.That(await db.Sql("SELECT COUNT(*) FROM Number").AsScalarAsync()).IsEqualTo(4L);
        await Assert.That(await db.Sql("SELECT COUNT(*) FROM Number").AsScalarAsync<int>()).IsEqualTo(4);
    }

    [Test]
    public async Task AsyncMethods_WithCancelledToken_Throw()
    {
        using var db = CreateDb();
        var cancelled = new CancellationToken(true);
        await Assert.That(() => db.Sql("SELECT COUNT(*) FROM Number").AsScalarAsync<int>(cancelled)).Throws<OperationCanceledException>();
        await Assert.That(() => db.Sql(Multi(2)).AsMultiResultSetAsync<GeneratedItem, GeneratedNumber>(cancelled)).Throws<OperationCanceledException>();
        await Assert.That(async () => await db.Sql(Items).SingleAsync<GeneratedItem>(cancelled)).Throws<OperationCanceledException>();
    }
}
