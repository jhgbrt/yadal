#nullable enable

using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using Xunit;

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

    static void AssertItems(IEnumerable<GeneratedItem> items) => Assert.Equal(ExpectedItems, items);
    static void AssertNumbers(IEnumerable<GeneratedNumber> numbers) => Assert.Equal(ExpectedNumbers, numbers.Select(n => n.Value));
    static void AssertNumbers(IEnumerable<int> numbers) => Assert.Equal(ExpectedNumbers, numbers);

    static int ToInt(IDataRecord r) => r.GetInt32(0);

    [Fact]
    public void AsEnumerable_GeneratedType_MapsEachRow()
    {
        using var db = CreateDb();
        AssertItems(db.Sql(Items).AsEnumerable<GeneratedItem>().ToList());
    }

    [Fact]
    public async Task AsEnumerableAsync_GeneratedType_MapsEachRow()
    {
        using var db = CreateDb();
        var items = new List<GeneratedItem>();
        await foreach (var item in db.Sql(Items).AsEnumerableAsync<GeneratedItem>()) items.Add(item);
        AssertItems(items);
    }

    [Fact]
    public async Task Single_GeneratedType_ReturnsTheRow()
    {
        using var db = CreateDb();
        Assert.Equal(new GeneratedItem(2, "two"), db.Sql("SELECT Id, Name FROM Item WHERE Id = 2").Single<GeneratedItem>());
        Assert.Equal(new GeneratedItem(2, "two"), await db.Sql("SELECT Id, Name FROM Item WHERE Id = 2").SingleAsync<GeneratedItem>());
        Assert.Throws<InvalidOperationException>(() => db.Sql(Items).Single<GeneratedItem>());
        await Assert.ThrowsAsync<InvalidOperationException>(async () => await db.Sql(Items).SingleAsync<GeneratedItem>());
    }

    [Fact]
    public void AsEnumerable_MappingFunction_TypeFromAnotherAssembly()
    {
        using var db = CreateDb();
        var result = db.Sql(Items).AsEnumerable(r => new KeyValuePair<int, string>(r.GetInt32(0), r.GetString(1))).ToList();
        Assert.Equal([new(1, "one"), new(2, "two")], result);
    }

    [Fact]
    public void AsMultiResultSet_GeneratedTypes()
    {
        using var db = CreateDb();
        var (a, b) = db.Sql(Multi(2)).AsMultiResultSet<GeneratedItem, GeneratedNumber>();
        AssertItems(a); AssertNumbers(b);
        var (c, d, e) = db.Sql(Multi(3)).AsMultiResultSet<GeneratedItem, GeneratedNumber, GeneratedItem>();
        AssertItems(c); AssertNumbers(d); AssertItems(e);
        var (f, g, h, i) = db.Sql(Multi(4)).AsMultiResultSet<GeneratedItem, GeneratedNumber, GeneratedItem, GeneratedNumber>();
        AssertItems(f); AssertNumbers(g); AssertItems(h); AssertNumbers(i);
        var (j, k, l, m, n) = db.Sql(Multi(5)).AsMultiResultSet<GeneratedItem, GeneratedNumber, GeneratedItem, GeneratedNumber, GeneratedItem>();
        AssertItems(j); AssertNumbers(k); AssertItems(l); AssertNumbers(m); AssertItems(n);
    }

    [Fact]
    public async Task AsMultiResultSetAsync_GeneratedTypes()
    {
        using var db = CreateDb();
        var (a, b) = await db.Sql(Multi(2)).AsMultiResultSetAsync<GeneratedItem, GeneratedNumber>();
        AssertItems(a); AssertNumbers(b);
        var (c, d, e) = await db.Sql(Multi(3)).AsMultiResultSetAsync<GeneratedItem, GeneratedNumber, GeneratedItem>();
        AssertItems(c); AssertNumbers(d); AssertItems(e);
        var (f, g, h, i) = await db.Sql(Multi(4)).AsMultiResultSetAsync<GeneratedItem, GeneratedNumber, GeneratedItem, GeneratedNumber>();
        AssertItems(f); AssertNumbers(g); AssertItems(h); AssertNumbers(i);
        var (j, k, l, m, n) = await db.Sql(Multi(5)).AsMultiResultSetAsync<GeneratedItem, GeneratedNumber, GeneratedItem, GeneratedNumber, GeneratedItem>();
        AssertItems(j); AssertNumbers(k); AssertItems(l); AssertNumbers(m); AssertItems(n);
    }

    [Fact]
    public void AsMultiResultSet_MappingFunctions()
    {
        using var db = CreateDb();
        var (a, b) = db.Sql(Multi(2)).AsMultiResultSet(GeneratedItemMapper.ToGeneratedItem, ToInt);
        AssertItems(a); AssertNumbers(b);
        var (c, d, e) = db.Sql(Multi(3)).AsMultiResultSet(GeneratedItemMapper.ToGeneratedItem, ToInt, GeneratedItemMapper.ToGeneratedItem);
        AssertItems(c); AssertNumbers(d); AssertItems(e);
        var (f, g, h, i) = db.Sql(Multi(4)).AsMultiResultSet(GeneratedItemMapper.ToGeneratedItem, ToInt, GeneratedItemMapper.ToGeneratedItem, ToInt);
        AssertItems(f); AssertNumbers(g); AssertItems(h); AssertNumbers(i);
        var (j, k, l, m, n) = db.Sql(Multi(5)).AsMultiResultSet(GeneratedItemMapper.ToGeneratedItem, ToInt, GeneratedItemMapper.ToGeneratedItem, ToInt, GeneratedItemMapper.ToGeneratedItem);
        AssertItems(j); AssertNumbers(k); AssertItems(l); AssertNumbers(m); AssertItems(n);
    }

    [Fact]
    public async Task AsMultiResultSetAsync_MappingFunctions()
    {
        using var db = CreateDb();
        var (a, b) = await db.Sql(Multi(2)).AsMultiResultSetAsync(GeneratedItemMapper.ToGeneratedItem, ToInt);
        AssertItems(a); AssertNumbers(b);
        var (c, d, e) = await db.Sql(Multi(3)).AsMultiResultSetAsync(GeneratedItemMapper.ToGeneratedItem, ToInt, GeneratedItemMapper.ToGeneratedItem);
        AssertItems(c); AssertNumbers(d); AssertItems(e);
        var (f, g, h, i) = await db.Sql(Multi(4)).AsMultiResultSetAsync(GeneratedItemMapper.ToGeneratedItem, ToInt, GeneratedItemMapper.ToGeneratedItem, ToInt);
        AssertItems(f); AssertNumbers(g); AssertItems(h); AssertNumbers(i);
        var (j, k, l, m, n) = await db.Sql(Multi(5)).AsMultiResultSetAsync(GeneratedItemMapper.ToGeneratedItem, ToInt, GeneratedItemMapper.ToGeneratedItem, ToInt, GeneratedItemMapper.ToGeneratedItem);
        AssertItems(j); AssertNumbers(k); AssertItems(l); AssertNumbers(m); AssertItems(n);
    }

    [Fact]
    public async Task AsyncMethods_WithoutToken_Run()
    {
        using var db = CreateDb();
        Assert.Equal(1, await db.Sql("INSERT INTO Number VALUES (40)").AsNonQueryAsync());
        Assert.Equal(4L, await db.Sql("SELECT COUNT(*) FROM Number").AsScalarAsync());
        Assert.Equal(4, await db.Sql("SELECT COUNT(*) FROM Number").AsScalarAsync<int>());
    }

    [Fact]
    public async Task AsyncMethods_WithCancelledToken_Throw()
    {
        using var db = CreateDb();
        var cancelled = new CancellationToken(true);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => db.Sql("SELECT COUNT(*) FROM Number").AsScalarAsync<int>(cancelled));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => db.Sql(Multi(2)).AsMultiResultSetAsync<GeneratedItem, GeneratedNumber>(cancelled));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await db.Sql(Items).SingleAsync<GeneratedItem>(cancelled));
    }
}
