using System;
using System.Linq;

using Net.Code.ADONet;
using Net.Code.ADONet.Tests.Integration.Databases;

using Xunit;

namespace Net.Code.ADONet.Tests.Integration.Data
{
    public enum CheckStatus { Active = 1, Inactive = 2 }

    /// <summary>
    /// One nullable property per supported type, with one-word names, so that every naming convention finds them.
    /// </summary>
    [MapFromDataRecord]
    public partial record MappingCheck(
        int Id, long? Quantity, short? Small, decimal? Price, double? Ratio, bool? Flag, string? Name,
        DateTime? Created, Guid? Code, byte[]? Data, CheckStatus? Status,
        byte? Tiny, float? Single, char? Letter, DateTimeOffset? Stamp, DateOnly? Day, TimeOnly? Clock, TimeSpan? Duration);

    [MapFromDataRecord]
    public partial record MappingCheckPrice(int Id, decimal? Price);
}

namespace IntegrationTests
{
    using Net.Code.ADONet.Tests.Integration.Data;

    // The schema check (strict-mapping-errors) on each provider: no false errors for the supported property types,
    // field types are available before the first row, and on SQLite only names are checked.
    public abstract partial class DatabaseTest<T>
    {
        static string CreateMappingCheckTable(IDatabaseImpl target) => target switch
        {
            SqlServerDb => "CREATE TABLE MappingCheck (Id INT NOT NULL, Quantity BIGINT, Small SMALLINT, Price DECIMAL(16,2), Ratio FLOAT, Flag BIT, Name NVARCHAR(100), Created DATETIME2, Code UNIQUEIDENTIFIER, Data VARBINARY(100), Status INT, Tiny TINYINT, Single REAL, Letter NCHAR(1), Stamp DATETIMEOFFSET, Day DATE, Clock TIME, Duration TIME)",
            OracleDb => "CREATE TABLE MappingCheck (Id NUMBER(8,0) NOT NULL, Quantity NUMBER(18,0), Small NUMBER(4,0), Price NUMBER(16,2), Ratio BINARY_DOUBLE, Flag NUMBER(1,0), Name VARCHAR2(100), Created TIMESTAMP, Code RAW(16), Data BLOB, Status NUMBER(8,0), Tiny NUMBER(3,0), Single BINARY_FLOAT, Letter CHAR(1), Stamp TIMESTAMP WITH TIME ZONE, Day DATE, Clock INTERVAL DAY TO SECOND, Duration INTERVAL DAY TO SECOND)",
            MySqlDb => "CREATE TABLE MappingCheck (Id INT NOT NULL, Quantity BIGINT, Small SMALLINT, Price DECIMAL(16,2), Ratio DOUBLE, Flag TINYINT(1), Name VARCHAR(100), Created DATETIME, Code BINARY(16), Data VARBINARY(100), Status INT, Tiny TINYINT UNSIGNED, Single FLOAT, Letter CHAR(1), Stamp DATETIME, Day DATE, Clock TIME, Duration TIME)",
            PostgreSqlDb => "CREATE TABLE MappingCheck (Id INTEGER NOT NULL, Quantity BIGINT, Small SMALLINT, Price NUMERIC(16,2), Ratio DOUBLE PRECISION, Flag BOOLEAN, Name VARCHAR(100), Created TIMESTAMP, Code UUID, Data BYTEA, Status INTEGER, Tiny SMALLINT, Single REAL, Letter CHAR(1), Stamp TIMESTAMPTZ, Day DATE, Clock TIME, Duration INTERVAL)",
            // SQLite: decimal and dates as text, as applications commonly store them
            _ => "CREATE TABLE MappingCheck (Id INTEGER NOT NULL, Quantity INTEGER, Small INTEGER, Price TEXT, Ratio REAL, Flag INTEGER, Name TEXT, Created TEXT, Code BLOB, Data BLOB, Status INTEGER, Tiny INTEGER, Single REAL, Letter TEXT, Stamp TEXT, Day TEXT, Clock TEXT, Duration TEXT)",
        };

        void WithMappingCheckTable(Action<IDb, bool> test)
        {
            var db = _testHelper.Db;
            var isSqlite = _testHelper.Target.Config == DbConfig.SQLite;
            db.Execute(CreateMappingCheckTable(_testHelper.Target));
            try
            {
                db.Execute("INSERT INTO MappingCheck (Id) VALUES (1)");
                test(db, isSqlite);
            }
            finally
            {
                db.Execute("DROP TABLE MappingCheck");
            }
        }

        [SkippableFact]
        public void MappingCheck_CorrectQuery_PassesForEverySupportedPropertyType()
        {
            WithMappingCheckTable((db, _) =>
            {
                var row = db.Sql("SELECT * FROM MappingCheck").Single<MappingCheck>();
                Assert.Equal(1, row.Id);
                Assert.Null(row.Price);
            });
        }

        [SkippableFact]
        public void MappingCheck_MissingColumn_EmptyResult_Throws()
        {
            WithMappingCheckTable((db, _) =>
            {
                // the missing column is the point of the test
#pragma warning disable ADONET005
                var e = Assert.Throws<MappingException>(() => db.Sql("SELECT Id FROM MappingCheck WHERE 1 = 0").AsEnumerable<MappingCheckPrice>().ToList());
#pragma warning restore ADONET005
                Assert.Equal(["Price"], e.MissingColumns);
            });
        }

        [SkippableFact]
        public void MappingCheck_TextIntoDecimal_FailsBeforeTheFirstRow_ExceptOnSqlite()
        {
            WithMappingCheckTable((db, isSqlite) =>
            {
                // WHERE 1 = 0: the field types must be available before the first row (D2)
                const string sql = "SELECT Id, Name AS Price FROM MappingCheck WHERE 1 = 0";
                if (isSqlite)
                {
                    Assert.Empty(db.Sql(sql).AsEnumerable<MappingCheckPrice>());
                }
                else
                {
                    var e = Assert.Throws<MappingException>(() => db.Sql(sql).AsEnumerable<MappingCheckPrice>().ToList());
                    var mismatch = Assert.Single(e.TypeMismatches);
                    Assert.Equal(typeof(string), mismatch.FieldType);
                    Assert.Equal(typeof(decimal), mismatch.PropertyType);
                }
            });
        }

        [SkippableFact]
        public void MappingCheck_EmptyResult_CorrectQuery_Passes()
        {
            WithMappingCheckTable((db, _) =>
            {
                Assert.Empty(db.Sql("SELECT * FROM MappingCheck WHERE 1 = 0").AsEnumerable<MappingCheck>());
            });
        }
    }
}
