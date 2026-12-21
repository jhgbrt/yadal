using System.Threading.Tasks;
using Net.Code.ADONet.SourceGenerators.Sql;

namespace Net.Code.ADONet.SourceGenerators.Tests.Sql;

public class SqlLexerTests
{
    static string[] Parameters(string sql) => SqlText.Parse(sql).Parameters.Select(p => p.Name).ToArray();

    static SqlToken[] Tokens(string sql) => SqlText.Parse(sql).Tokens.ToArray();

    // ---- tokens ----

    [Test]
    public async Task Tokens_SimpleSelect()
    {
        var tokens = Tokens("SELECT a, 1 FROM t");
        await Assert.That(tokens.Select(t => t.Kind)).IsEquivalentTo(new[] { SqlTokenKind.Identifier, SqlTokenKind.Identifier, SqlTokenKind.Operator, SqlTokenKind.Number, SqlTokenKind.Identifier, SqlTokenKind.Identifier }, CollectionOrdering.Matching);
        await Assert.That(tokens.Select(t => t.Text)).IsEquivalentTo(new[] { "SELECT", "a", ",", "1", "FROM", "t" }, CollectionOrdering.Matching);
    }

    [Test]
    public async Task Tokens_PositionsIndexTheSqlString()
    {
        var sql = "SELECT  x";
        var token = Tokens(sql)[1];
        await Assert.That(token.Start).IsEqualTo(8);
        await Assert.That(token.Length).IsEqualTo(1);
        await Assert.That(sql.Substring(token.Start, token.Length)).IsEqualTo("x");
    }

    [Test]
    [Arguments("'it''s @x'", "it's @x")]
    [Arguments("N'@x'", "@x")]
    [Arguments("E'it\\'s @x'", "it\\'s @x")]
    [Arguments("e'a\\\\'", "a\\\\")]
    [Arguments("$$ @x ' $$", " @x ' ")]
    [Arguments("$body$ $$ @x $body$", " $$ @x ")]
    [Arguments("q'[it's @x]'", "it's @x")]
    [Arguments("NQ'<a'b>'", "a'b")]
    [Arguments("q'!it's!'", "it's")]
    public async Task Tokens_StringLiteral(string sql, string value)
    {
        var token = await Assert.That(Tokens(sql)).HasSingleItem();
        await Assert.That(token.Kind).IsEqualTo(SqlTokenKind.String);
        await Assert.That(token.Text).IsEqualTo(sql);
        await Assert.That(token.Value).IsEqualTo(value);
    }

    [Test]
    [Arguments("\"my \"\"col\"\" @x\"", "my \"col\" @x")]
    [Arguments("[my ]]col @x]", "my ]col @x")]
    [Arguments("`my ``col @x`", "my `col @x")]
    public async Task Tokens_QuotedIdentifier(string sql, string value)
    {
        var token = await Assert.That(Tokens(sql)).HasSingleItem();
        await Assert.That(token.Kind).IsEqualTo(SqlTokenKind.QuotedIdentifier);
        await Assert.That(token.Value).IsEqualTo(value);
    }

    [Test]
    [Arguments("-- @x\nSELECT 1")]
    [Arguments("/* @x */ SELECT 1")]
    [Arguments("/* /* @x */ @y */ SELECT 1")]
    public async Task Tokens_CommentsAreSkipped(string sql)
    {
        await Assert.That(Tokens(sql).Select(t => t.Text)).IsEquivalentTo(new[] { "SELECT", "1" }, CollectionOrdering.Matching);
    }

    [Test]
    [Arguments("v$session")]
    [Arguments("#temp")]
    [Arguments("a_b1")]
    public async Task Tokens_IdentifierCharacters(string sql)
    {
        var token = await Assert.That(Tokens(sql)).HasSingleItem();
        await Assert.That(token.Kind).IsEqualTo(SqlTokenKind.Identifier);
        await Assert.That(token.Text).IsEqualTo(sql);
    }

    [Test]
    public async Task Tokens_EAtTheEndOfAnIdentifierIsNotAnEscapeString()
    {
        // 'name' is a plain identifier followed by a normal string, where a backslash is no escape.
        var tokens = Tokens("name'a\\' @x");
        await Assert.That(tokens[0].Kind).IsEqualTo(SqlTokenKind.Identifier);
        await Assert.That(tokens[1].Kind).IsEqualTo(SqlTokenKind.String);
        await Assert.That(tokens[1].Value).IsEqualTo("a\\");
    }

    [Test]
    public async Task Tokens_DoubleColonAndColonEqualsAreSingleOperators()
    {
        await Assert.That(Tokens("a::int := b").Select(t => t.Text)).IsEquivalentTo(new[] { "a", "::", "int", ":=", "b" }, CollectionOrdering.Matching);
    }

    [Test]
    [Arguments("'abc")]
    [Arguments("E'abc\\'")]
    [Arguments("\"abc")]
    [Arguments("[abc")]
    [Arguments("`abc")]
    [Arguments("/* abc")]
    [Arguments("$$ abc")]
    public async Task Unterminated_IsNotWellFormed(string sql)
    {
        await Assert.That(SqlText.Parse(sql).IsWellFormed).IsFalse();
    }

    [Test]
    public async Task WellFormed()
    {
        await Assert.That(SqlText.Parse("SELECT 'a' FROM [t] -- end").IsWellFormed).IsTrue();
    }

    // ---- parameters ----

    [Test]
    public async Task Parameters_AtAndColon()
    {
        await Assert.That(Parameters("SELECT * FROM t WHERE Id = @id AND Name = :name")).IsEquivalentTo(new[] { "id", "name" }, CollectionOrdering.Matching);
    }

    [Test]
    public async Task Parameters_PositionAndPrefix()
    {
        var sql = "WHERE Id = @id OR Id = :id2";
        var p = SqlText.Parse(sql).Parameters;
        await Assert.That(p[0].Prefix).IsEqualTo('@');
        await Assert.That(sql.Substring(p[0].Start, p[0].Length)).IsEqualTo("@id");
        await Assert.That(p[1].Prefix).IsEqualTo(':');
        await Assert.That(sql.Substring(p[1].Start, p[1].Length)).IsEqualTo(":id2");
    }

    [Test]
    public async Task Parameters_EveryOccurrenceIsListed_NamesAreDistinct()
    {
        var sql = SqlText.Parse("WHERE a = @x OR b = @X OR c = @y");
        await Assert.That(sql.Parameters.Select(p => p.Name)).IsEquivalentTo(new[] { "x", "X", "y" }, CollectionOrdering.Matching);
        await Assert.That(sql.ParameterNames).IsEquivalentTo(new[] { "x", "y" }, CollectionOrdering.Matching);
    }

    [Test]
    [Arguments("SELECT '@x', ':y'")]
    [Arguments("SELECT 'it''s @x'")]
    [Arguments("SELECT E'it\\'s @x'")]
    [Arguments("SELECT $$ @x $$")]
    [Arguments("SELECT $tag$ :x $tag$")]
    [Arguments("SELECT \"@x\"")]
    [Arguments("SELECT [@x]")]
    [Arguments("SELECT `@x`")]
    [Arguments("SELECT 1 -- @x")]
    [Arguments("SELECT 1 /* :x */")]
    [Arguments("SELECT @@ROWCOUNT, @@identity")]
    [Arguments("SELECT a::int")]
    [Arguments("SELECT a := 1")]
    [Arguments("SELECT arr[1:n] FROM t")]
    [Arguments("SELECT arr[lo:hi] FROM t")]
    [Arguments("SELECT f(a):x")]
    [Arguments("SELECT '10' || 10:30")]
    [Arguments("SELECT @ 5, a @> b")]
    [Arguments("SELECT :1")]
    [Arguments("SELECT $1")]
    public async Task Parameters_NoneIn(string sql)
    {
        await Assert.That(Parameters(sql)).IsEmpty();
    }

    [Test]
    [Arguments("SELECT @v::int", "v")]
    [Arguments("SELECT :v::int", "v")]
    [Arguments("SELECT arr[@i] FROM t", "i")]
    [Arguments("SELECT arr[@lo:@hi] FROM t", "lo|hi")]
    [Arguments("SELECT [col] FROM t WHERE x = @x", "x")]
    [Arguments("SELECT t.[col] FROM [dbo].[t] WHERE x = @x", "x")]
    [Arguments("WHERE (a = :a)", "a")]
    [Arguments("WHERE a=:a", "a")]
    [Arguments("VALUES (@a,@b)", "a|b")]
    public async Task Parameters_Found(string sql, string expected)
    {
        await Assert.That(Parameters(sql)).IsEquivalentTo(expected.Split('|'), CollectionOrdering.Matching);
    }

    [Test]
    public async Task Parameters_DeclaredVariablesAreExcludedEverywhere()
    {
        var sql = SqlText.Parse("DECLARE @n int = 5; SELECT TOP (@n) * FROM T WHERE Id > @id");
        await Assert.That(sql.ParameterNames).IsEquivalentTo(new[] { "id" }, CollectionOrdering.Matching);
        await Assert.That(sql.DeclaredVariables).Contains("n");
        await Assert.That(sql.DeclaredVariables).Contains("N"); // case-insensitive
    }

    [Test]
    public async Task Parameters_DeclareList()
    {
        var sql = SqlText.Parse("DECLARE @a int = @p, @b int = 2, @t TABLE (x int, y int); SELECT @a, @b, @q");
        await Assert.That(sql.ParameterNames).IsEquivalentTo(new[] { "p", "q" }, CollectionOrdering.Matching);
        await Assert.That(sql.DeclaredVariables.OrderBy(x => x, StringComparer.Ordinal)).IsEquivalentTo(new[] { "a", "b", "t" }, CollectionOrdering.Matching);
    }

    [Test]
    public async Task Parameters_DeclareEndsAtNextStatementWithoutSemicolon()
    {
        var sql = SqlText.Parse("DECLARE @n int = 5 SELECT a, @x FROM t");
        await Assert.That(sql.ParameterNames).IsEquivalentTo(new[] { "x" }, CollectionOrdering.Matching);
    }

    [Test]
    [Arguments("SET @x = 1; SELECT @x, @p", "x")]
    [Arguments("SET @x = 1, @y = 2; SELECT @x + @y + @p", "x|y")]
    [Arguments("SELECT @x := 1, @p", "x")]
    [Arguments("SELECT a INTO @x FROM t WHERE b = @p; SELECT @x", "x")]
    [Arguments("SELECT a, b INTO @x, @y FROM t WHERE c = @p", "x|y")]
    [Arguments("FETCH NEXT FROM c INTO @x, @y; SELECT @p", "x|y")]
    public async Task Parameters_AssignedVariablesAreExcluded(string sql, string declared)
    {
        var text = SqlText.Parse(sql);
        await Assert.That(text.ParameterNames).IsEquivalentTo(new[] { "p" }, CollectionOrdering.Matching);
        await Assert.That(text.DeclaredVariables.OrderBy(x => x, StringComparer.Ordinal)).IsEquivalentTo(declared.Split('|'), CollectionOrdering.Matching);
    }

    [Test]
    public async Task Parameters_UpdateSetColumnIsNotAVariable()
    {
        var sql = SqlText.Parse("UPDATE t SET a = @a, b = @b WHERE id = @id");
        await Assert.That(sql.ParameterNames).IsEquivalentTo(new[] { "a", "b", "id" }, CollectionOrdering.Matching);
        await Assert.That(sql.DeclaredVariables).IsEmpty();
    }

    [Test]
    public async Task Parameters_InsertIntoTableIsNotAVariable()
    {
        await Assert.That(Parameters("INSERT INTO t (a) VALUES (@a)")).IsEquivalentTo(new[] { "a" }, CollectionOrdering.Matching);
    }

    [Test]
    [Arguments("EXEC dbo.Archive @before = @cutoff", "cutoff")]
    [Arguments("EXECUTE dbo.Archive @before=@cutoff, @other = 1", "cutoff")]
    [Arguments("exec p @a = @b; SELECT @a", "b|a")]
    [Arguments("DECLARE @r int EXEC @r = p @a = @b", "b")]
    [Arguments("INSERT INTO t EXEC p @a = @b", "b")]
    [Arguments("EXEC p @a", "a")]
    public async Task Parameters_NamedProcedureArgumentsAreExcluded(string sql, string expected)
    {
        await Assert.That(SqlText.Parse(sql).ParameterNames).IsEquivalentTo(expected.Split('|'), CollectionOrdering.Matching);
    }

    [Test]
    public async Task Parameters_EqualsOutsideExecIsAParameter()
    {
        await Assert.That(Parameters("SELECT 1 WHERE @x = 1")).IsEquivalentTo(new[] { "x" }, CollectionOrdering.Matching);
    }

    // ---- positional markers ----

    [Test]
    [Arguments("SELECT * FROM t WHERE a = ?")]
    [Arguments("SELECT * FROM t WHERE a = :1")]
    [Arguments("SELECT * FROM t WHERE a = $1")]
    public async Task PositionalMarker_Found(string sql)
    {
        await Assert.That(SqlText.Parse(sql).HasPositionalParameters).IsTrue();
    }

    [Test]
    [Arguments("SELECT '?' FROM t")]
    [Arguments("SELECT \"?\" FROM t")]
    [Arguments("SELECT [?] FROM t")]
    [Arguments("SELECT 1 -- ?")]
    [Arguments("SELECT 1 /* ? */")]
    [Arguments("SELECT @a")]
    public async Task PositionalMarker_NotFound(string sql)
    {
        await Assert.That(SqlText.Parse(sql).HasPositionalParameters).IsFalse();
    }

    // ---- statements ----

    [Test]
    [Arguments("SELECT 1", 1)]
    [Arguments("SELECT 1;", 1)]
    [Arguments("SELECT 1; -- done\n ;", 1)]
    [Arguments("SELECT ';'", 1)]
    [Arguments("DELETE FROM t; SELECT 1", 2)]
    [Arguments("", 0)]
    [Arguments("-- nothing", 0)]
    public async Task StatementCount(string sql, int expected)
    {
        await Assert.That(SqlText.Parse(sql).StatementCount).IsEqualTo(expected);
    }
}
