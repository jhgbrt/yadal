using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using System.Collections.Immutable;
using Net.Code.ADONet.SourceGenerators.Sql;

namespace Net.Code.ADONet.SourceGenerators.Tests.Sql;

/// <summary>
/// ADONET003-005 on constant SQL. Every test compiles without errors, so a silent case cannot pass because the code
/// does not bind; most silent cases have a reporting counterpart of the same shape.
/// </summary>
public class SqlLiteralAnalyzerTests
{
    // ---- 2.1 chain collection ----

    [Fact]
    public void SingleExpression_IsAnalysed()
        => AssertReports(Body("""db.Sql("DELETE FROM T WHERE Id = @id").AsNonQuery();"""), "ADONET003:id");

    [Fact]
    public void SingleExpression_AllSupplied_NothingReported()
        => AssertReports(Body("""db.Sql("DELETE FROM T WHERE Id = @id").WithParameter("id", 1).AsNonQuery();"""));

    [Fact]
    public void SqlOnDbClass_IsAnalysed()
        => AssertReports("""
            using Net.Code.ADONet;
            public static class C
            {
                public static void M(Db db) => db.Sql("DELETE FROM T WHERE Id = @id").AsNonQuery();
            }
            """, "ADONET003:id");

    [Theory]
    [InlineData("""WithParameter("id", 1)""")]
    [InlineData("""WithParameter("@id", 1)""")]
    [InlineData("""WithParameter(":id", 1)""")]
    [InlineData("""WithParameter("ID", 1)""")]
    [InlineData("""WithParameter("id", 1, System.Data.DbType.Int32)""")]
    [InlineData("""WithParameter("id", "x", System.Data.DbType.String, 10)""")]
    [InlineData("""WithParameter(value: 1, name: "id")""")]
    [InlineData("""WithParameter("id", new[] { 1, 2 }, "dbo.IdList")""")]
    public void EveryWithParameterOverload_SuppliesTheName(string call)
    {
        AssertReports(Body($$"""db.Sql("DELETE FROM T WHERE Id = @id").{{call}}.AsNonQuery();"""));
        // ADONET004 names the parameter as written, without its prefix
        var written = call.Contains("\"ID\"") ? "ID" : "id";
        AssertReports(Body($$"""db.Sql("DELETE FROM T WHERE Id = @other").{{call}}.AsNonQuery();"""), "ADONET003:other", "ADONET004:" + written);
    }

    [Fact]
    public void ConstantFieldAndConstantName_AreAnalysed()
        => AssertReports("""
            using Net.Code.ADONet;
            public static class C
            {
                const string Delete = "DELETE FROM T WHERE Id = @id";
                const string Name = "name";
                public static void M(IDb db) => db.Sql(Delete).WithParameter(Name, 1).AsNonQuery();
            }
            """, "ADONET003:id", "ADONET004:name");

    [Fact]
    public void WithParameters_AnonymousType()
        => AssertReports(Body("""db.Sql("SELECT 1 FROM T WHERE a = @a AND b = @b").WithParameters(new { a = 1, c = 2 }).AsScalar();"""),
            "ADONET003:b", "ADONET004:c");

    [Fact]
    public void WithParameters_Struct()
        => AssertReports(Body("""db.Sql("SELECT 1 FROM T WHERE a = @a").WithParameters(new S { A = 1 }).AsScalar();""",
            "public struct S { public int A { get; set; } public int B { get; set; } public static int Static { get; set; } int Private { get; set; } public int this[int i] => i; }"),
            "ADONET004:B");

    [Fact]
    public void WithParameters_SealedClass_IncludesInheritedProperties()
        => AssertReports(Body("""db.Sql("SELECT 1 FROM T WHERE a = @a").WithParameters(new D()).AsScalar();""",
            "public class B { public int A { get; set; } public int Hidden { private get; set; } } public sealed class D : B { public int X { get; set; } }"),
            "ADONET004:X");

    [Fact]
    public void WithParameters_SealedRecord()
        => AssertReports(Body("""db.Sql("SELECT 1 FROM T WHERE a = @a").WithParameters(new R(1, 2)).AsScalar();""",
            "public sealed record R(int A, int B);"),
            "ADONET004:B");

    [Theory]
    [InlineData("new P()", "public class P { public int A { get; set; } }")]
    [InlineData("(object)new { a = 1 }", "")]
    [InlineData("(int?)1", "")]
    [InlineData("p", "public interface IP { int A { get; } }", "IP p")]
    public void WithParameters_UnknownProperties_Silent(string argument, string declarations, string parameter = "int unused")
        => AssertReports($$"""
            using Net.Code.ADONet;
            public static class C
            {
                public static void M(IDb db, {{parameter}}) => db.Sql("SELECT 1 FROM T WHERE x = @x").WithParameters({{argument}}).AsScalar();
            }
            {{declarations}}
            """);

    [Fact]
    public void WithParameters_GenericArgument_Silent()
        => AssertReports("""
            using Net.Code.ADONet;
            public static class C
            {
                public static void M<T>(IDb db, T p) => db.Sql("SELECT 1 FROM T WHERE x = @x").WithParameters(p).AsScalar();
            }
            """);

    [Fact]
    public void PrebuiltParameter_Silent()
        => AssertReports(Body("""db.Sql("SELECT 1 FROM T WHERE x = @x").WithParameter(new Microsoft.Data.SqlClient.SqlParameter("y", 1)).AsScalar();"""));

    [Fact]
    public void NonConstantParameterName_Silent()
        => AssertReports(Body("""var n = "y"; db.Sql("SELECT 1 FROM T WHERE x = @x").WithParameter(n, 1).AsScalar();"""));

    [Fact]
    public void ChainSplitOverStatements_Silent()
        => AssertReports(Body("""var c = db.Sql("DELETE FROM T WHERE Id = @id"); c.WithParameter("x", 1); c.AsNonQuery();"""));

    [Fact]
    public void VariableSql_Silent()
        => AssertReports(Body("""var query = "DELETE FROM T WHERE Id = @id"; db.Sql(query).WithParameter("x", 1).AsNonQuery();"""));

    [Fact]
    public void InterpolatedSql_Silent()
        => AssertReports(Body("""var t = "T"; db.Sql($"DELETE FROM {t} WHERE Id = @id").AsNonQuery();"""));

    [Fact]
    public void OtherBuilderMethodInChain_Silent()
        => AssertReports(Body("""db.Sql("DELETE FROM T WHERE Id = @id").OfType(System.Data.CommandType.Text).AsNonQuery();"""));

    [Fact]
    public void NoExecutionMethod_Silent()
        => AssertReports(Body("""using var c = db.Sql("DELETE FROM T WHERE Id = @id").WithParameter("x", 1);"""));

    [Fact]
    public void TimeoutAndTransaction_AreAllowedInTheChain()
        => AssertReports(Body("""db.Sql("DELETE FROM T WHERE Id = @id").WithTimeout(System.TimeSpan.FromSeconds(1)).InTransaction(null!).AsNonQuery();"""),
            "ADONET003:id");

    [Theory]
    [InlineData("AsNonQuery()")]
    [InlineData("AsScalar()")]
    [InlineData("AsScalar<int>()")]
    [InlineData("AsReader()")]
    [InlineData("AsEnumerable(r => 1)")]
    [InlineData("AsMultiResultSet<P, P>()")]
    [InlineData("AsNonQueryAsync()")]
    [InlineData("AsScalarAsync()")]
    [InlineData("AsScalarAsync<int>()")]
    [InlineData("AsReaderAsync()")]
    [InlineData("AsEnumerableAsync(r => 1)")]
    [InlineData("AsMultiResultSetAsync<P, P>()")]
    [InlineData("AsEnumerable<P>()")]
    [InlineData("Single<P>()")]
    [InlineData("AsEnumerableAsync<P>()")]
    [InlineData("SingleAsync<P>()")]
    public void EveryExecutionMethod_EndsAChain(string execute)
        => AssertReports(Body($$"""_ = db.Sql("SELECT Id, Name FROM T WHERE Id = @id").{{execute}};""", PartialP), "ADONET003:id");

    [Fact]
    public void GeneratedCode_Skipped()
        => AssertReports("""
            // <auto-generated/>
            using Net.Code.ADONet;
            public static class C
            {
                public static void M(IDb db) => db.Sql("DELETE FROM T WHERE Id = @id").AsNonQuery();
            }
            """);

    [Fact]
    public void WithoutTheLibrary_NothingHappens()
    {
        var compilation = CSharpCompilation.Create("NoLibrary",
            [CSharpSyntaxTree.ParseText("public class Db { public Db Sql(string s) => this; } public static class C { public static void M(Db db) => db.Sql(\"@x\"); }")],
            Harness.FrameworkReferences, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        Assert.Empty(Harness.Analyze(compilation));
    }

    // ---- ADONET003 ----

    [Fact]
    public void Adonet003_MissingParameter_ReportedOnce()
        => AssertReports(Body("""db.Sql("SELECT * FROM Person WHERE Age >= @age AND City = @city OR Town = @CITY").WithParameters(new { age = 18 }).AsReader();"""),
            "ADONET003:city");

    [Fact]
    public void Adonet003_ReportedAtTheSqlArgument()
    {
        var source = Body("""db.Sql("DELETE FROM T WHERE Id = @id").AsNonQuery();""");
        var d = Assert.Single(Harness.Run(source));
        Assert.Equal("\"DELETE FROM T WHERE Id = @id\"", d.Location.SourceTree!.ToString().Substring(d.Location.SourceSpan.Start, d.Location.SourceSpan.Length));
        Assert.Equal(DiagnosticSeverity.Warning, d.Severity);
        Assert.Contains("'id'", d.GetMessage());
    }

    [Theory]
    [InlineData("DECLARE @n int = 5; SELECT TOP (@n) * FROM T WHERE Id > @id")]
    [InlineData("EXEC dbo.Archive @before = @id")]
    [InlineData("SELECT @id::int")]
    [InlineData("SELECT @@ROWCOUNT, @id")]
    [InlineData("SELECT a[1:n] FROM T WHERE Id = :id")]
    [InlineData("SELECT '@x', \"@y\", [@z] /* @w */ FROM T WHERE Id = @id -- @v")]
    [InlineData("SET @x := 1; SELECT @x + @id")]
    [InlineData("SELECT Name INTO @name FROM T WHERE Id = @id")]
    public void Adonet003_ExclusionsInTheSpec(string sql)
        => AssertReports(Body($$"""db.Sql({{Literal(sql)}}).WithParameter("id", 1).AsNonQuery();"""));

    [Fact]
    public void Adonet003_AndAdonet004_SilentOnMalformedSql()
        => AssertReports(Body("""db.Sql("SELECT 'unterminated, @x").WithParameter("y", 1).AsNonQuery();"""));

    // ---- ADONET004 ----

    [Fact]
    public void Adonet004_UnusedParameter_ReportedAtTheCall()
    {
        var source = Body("""
            db.Sql("DELETE FROM Person WHERE Id = @id")
                .WithParameter("id", 1)
                .WithParameter("name", "x")
                .AsNonQuery();
            """);
        var d = Assert.Single(Harness.Run(source));
        Assert.Equal("ADONET004", d.Id);
        Assert.Contains("'name'", d.GetMessage());
        Assert.Equal("WithParameter(\"name\", \"x\")", d.Location.SourceTree!.ToString().Substring(d.Location.SourceSpan.Start, d.Location.SourceSpan.Length));
    }

    [Theory]
    [InlineData("SELECT * FROM T WHERE Id = ?")]
    [InlineData("SELECT * FROM T WHERE Id = :1")]
    [InlineData("SELECT * FROM T WHERE Id = $1")]
    public void Adonet004_SilentWithPositionalParameters(string sql)
        => AssertReports(Body($$"""db.Sql({{Literal(sql)}}).WithParameter("id", 1).AsNonQuery();"""));

    // ---- rules from the lexer review ----

    [Fact]
    public void DeclaredVariable_ThatIsAlsoSupplied_NothingReported()
        => AssertReports(Body("""db.Sql("SET @p = @p + 1; SELECT @p").WithParameter("p", 1).AsScalar();"""));

    [Fact]
    public void DeclaredVariable_NotSupplied_NothingReported()
        => AssertReports(Body("""db.Sql("DECLARE @n int; SET @n = 1; SELECT @n").AsScalar();"""));

    [Theory]
    [InlineData("SELECT * FROM T WHERE Id = $id", "$id")]
    [InlineData("SELECT * FROM T WHERE Id = $id", "id")]
    [InlineData("SELECT * FROM T WHERE Id = @id OR Id = $other", "other")]
    public void SqliteDollarParameters_Adonet004Silent(string sql, string name)
        => AssertReports(Body($$"""db.Sql({{Literal(sql)}}).WithParameter("id", 1).WithParameter({{Literal(name)}}, 1).AsNonQuery();"""));

    [Fact]
    public void SqliteDollarParameterSupplied_Adonet003StillRuns()
        => AssertReports(Body("""db.Sql("SELECT * FROM T WHERE Id = @id").WithParameter("$x", 1).AsNonQuery();"""), "ADONET003:id");

    [Theory]
    [InlineData("CREATE PROCEDURE p @a int AS SELECT @a, @b")]
    [InlineData("CREATE OR ALTER PROC p AS SELECT @b")]
    [InlineData("create function f(@a int) returns int as begin return @a + @b end")]
    [InlineData("CREATE TRIGGER tr ON T AFTER INSERT AS SELECT @b")]
    [InlineData("CREATE OR REPLACE FUNCTION f() RETURNS int AS $$ SELECT 1 $$ LANGUAGE sql; SELECT :b")]
    public void RoutineDefinitions_Silent(string sql)
        => AssertReports(Body($$"""db.Sql({{Literal(sql)}}).WithParameter("unused", 1).AsNonQuery();"""));

    [Theory]
    [InlineData("SELECT Id FROM T WHERE Id = @id # see @x")]
    [InlineData("SELECT Id FROM T WHERE Id = @id #see @x")]
    [InlineData("SELECT Id FROM T WHERE Id = @id #\n")]
    public void MySqlHashComment_NoFalsePositive(string sql)
        => AssertReports(Body($$"""db.Sql({{Literal(sql)}}).WithParameter("id", 1).AsNonQuery();"""));

    [Fact]
    public void TsqlTempTable_IsAnalysed()
        => AssertReports(Body("""db.Sql("INSERT INTO #t VALUES (@a)\nSELECT * FROM #t WHERE b = @b").WithParameter("a", 1).AsNonQuery();"""),
            "ADONET003:b");

    [Theory]
    [InlineData(@"SELECT 'a\' @y \'b' FROM T WHERE Id = @id")]
    [InlineData(@"SELECT 'it\'s' FROM T WHERE Id = @id")]
    [InlineData(@"SELECT ""a\"" @y \""b"" FROM T WHERE Id = @id")]
    public void MySqlBackslashEscape_NoFalsePositive(string sql)
        => AssertReports(Body($$"""db.Sql({{Literal(sql)}}).WithParameter("id", 1).AsNonQuery();"""));

    [Theory]
    [InlineData("SELECT q'[it's :p ok's]' FROM dual WHERE Id = :id")]
    [InlineData("SELECT Q'{it's :p}' FROM dual WHERE Id = :id")]
    [InlineData("SELECT nq'<it's :p>' FROM dual WHERE Id = :id")]
    [InlineData("SELECT q'!it's :p!' FROM dual WHERE Id = :id")]
    public void OracleAlternativeQuoting_NoFalsePositive(string sql)
        => AssertReports(Body($$"""db.Sql({{Literal(sql)}}).WithParameter("id", 1).AsNonQuery();"""));

    [Theory]
    [InlineData("SELECT JSON_OBJECT('id':p.Id) FROM Product p WHERE p.Id = @id")]
    [InlineData("SELECT JSON_OBJECT(\"id\":p.Id) FROM Product p WHERE p.Id = @id")]
    public void ColonAfterAQuote_IsNoParameter(string sql)
        => AssertReports(Body($$"""db.Sql({{Literal(sql)}}).WithParameter("id", 1).AsNonQuery();"""));

    [Fact]
    public void OracleAlternativeQuoting_ParametersAfterItAreFound()
        => AssertReports(Body("""db.Sql("SELECT q'[x]' FROM dual WHERE Id = :id").AsNonQuery();"""), "ADONET003:id");

    // ---- ADONET005 ----

    const string Product = """
        [MapFromDataRecord]
        public partial record Product(int Id, string Name, decimal Price);
        """;

    [Fact]
    public void Adonet005_MissingColumn()
    {
        var diagnostics = Harness.Run(Body("""_ = db.Sql("SELECT Id, Name FROM Product").AsEnumerable<Product>();""", Product));
        var d = Assert.Single(diagnostics);
        Assert.Equal("ADONET005", d.Id);
        Assert.Contains("'Price'", d.GetMessage());
        Assert.Contains("'Product'", d.GetMessage());
    }

    [Theory]
    [InlineData("AsEnumerable<Product>()")]
    [InlineData("Single<Product>()")]
    [InlineData("AsEnumerableAsync<Product>()")]
    [InlineData("SingleAsync<Product>()")]
    [InlineData("AsEnumerable(ProductMapper.ToProduct)")]
    [InlineData("AsEnumerableAsync(ProductMapper.ToProduct)")]
    public void Adonet005_EveryTypedRead(string read)
        => AssertReports(Body($$"""_ = db.Sql("SELECT Id, Name FROM Product").{{read}};""", Product), "ADONET005:Price");

    [Theory]
    [InlineData("AsEnumerable(r => r.ToProduct())")]
    [InlineData("AsScalar()")]
    [InlineData("AsMultiResultSet<Product, Product>()")]
    public void Adonet005_OtherReads_Silent(string read)
        => AssertReports(Body($$"""_ = db.Sql("SELECT Id, Name FROM Product").{{read}};""", Product));

    [Theory]
    [InlineData("SELECT p.Id, p.ProductName AS Name, p.Price FROM Product p")]
    [InlineData("SELECT id, NAME, price FROM Product")]
    [InlineData("SELECT DISTINCT TOP (10) Id, Name, Price FROM Product")]
    [InlineData("SELECT * FROM Product")]
    [InlineData("SELECT p.*, 1 AS X FROM Product p")]
    [InlineData("SELECT Id, Name, Price * 2 FROM Product")]
    [InlineData("WITH x AS (SELECT 1 AS a) SELECT Id FROM Product")]
    [InlineData("SELECT Id FROM Product; SELECT Name FROM Product")]
    [InlineData("UPDATE Product SET Price = 1 OUTPUT inserted.Id")]
    [InlineData("SELECT Id, Name #c\n FROM Product")]
    [InlineData("SELECT Id, Name, Price # see c\n FROM Product")]
    [InlineData("SELECT Id, 'it\\'s' AS Name FROM Product")]
    public void Adonet005_Silent(string sql)
        => AssertReports(Body($$"""_ = db.Sql({{Literal(sql)}}).AsEnumerable<Product>();""", Product));

    [Fact]
    public void Adonet005_NamingConvention()
        => AssertReports(Body("""_ = db.Sql("SELECT ORDER_ID FROM ORDERS").AsEnumerable<Order>();""", """
            [MapFromDataRecord(ColumnNamingConvention = NamingConvention.UPPERCASE)]
            public partial class Order { public int OrderId { get; set; } public string CustomerName { get; set; } = ""; }
            """), "ADONET005:CUSTOMER_NAME");

    [Fact]
    public void Adonet005_ColumnAttribute()
        => AssertReports(Body("""_ = db.Sql("SELECT order_id FROM ORDERS").AsEnumerable<Order>();""", """
            [MapFromDataRecord]
            public partial class Order { [System.ComponentModel.DataAnnotations.Schema.Column("order_id")] public int OrderId { get; set; } public int Other { get; set; } }
            """), "ADONET005:Other");

    [Fact]
    public void Adonet005_RecordWithOneProperty()
        => AssertReports(Body("""_ = db.Sql("SELECT Name FROM T").AsEnumerable<Tag>();""", """
            [MapFromDataRecord]
            public partial record Tag(int Id);
            """), "ADONET005:Id");

    [Fact]
    public void Adonet005_HandWrittenMapper_Silent()
        => AssertReports(Body("""_ = db.Sql("SELECT Id FROM T").AsEnumerable<H>();""", """
            public class H : IMapFromDataRecord<H>
            {
                public int Id { get; set; }
                public int Other { get; set; }
                public static H Map(System.Data.IDataRecord record) => new();
                public static System.Collections.Generic.IReadOnlyList<MappedColumn> Columns => [];
            }
            """));

    [Fact]
    public void Adonet005_AndAdonet003_Together()
        => AssertReports(Body("""_ = db.Sql("SELECT Id, Name FROM Product WHERE Id = @id").AsEnumerable<Product>();""", Product),
            "ADONET003:id", "ADONET005:Price");

    // ---- helpers ----

    const string PartialP = """
        [MapFromDataRecord]
        public partial record P(int Id, string Name);
        """;

    static string Body(string statements, string declarations = "") => $$"""
        using Net.Code.ADONet;
        using Net.Code.ADONet.Extensions.SqlClient;
        public static class C
        {
            public static void M(IDb db)
            {
                {{statements}}
            }
        }
        {{declarations}}
        """;

    static string Literal(string s) => SymbolDisplay.FormatLiteral(s, quote: true);

    /// <summary>Asserts the reported diagnostics as "ID:name", in order of ID and name.</summary>
    static void AssertReports(string source, params string[] expected)
    {
        var actual = Harness.Run(source)
            .Select(d => $"{d.Id}:{d.Properties["Name"]}")
            .OrderBy(s => s, StringComparer.Ordinal)
            .ToArray();
        Assert.Equal(expected.OrderBy(s => s, StringComparer.Ordinal).ToArray(), actual);
    }

    internal static class Harness
    {
        static readonly CSharpParseOptions ParseOptions = new(LanguageVersion.Preview);

        public static readonly MetadataReference[] FrameworkReferences = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Where(p => !Path.GetFileName(p).StartsWith("Net.Code.ADONet", StringComparison.OrdinalIgnoreCase))
            .Select(path => (MetadataReference)MetadataReference.CreateFromFile(path))
            .ToArray();

        static readonly MetadataReference[] References = FrameworkReferences
            .Append(MetadataReference.CreateFromFile(typeof(IMapFromDataRecord<>).Assembly.Location))
            .Append(MetadataReference.CreateFromFile(typeof(Microsoft.Data.SqlClient.SqlParameter).Assembly.Location))
            .Append(MetadataReference.CreateFromFile(typeof(System.ComponentModel.DataAnnotations.Schema.ColumnAttribute).Assembly.Location))
            .GroupBy(r => Path.GetFileName(r.Display), StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .ToArray();

        /// <summary>Runs the generator, then the analyzer; asserts that the code compiles.</summary>
        public static ImmutableArray<Diagnostic> Run(string source)
        {
            var compilation = CSharpCompilation.Create(
                "AnalyzerTests_" + Guid.NewGuid().ToString("N"),
                [CSharpSyntaxTree.ParseText(source, ParseOptions)],
                References,
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
            CSharpGeneratorDriver.Create([new MappingGenerator().AsSourceGenerator()], parseOptions: ParseOptions)
                .RunGeneratorsAndUpdateCompilation(compilation, out var output, out _);
            var errors = output.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
            Assert.True(errors.Count == 0, string.Join(Environment.NewLine, errors));
            return Analyze(output);
        }

        public static ImmutableArray<Diagnostic> Analyze(Compilation compilation)
        {
            var diagnostics = compilation
                .WithAnalyzers([new SqlLiteralAnalyzer()])
                .GetAllDiagnosticsAsync().GetAwaiter().GetResult();
            // AD0001: the analyzer threw
            Assert.DoesNotContain(diagnostics, d => d.Id == "AD0001");
            return [.. diagnostics.Where(d => d.Id is "ADONET003" or "ADONET004" or "ADONET005").OrderBy(d => d.Location.SourceSpan.Start)];
        }
    }
}
