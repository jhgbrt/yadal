#nullable enable

using System;
using System.Data;
using System.Data.Common;
using System.Linq;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Net.Code.ADONet.Tests.Unit.SchemaChecks;

[MapFromDataRecord]
public partial record Amount(int Id, decimal Value);

/// <summary>
/// DbConfig.SQLite: no field type check, chosen for the SQLite providers.
/// </summary>
public class SqliteConfigTests
{
    [Theory]
    [InlineData("Microsoft.Data.Sqlite.SqliteFactory")]
    [InlineData("System.Data.SQLite.SQLiteFactory")]
    public void FromProviderName_Sqlite_ReturnsSQLite(string providerName)
    {
        Assert.Same(DbConfig.SQLite, DbConfig.FromProviderName(providerName));
    }

    [Fact]
    public void FromProviderFactory_SqliteFactory_ReturnsSQLite()
    {
        Assert.Same(DbConfig.SQLite, DbConfig.FromProviderFactory(SqliteFactory.Instance));
    }

    [Fact]
    public void Db_WithSqliteFactory_UsesSQLite()
    {
        using var db = new Db("Data Source=:memory:", SqliteFactory.Instance);
        Assert.Same(DbConfig.SQLite, db.Config);
    }

    [Fact]
    public void Db_WithSqliteDataSource_UsesSQLite()
    {
        using var dataSource = SqliteFactory.Instance.CreateDataSource("Data Source=:memory:");
        using var db = new Db(dataSource);
        Assert.Same(DbConfig.SQLite, db.Config);
    }

    [Fact]
    public void SQLite_DoesNotCheckTypes_MapsLikeDefault_AndAllowsBatching()
    {
        Assert.False(DbConfig.SQLite.CheckColumnTypes);
        Assert.True(DbConfig.Default.CheckColumnTypes);
        Assert.True(new DbConfig(_ => { }, MappingConvention.Default).CheckColumnTypes);
        Assert.Equal(DbConfig.Default.MappingConvention, DbConfig.SQLite.MappingConvention);
        Assert.True(DbConfig.SQLite.HasNoCommandPreparation);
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

    [Fact]
    public void DecimalStoredAsText_Reads()
    {
        using var db = Sqlite();
        Assert.Equal(new Amount(1, 12.50m), db.Sql("SELECT Id, Value FROM Amount").Single<Amount>());
    }

    [Fact]
    public void MissingColumn_IsReported()
    {
        using var db = Sqlite();
        // the missing column is the point of the test
#pragma warning disable ADONET005
        var e = Assert.Throws<MappingException>(() => db.Sql("SELECT Id FROM Amount").AsEnumerable<Amount>().ToList());
#pragma warning restore ADONET005
        Assert.Equal(["Value"], e.MissingColumns);
    }

    [Fact]
    public void CustomConfig_ChecksTypes()
    {
        using var db = Sqlite(new DbConfig(_ => { }, MappingConvention.Default));
        var e = Assert.Throws<MappingException>(() => db.Sql("SELECT Id, Value FROM Amount").AsEnumerable<Amount>().ToList());
        Assert.Equal("Value", Assert.Single(e.TypeMismatches).Column);
    }

    [Fact]
    public void CustomConfig_WithoutTypeCheck()
    {
        using var db = Sqlite(new DbConfig(_ => { }, MappingConvention.Default) { CheckColumnTypes = false });
        Assert.Equal(12.50m, db.Sql("SELECT Id, Value FROM Amount").Single<Amount>().Value);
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

    [Fact]
    public void Properties_MissingAndMismatched_Throw()
    {
        var table = Table(("Id", typeof(int)), ("Salary", typeof(string)));
        var e = Assert.Throws<MappingException>(() => Command(table).AsEnumerableByReflection<Person>().ToList());

        Assert.Equal(typeof(Person), e.TargetType);
        Assert.Equal(["Name"], e.MissingColumns);
        Assert.Equal(new ColumnTypeMismatch("Salary", typeof(string), typeof(decimal)), Assert.Single(e.TypeMismatches));
        Assert.EndsWith("SELECT Id, Name, Salary FROM Person", e.Message);
    }

    [Fact]
    public void ConstructorParameters_MissingAndMismatched_Throw()
    {
        var table = Table(("Id", typeof(int)), ("Salary", typeof(string)));
        var e = Assert.Throws<MappingException>(() => Command(table).AsEnumerableByReflection<PersonRecord>().ToList());

        Assert.Equal(["Name"], e.MissingColumns);
        Assert.Equal("Salary", Assert.Single(e.TypeMismatches).Column);
    }

    [Fact]
    public void Matching_IsCaseInsensitive_AndUsesFromDb()
    {
        // ORDER_I_D (the pre-7.2 name) is found through FromDb, as the reflection mapper finds it
        var table = Table(("ORDER_I_D", typeof(int)));
        table.Rows.Add(5);
        var item = Command(table, DbConfig.Oracle).AsEnumerableByReflection<OracleStyle>().Single();
        Assert.Equal(5, item.OrderID);

        var lower = Table(("id", typeof(int)), ("name", typeof(string)), ("salary", typeof(decimal)));
        lower.Rows.Add(1, "x", 2m);
        Assert.Equal(2m, Command(lower).AsEnumerableByReflection<Person>().Single().Salary);
    }

    [Fact]
    public void SelectAll_WithIncompatibleColumn_Throws()
    {
        // the CRUD helpers select the mapped columns, so a missing column fails in the database; a column of the
        // wrong type is found by the check (here on a provider with typed columns)
        var table = Table(("Id", typeof(int)), ("Name", typeof(string)), ("Salary", typeof(string)));
        var connection = new TableConnection(table);
        using var db = new Db(connection, DbConfig.Default);

        var e = Assert.Throws<MappingException>(() => db.SelectAll<Person>());
        Assert.Equal(typeof(Person), e.TargetType);
        Assert.Equal("Salary", Assert.Single(e.TypeMismatches).Column);
    }

    sealed class TableConnection(DataTable table) : FakeConnection
    {
        protected override DbCommand CreateDbCommand() => new TableCommand(table);
    }
}
