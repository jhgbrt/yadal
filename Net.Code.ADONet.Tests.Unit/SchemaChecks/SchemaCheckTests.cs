#nullable enable

using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using NSubstitute;
using Xunit;

namespace Net.Code.ADONet.Tests.Unit.SchemaChecks;

[MapFromDataRecord]
public partial record Product(int Id, string Name);

[MapFromDataRecord]
public partial class Priced
{
    public int Id { get; set; }
    public decimal Price { get; set; }
    public string? Name { get; set; }
    public int Quantity { get; set; }
}

[MapFromDataRecord(ColumnNamingConvention = NamingConvention.UPPERCASE)]
public partial record OrderLine(int OrderId, int LineNo);

/// <summary>
/// The result's columns are checked against T.Columns before the first row: with SQLite for the names, and with a
/// DataTableReader for typed columns.
/// </summary>
public class SchemaCheckTests
{
    static Db Sqlite()
    {
        var db = new Db("Data Source=:memory:", SqliteFactory.Instance);
        db.Execute("""
            CREATE TABLE Product (Id INTEGER, Name TEXT, CreatedAt TEXT);
            INSERT INTO Product VALUES (1, 'one', '2026-01-01'), (2, 'two', '2026-01-02');
            """);
        return db;
    }

    sealed class TableCommand(params DataTable[] tables) : FakeCommand(new FakeConnection())
    {
        protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior) => new DataTableReader(tables);
    }

    static DataTable Table(params (string Name, Type Type)[] columns)
    {
        var table = new DataTable();
        foreach (var (name, type) in columns) table.Columns.Add(name, type);
        return table;
    }

    static CommandBuilder Command(string sql, params DataTable[] tables)
        => new CommandBuilder(new TableCommand(tables), DbConfig.Default).WithCommandText(sql);

    [Fact]
    public void MissingColumn_EmptyResult_ThrowsBeforeTheFirstRow()
    {
        using var db = Sqlite();
        // the missing column is the point of the test
#pragma warning disable ADONET005
        using var enumerator = db.Sql("SELECT Id FROM Product WHERE 1 = 0").AsEnumerable<Product>().GetEnumerator();
#pragma warning restore ADONET005

        var e = Assert.Throws<MappingException>(() => enumerator.MoveNext());

        Assert.Equal(typeof(Product), e.TargetType);
        Assert.Equal(["Name"], e.MissingColumns);
        Assert.Empty(e.TypeMismatches);
    }

    [Fact]
    public void ExtraColumn_IsAllowed()
    {
        using var db = Sqlite();
        Assert.Equal([new Product(1, "one"), new Product(2, "two")], db.Sql("SELECT * FROM Product ORDER BY Id").AsEnumerable<Product>());
    }

    [Fact]
    public void ColumnNames_AreMatchedLikeTheGeneratedMapper_IgnoringCase()
    {
        using var db = Sqlite();
        Assert.Equal(new Product(1, "one"), db.Sql("SELECT id, NAME FROM Product WHERE Id = 1").Single<Product>());
    }

    [Fact]
    public void SeveralProblems_AreReportedInOneException()
    {
        // Priced maps Id, Price, Name and Quantity: Name and Quantity are missing, Price is text
        var table = Table(("Id", typeof(int)), ("Price", typeof(string)), ("Extra", typeof(int)));
        table.Rows.Add(1, "12.50", 3);

        var e = Assert.Throws<MappingException>(() => Command("SELECT Id, Price, Extra FROM Priced", table).AsEnumerable<Priced>().ToList());

        Assert.Equal(["Name", "Quantity"], e.MissingColumns);
        var mismatch = Assert.Single(e.TypeMismatches);
        Assert.Equal(new ColumnTypeMismatch("Price", typeof(string), typeof(decimal)), mismatch);
        Assert.Equal(["Extra"], e.UnmappedColumns);
        Assert.Contains("'Name'", e.Message);
        Assert.Contains("'Quantity'", e.Message);
        Assert.Contains("'Price'", e.Message);
        Assert.Contains("string", e.Message);
        Assert.Contains("decimal", e.Message);
    }

    [Fact]
    public void Message_NamesTheType_TheProblems_TheUnmappedColumns_AndEndsWithTheSql()
    {
        const string sql = "SELECT Id, Nme FROM Product WHERE Id = @id";
        var table = Table(("Id", typeof(int)), ("Nme", typeof(string)));

        var e = Assert.Throws<MappingException>(() => Command(sql, table).WithParameter("@id", "secret-value-42").AsEnumerable<Product>().ToList());

        Assert.Contains("Product", e.Message);
        Assert.Contains("'Name'", e.Message);
        Assert.Contains("'Nme'", e.Message);
        Assert.EndsWith(sql, e.Message);
        Assert.Equal(sql, e.CommandText);
        Assert.DoesNotContain("secret-value-42", e.Message);
        Assert.IsAssignableFrom<InvalidOperationException>(e);
    }

    [Fact]
    public void TypedColumns_Compatible_Read()
    {
        var table = Table(("Id", typeof(int)), ("Price", typeof(decimal)), ("Name", typeof(string)), ("Quantity", typeof(int)));
        table.Rows.Add(1, 12.5m, "x", 3);

        var item = Assert.Single(Command("SELECT", table).AsEnumerable<Priced>());
        Assert.Equal(12.5m, item.Price);
    }

    [Fact]
    public async Task AsEnumerableAsync_Checks()
    {
        var table = Table(("Id", typeof(int)));
        await Assert.ThrowsAsync<MappingException>(async () =>
        {
            await foreach (var _ in Command("SELECT Id", table).AsEnumerableAsync<Product>()) { }
        });
    }

    [Fact]
    public async Task Single_AndSingleAsync_Check()
    {
        var table = Table(("Id", typeof(int)));
        table.Rows.Add(1);
        Assert.Throws<MappingException>(() => Command("SELECT Id", table).Single<Product>());
        await Assert.ThrowsAsync<MappingException>(async () => await Command("SELECT Id", table).SingleAsync<Product>());
    }

    [Fact]
    public async Task MultiResultSet_ChecksEachResultSetAgainstItsOwnType()
    {
        DataTable[] Tables()
        {
            var products = Table(("Id", typeof(int)), ("Name", typeof(string)));
            products.Rows.Add(1, "one");
            // the second result set lacks LINE_NO
            var lines = Table(("ORDER_ID", typeof(int)));
            return [products, lines];
        }

        var e = Assert.Throws<MappingException>(() => Command("SELECT 1; SELECT 2", Tables()).AsMultiResultSet<Product, OrderLine>());
        Assert.Equal(typeof(OrderLine), e.TargetType);
        Assert.Equal(["LINE_NO"], e.MissingColumns);

        var e2 = await Assert.ThrowsAsync<MappingException>(() => Command("SELECT 1; SELECT 2", Tables()).AsMultiResultSetAsync<Product, OrderLine>());
        Assert.Equal(typeof(OrderLine), e2.TargetType);
    }

    [Fact]
    public void MultiResultSet_MappingFunctions_AreNotChecked()
    {
        var products = Table(("Id", typeof(int)));
        products.Rows.Add(1);
        var lines = Table(("X", typeof(int)));
        var (a, b) = Command("SELECT", products, lines).AsMultiResultSet(r => r.GetInt32(0), r => r.GetInt32(0));
        Assert.Equal([1], a);
        Assert.Empty(b);
    }

    [Fact]
    public void MultiResultSet_FewerResultSetsThanTypes_GivesEmptyCollections()
    {
        // no result set at all (FieldCount 0) is not checked: there is nothing to read
        using var db = Sqlite();
        var (products, lines) = db.Sql("SELECT Id, Name FROM Product ORDER BY Id").AsMultiResultSet<Product, OrderLine>();
        Assert.Equal(2, products.Count);
        Assert.Empty(lines);
    }

    [Fact]
    public async Task MultiResultSet_FewerResultSetsThanTypes_OnAReaderThatKeepsItsLastResult()
    {
        // DataTableReader stays on its last table when NextResult() returns false: the missing result set must
        // not be checked against that table
        DataTable Products()
        {
            var products = Table(("Id", typeof(int)), ("Name", typeof(string)));
            products.Rows.Add(1, "one");
            return products;
        }

        var (products, lines) = Command("SELECT", Products()).AsMultiResultSet<Product, OrderLine>();
        Assert.Single(products);
        Assert.Empty(lines);

        var (products2, lines2, more) = await Command("SELECT", Products()).AsMultiResultSetAsync<Product, OrderLine, OrderLine>();
        Assert.Single(products2);
        Assert.Empty(lines2);
        Assert.Empty(more);
    }

    [Fact]
    public void MappingFunction_IsNotChecked()
    {
        var table = Table(("Whatever", typeof(string)));
        table.Rows.Add("x");
        Assert.Equal(["x"], Command("SELECT", table).AsEnumerable(r => r.GetString(0)));
    }

    [Fact]
    public void FieldTypeThatThrows_CountsAsCompatible()
    {
        var reader = NSubstitute.Substitute.For<IDataRecord>();
        reader.FieldCount.Returns(2);
        reader.GetName(0).Returns("Id");
        reader.GetName(1).Returns("Name");
        reader.GetFieldType(NSubstitute.Arg.Any<int>()).Returns<Type>(_ => throw new InvalidOperationException("no type before the first row"));
        var columns = new[] { new MappedColumn("Id", typeof(int), false), new MappedColumn("Name", typeof(decimal), false) };

        MappingValidation.Check(reader, typeof(Product), columns, checkTypes: true, "SELECT");
    }
}
