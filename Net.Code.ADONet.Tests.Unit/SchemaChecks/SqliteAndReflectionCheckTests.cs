#nullable enable

using System;
using System.Data;
using System.Data.Common;
using System.Linq;
using Microsoft.Data.Sqlite;

namespace Net.Code.ADONet.Tests.Unit.SchemaChecks;

[MapFromDataRecord]
public partial record Amount(int Id, decimal Value);

/// <summary>
/// DbConfig.SQLite: no field type check, chosen for the SQLite providers.
/// </summary>
public class SqliteConfigTests
{
    [Test]
    [Arguments("Microsoft.Data.Sqlite.SqliteFactory")]
    [Arguments("System.Data.SQLite.SQLiteFactory")]
    public async Task FromProviderName_Sqlite_ReturnsSQLite(string providerName)
    {
        await Assert.That(DbConfig.FromProviderName(providerName)).IsSameReferenceAs(DbConfig.SQLite);
    }

    [Test]
    public async Task FromProviderFactory_SqliteFactory_ReturnsSQLite()
    {
        await Assert.That(DbConfig.FromProviderFactory(SqliteFactory.Instance)).IsSameReferenceAs(DbConfig.SQLite);
    }

    [Test]
    public async Task Db_WithSqliteFactory_UsesSQLite()
    {
        using var db = new Db("Data Source=:memory:", SqliteFactory.Instance);
        await Assert.That(db.Config).IsSameReferenceAs(DbConfig.SQLite);
    }

    [Test]
    public async Task Db_WithSqliteDataSource_UsesSQLite()
    {
        using var dataSource = SqliteFactory.Instance.CreateDataSource("Data Source=:memory:");
        using var db = new Db(dataSource);
        await Assert.That(db.Config).IsSameReferenceAs(DbConfig.SQLite);
    }

    [Test]
    public async Task SQLite_DoesNotCheckTypes_MapsLikeDefault_AndAllowsBatching()
    {
        await Assert.That(DbConfig.SQLite.CheckColumnTypes).IsFalse();
        await Assert.That(DbConfig.Default.CheckColumnTypes).IsTrue();
        await Assert.That(new DbConfig(_ => { }, MappingConvention.Default).CheckColumnTypes).IsTrue();
        await Assert.That(DbConfig.SQLite.MappingConvention).IsEqualTo(DbConfig.Default.MappingConvention);
        await Assert.That(DbConfig.SQLite.HasNoCommandPreparation).IsTrue();
    }

    static Db Sqlite(DbConfig? config = null)
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        var db = config is null ? new Db(connection, DbConfig.FromProviderFactory(SqliteFactory.Instance)) : new Db(connection, config);
        db.Execute("""
            CREATE TABLE Amount (Id INTEGER, Value TEXT);
            INSERT INTO Amount VALUES (1, '12.50');
            """);
        return db;
    }

    [Test]
    public async Task DecimalStoredAsText_Reads()
    {
        using var db = Sqlite();
        await Assert.That(db.Sql("SELECT Id, Value FROM Amount").Single<Amount>()).IsEqualTo(new Amount(1, 12.50m));
    }

    [Test]
    public async Task MissingColumn_IsReported()
    {
        using var db = Sqlite();
        // the missing column is the point of the test
#pragma warning disable ADONET005
        var e = (await Assert.That(() => db.Sql("SELECT Id FROM Amount").AsEnumerable<Amount>().ToList()).ThrowsExactly<MappingException>())!;
#pragma warning restore ADONET005
        await Assert.That(e.MissingColumns).IsEquivalentTo(["Value"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task CustomConfig_ChecksTypes()
    {
        using var db = Sqlite(new DbConfig(_ => { }, MappingConvention.Default));
        var e = (await Assert.That(() => db.Sql("SELECT Id, Value FROM Amount").AsEnumerable<Amount>().ToList()).ThrowsExactly<MappingException>())!;
        await Assert.That((await Assert.That(e.TypeMismatches).HasSingleItem()).Column).IsEqualTo("Value");
    }

    [Test]
    public async Task CustomConfig_WithoutTypeCheck()
    {
        using var db = Sqlite(new DbConfig(_ => { }, MappingConvention.Default) { CheckColumnTypes = false });
        await Assert.That(db.Sql("SELECT Id, Value FROM Amount").Single<Amount>().Value).IsEqualTo(12.50m);
    }
}

/// <summary>
/// The reflection mapping behind the CRUD helpers runs the same check.
/// </summary>
public class ReflectionCheckTests
{
    public class Person
    {
        public int Id { get; set; }
        public string? Name { get; set; }
        public decimal Salary { get; set; }
    }

    public record PersonRecord(int Id, string? Name, decimal Salary);

    public class OracleStyle
    {
        public int OrderID { get; set; }
    }

    sealed class TableCommand(DataTable table) : FakeCommand(new FakeConnection())
    {
        protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior) => table.CreateDataReader();
    }

    static DataTable Table(params (string Name, Type Type)[] columns)
    {
        var table = new DataTable();
        foreach (var (name, type) in columns) table.Columns.Add(name, type);
        return table;
    }

    static CommandBuilder Command(DataTable table, DbConfig? config = null)
        => new CommandBuilder(new TableCommand(table), config ?? DbConfig.Default).WithCommandText("SELECT Id, Name, Salary FROM Person");

    [Test]
    public async Task Properties_MissingAndMismatched_Throw()
    {
        var table = Table(("Id", typeof(int)), ("Salary", typeof(string)));
        var e = (await Assert.That(() => Command(table).AsEnumerableByReflection<Person>().ToList()).ThrowsExactly<MappingException>())!;

        await Assert.That(e.TargetType).IsEqualTo(typeof(Person));
        await Assert.That(e.MissingColumns).IsEquivalentTo(["Name"], CollectionOrdering.Matching);
        await Assert.That((await Assert.That(e.TypeMismatches).HasSingleItem())).IsEqualTo(new ColumnTypeMismatch("Salary", typeof(string), typeof(decimal)));
        await Assert.That(e.Message).EndsWith("SELECT Id, Name, Salary FROM Person");
    }

    [Test]
    public async Task ConstructorParameters_MissingAndMismatched_Throw()
    {
        var table = Table(("Id", typeof(int)), ("Salary", typeof(string)));
        var e = (await Assert.That(() => Command(table).AsEnumerableByReflection<PersonRecord>().ToList()).ThrowsExactly<MappingException>())!;

        await Assert.That(e.MissingColumns).IsEquivalentTo(["Name"], CollectionOrdering.Matching);
        await Assert.That((await Assert.That(e.TypeMismatches).HasSingleItem()).Column).IsEqualTo("Salary");
    }

    [Test]
    public async Task Matching_IsCaseInsensitive_AndUsesFromDb()
    {
        // ORDER_I_D (the pre-7.2 name) is found through FromDb, as the reflection mapper finds it
        var table = Table(("ORDER_I_D", typeof(int)));
        table.Rows.Add(5);
        var item = Command(table, DbConfig.Oracle).AsEnumerableByReflection<OracleStyle>().Single();
        await Assert.That(item.OrderID).IsEqualTo(5);

        var lower = Table(("id", typeof(int)), ("name", typeof(string)), ("salary", typeof(decimal)));
        lower.Rows.Add(1, "x", 2m);
        await Assert.That(Command(lower).AsEnumerableByReflection<Person>().Single().Salary).IsEqualTo(2m);
    }

    [Test]
    public async Task SelectAll_WithIncompatibleColumn_Throws()
    {
        // the CRUD helpers select the mapped columns, so a missing column fails in the database; a column of the
        // wrong type is found by the check (here on a provider with typed columns)
        var table = Table(("Id", typeof(int)), ("Name", typeof(string)), ("Salary", typeof(string)));
        var connection = new TableConnection(table);
        using var db = new Db(connection, DbConfig.Default);

        var e = (await Assert.That(() => db.SelectAll<Person>()).ThrowsExactly<MappingException>())!;
        await Assert.That(e.TargetType).IsEqualTo(typeof(Person));
        await Assert.That((await Assert.That(e.TypeMismatches).HasSingleItem()).Column).IsEqualTo("Salary");
    }

    sealed class TableConnection(DataTable table) : FakeConnection
    {
        protected override DbCommand CreateDbCommand() => new TableCommand(table);
    }
}
