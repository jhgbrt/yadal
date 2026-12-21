#nullable enable

using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using NSubstitute;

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

    [Test]
    public async Task MissingColumn_EmptyResult_ThrowsBeforeTheFirstRow()
    {
        using var db = Sqlite();
        // the missing column is the point of the test
#pragma warning disable ADONET005
        using var enumerator = db.Sql("SELECT Id FROM Product WHERE 1 = 0").AsEnumerable<Product>().GetEnumerator();
#pragma warning restore ADONET005

        var e = (await Assert.That(() => enumerator.MoveNext()).ThrowsExactly<MappingException>())!;

        await Assert.That(e.TargetType).IsEqualTo(typeof(Product));
        await Assert.That(e.MissingColumns).IsEquivalentTo(["Name"], CollectionOrdering.Matching);
        await Assert.That(e.TypeMismatches).IsEmpty();
    }

    [Test]
    public async Task ExtraColumn_IsAllowed()
    {
        using var db = Sqlite();
        await Assert.That(db.Sql("SELECT * FROM Product ORDER BY Id").AsEnumerable<Product>()).IsEquivalentTo([new Product(1, "one"), new Product(2, "two")], CollectionOrdering.Matching);
    }

    [Test]
    public async Task ColumnNames_AreMatchedLikeTheGeneratedMapper_IgnoringCase()
    {
        using var db = Sqlite();
        await Assert.That(db.Sql("SELECT id, NAME FROM Product WHERE Id = 1").Single<Product>()).IsEqualTo(new Product(1, "one"));
    }

    [Test]
    public async Task SeveralProblems_AreReportedInOneException()
    {
        // Priced maps Id, Price, Name and Quantity: Name and Quantity are missing, Price is text
        var table = Table(("Id", typeof(int)), ("Price", typeof(string)), ("Extra", typeof(int)));
        table.Rows.Add(1, "12.50", 3);

        var e = (await Assert.That(() => Command("SELECT Id, Price, Extra FROM Priced", table).AsEnumerable<Priced>().ToList()).ThrowsExactly<MappingException>())!;

        await Assert.That(e.MissingColumns).IsEquivalentTo(["Name", "Quantity"], CollectionOrdering.Matching);
        var mismatch = await Assert.That(e.TypeMismatches).HasSingleItem();
        await Assert.That(mismatch).IsEqualTo(new ColumnTypeMismatch("Price", typeof(string), typeof(decimal)));
        await Assert.That(e.UnmappedColumns).IsEquivalentTo(["Extra"], CollectionOrdering.Matching);
        await Assert.That(e.Message).Contains("'Name'");
        await Assert.That(e.Message).Contains("'Quantity'");
        await Assert.That(e.Message).Contains("'Price'");
        await Assert.That(e.Message).Contains("string");
        await Assert.That(e.Message).Contains("decimal");
    }

    [Test]
    public async Task Message_NamesTheType_TheProblems_TheUnmappedColumns_AndEndsWithTheSql()
    {
        const string sql = "SELECT Id, Nme FROM Product WHERE Id = @id";
        var table = Table(("Id", typeof(int)), ("Nme", typeof(string)));

        var e = (await Assert.That(() => Command(sql, table).WithParameter("@id", "secret-value-42").AsEnumerable<Product>().ToList()).ThrowsExactly<MappingException>())!;

        await Assert.That(e.Message).Contains("Product");
        await Assert.That(e.Message).Contains("'Name'");
        await Assert.That(e.Message).Contains("'Nme'");
        await Assert.That(e.Message).EndsWith(sql);
        await Assert.That(e.CommandText).IsEqualTo(sql);
        await Assert.That(e.Message).DoesNotContain("secret-value-42");
        await Assert.That(e).IsAssignableTo<InvalidOperationException>();
    }

    [Test]
    public async Task TypedColumns_Compatible_Read()
    {
        var table = Table(("Id", typeof(int)), ("Price", typeof(decimal)), ("Name", typeof(string)), ("Quantity", typeof(int)));
        table.Rows.Add(1, 12.5m, "x", 3);

        var item = await Assert.That(Command("SELECT", table).AsEnumerable<Priced>()).HasSingleItem();
        await Assert.That(item.Price).IsEqualTo(12.5m);
    }

    [Test]
    public async Task AsEnumerableAsync_Checks()
    {
        var table = Table(("Id", typeof(int)));
        await Assert.That(async () =>
        {
            await foreach (var _ in Command("SELECT Id", table).AsEnumerableAsync<Product>()) { }
        }).ThrowsExactly<MappingException>();
    }

    [Test]
    public async Task Single_AndSingleAsync_Check()
    {
        var table = Table(("Id", typeof(int)));
        table.Rows.Add(1);
        await Assert.That(() => Command("SELECT Id", table).Single<Product>()).ThrowsExactly<MappingException>();
        await Assert.That(async () => await Command("SELECT Id", table).SingleAsync<Product>()).ThrowsExactly<MappingException>();
    }

    [Test]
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

        var e = await Assert.That(() => Command("SELECT 1; SELECT 2", Tables()).AsMultiResultSet<Product, OrderLine>()).ThrowsExactly<MappingException>();
        await Assert.That(e!.TargetType).IsEqualTo(typeof(OrderLine));
        await Assert.That(e.MissingColumns).IsEquivalentTo(["LINE_NO"], CollectionOrdering.Matching);

        var e2 = await Assert.That(() => Command("SELECT 1; SELECT 2", Tables()).AsMultiResultSetAsync<Product, OrderLine>()).ThrowsExactly<MappingException>();
        await Assert.That(e2!.TargetType).IsEqualTo(typeof(OrderLine));
    }

    [Test]
    public async Task MultiResultSet_MappingFunctions_AreNotChecked()
    {
        var products = Table(("Id", typeof(int)));
        products.Rows.Add(1);
        var lines = Table(("X", typeof(int)));
        var (a, b) = Command("SELECT", products, lines).AsMultiResultSet(r => r.GetInt32(0), r => r.GetInt32(0));
        await Assert.That(a).IsEquivalentTo([1], CollectionOrdering.Matching);
        await Assert.That(b).IsEmpty();
    }

    [Test]
    public async Task MultiResultSet_FewerResultSetsThanTypes_GivesEmptyCollections()
    {
        // no result set at all (FieldCount 0) is not checked: there is nothing to read
        using var db = Sqlite();
        var (products, lines) = db.Sql("SELECT Id, Name FROM Product ORDER BY Id").AsMultiResultSet<Product, OrderLine>();
        await Assert.That(products.Count).IsEqualTo(2);
        await Assert.That(lines).IsEmpty();
    }

    [Test]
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
        await Assert.That(products).HasSingleItem();
        await Assert.That(lines).IsEmpty();

        var (products2, lines2, more) = await Command("SELECT", Products()).AsMultiResultSetAsync<Product, OrderLine, OrderLine>();
        await Assert.That(products2).HasSingleItem();
        await Assert.That(lines2).IsEmpty();
        await Assert.That(more).IsEmpty();
    }

    [Test]
    public async Task MappingFunction_IsNotChecked()
    {
        var table = Table(("Whatever", typeof(string)));
        table.Rows.Add("x");
        await Assert.That(Command("SELECT", table).AsEnumerable(r => r.GetString(0))).IsEquivalentTo(["x"], CollectionOrdering.Matching);
    }

    [Test]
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
