using Net.Code.ADONet.SourceGenerators.Sql;

namespace Net.Code.ADONet.SourceGenerators.Tests.Sql;

public class SqlLexerTests
{
    static string[] Parameters(string sql) => SqlText.Parse(sql).Parameters.Select(p => p.Name).ToArray();

    static SqlToken[] Tokens(string sql) => SqlText.Parse(sql).Tokens.ToArray();

    // ---- tokens ----

    [Fact]
    public void Tokens_SimpleSelect()
    {
        var tokens = Tokens("SELECT a, 1 FROM t");
        Assert.Equal(
            new[] { SqlTokenKind.Identifier, SqlTokenKind.Identifier, SqlTokenKind.Operator, SqlTokenKind.Number, SqlTokenKind.Identifier, SqlTokenKind.Identifier },
            tokens.Select(t => t.Kind));
        Assert.Equal(new[] { "SELECT", "a", ",", "1", "FROM", "t" }, tokens.Select(t => t.Text));
    }

    [Fact]
    public void Tokens_PositionsIndexTheSqlString()
    {
        var sql = "SELECT  x";
        var token = Tokens(sql)[1];
        Assert.Equal(8, token.Start);
        Assert.Equal(1, token.Length);
        Assert.Equal("x", sql.Substring(token.Start, token.Length));
    }

    [Theory]
    [InlineData("'it''s @x'", "it's @x")]
    [InlineData("N'@x'", "@x")]
    [InlineData("E'it\\'s @x'", "it\\'s @x")]
    [InlineData("e'a\\\\'", "a\\\\")]
    [InlineData("$$ @x ' $$", " @x ' ")]
    [InlineData("$body$ $$ @x $body$", " $$ @x ")]
    [InlineData("q'[it's @x]'", "it's @x")]
    [InlineData("NQ'<a'b>'", "a'b")]
    [InlineData("q'!it's!'", "it's")]
    public void Tokens_StringLiteral(string sql, string value)
    {
        var token = Assert.Single(Tokens(sql));
        Assert.Equal(SqlTokenKind.String, token.Kind);
        Assert.Equal(sql, token.Text);
        Assert.Equal(value, token.Value);
    }

    [Theory]
    [InlineData("\"my \"\"col\"\" @x\"", "my \"col\" @x")]
    [InlineData("[my ]]col @x]", "my ]col @x")]
    [InlineData("`my ``col @x`", "my `col @x")]
    public void Tokens_QuotedIdentifier(string sql, string value)
    {
        var token = Assert.Single(Tokens(sql));
        Assert.Equal(SqlTokenKind.QuotedIdentifier, token.Kind);
        Assert.Equal(value, token.Value);
    }

    [Theory]
    [InlineData("-- @x\nSELECT 1")]
    [InlineData("/* @x */ SELECT 1")]
    [InlineData("/* /* @x */ @y */ SELECT 1")]
    public void Tokens_CommentsAreSkipped(string sql)
    {
        Assert.Equal(new[] { "SELECT", "1" }, Tokens(sql).Select(t => t.Text));
    }

    [Theory]
    [InlineData("v$session")]
    [InlineData("#temp")]
    [InlineData("a_b1")]
    public void Tokens_IdentifierCharacters(string sql)
    {
        var token = Assert.Single(Tokens(sql));
        Assert.Equal(SqlTokenKind.Identifier, token.Kind);
        Assert.Equal(sql, token.Text);
    }

    [Fact]
    public void Tokens_EAtTheEndOfAnIdentifierIsNotAnEscapeString()
    {
        // 'name' is a plain identifier followed by a normal string, where a backslash is no escape.
        var tokens = Tokens("name'a\\' @x");
        Assert.Equal(SqlTokenKind.Identifier, tokens[0].Kind);
        Assert.Equal(SqlTokenKind.String, tokens[1].Kind);
        Assert.Equal("a\\", tokens[1].Value);
    }

    [Fact]
    public void Tokens_DoubleColonAndColonEqualsAreSingleOperators()
    {
        Assert.Equal(new[] { "a", "::", "int", ":=", "b" }, Tokens("a::int := b").Select(t => t.Text));
    }

    [Theory]
    [InlineData("'abc")]
    [InlineData("E'abc\\'")]
    [InlineData("\"abc")]
    [InlineData("[abc")]
    [InlineData("`abc")]
    [InlineData("/* abc")]
    [InlineData("$$ abc")]
    public void Unterminated_IsNotWellFormed(string sql)
    {
        Assert.False(SqlText.Parse(sql).IsWellFormed);
    }

    [Fact]
    public void WellFormed()
    {
        Assert.True(SqlText.Parse("SELECT 'a' FROM [t] -- end").IsWellFormed);
    }

    // ---- parameters ----

    [Fact]
    public void Parameters_AtAndColon()
    {
        Assert.Equal(new[] { "id", "name" }, Parameters("SELECT * FROM t WHERE Id = @id AND Name = :name"));
    }

    [Fact]
    public void Parameters_PositionAndPrefix()
    {
        var sql = "WHERE Id = @id OR Id = :id2";
        var p = SqlText.Parse(sql).Parameters;
        Assert.Equal('@', p[0].Prefix);
        Assert.Equal("@id", sql.Substring(p[0].Start, p[0].Length));
        Assert.Equal(':', p[1].Prefix);
        Assert.Equal(":id2", sql.Substring(p[1].Start, p[1].Length));
    }

    [Fact]
    public void Parameters_EveryOccurrenceIsListed_NamesAreDistinct()
    {
        var sql = SqlText.Parse("WHERE a = @x OR b = @X OR c = @y");
        Assert.Equal(new[] { "x", "X", "y" }, sql.Parameters.Select(p => p.Name));
        Assert.Equal(new[] { "x", "y" }, sql.ParameterNames);
    }

    [Theory]
    [InlineData("SELECT '@x', ':y'")]
    [InlineData("SELECT 'it''s @x'")]
    [InlineData("SELECT E'it\\'s @x'")]
    [InlineData("SELECT $$ @x $$")]
    [InlineData("SELECT $tag$ :x $tag$")]
    [InlineData("SELECT \"@x\"")]
    [InlineData("SELECT [@x]")]
    [InlineData("SELECT `@x`")]
    [InlineData("SELECT 1 -- @x")]
    [InlineData("SELECT 1 /* :x */")]
    [InlineData("SELECT @@ROWCOUNT, @@identity")]
    [InlineData("SELECT a::int")]
    [InlineData("SELECT a := 1")]
    [InlineData("SELECT arr[1:n] FROM t")]
    [InlineData("SELECT arr[lo:hi] FROM t")]
    [InlineData("SELECT f(a):x")]
    [InlineData("SELECT '10' || 10:30")]
    [InlineData("SELECT @ 5, a @> b")]
    [InlineData("SELECT :1")]
    [InlineData("SELECT $1")]
    public void Parameters_NoneIn(string sql)
    {
        Assert.Empty(Parameters(sql));
    }

    [Theory]
    [InlineData("SELECT @v::int", "v")]
    [InlineData("SELECT :v::int", "v")]
    [InlineData("SELECT arr[@i] FROM t", "i")]
    [InlineData("SELECT arr[@lo:@hi] FROM t", "lo|hi")]
    [InlineData("SELECT [col] FROM t WHERE x = @x", "x")]
    [InlineData("SELECT t.[col] FROM [dbo].[t] WHERE x = @x", "x")]
    [InlineData("WHERE (a = :a)", "a")]
    [InlineData("WHERE a=:a", "a")]
    [InlineData("VALUES (@a,@b)", "a|b")]
    public void Parameters_Found(string sql, string expected)
    {
        Assert.Equal(expected.Split('|'), Parameters(sql));
    }

    [Fact]
    public void Parameters_DeclaredVariablesAreExcludedEverywhere()
    {
        var sql = SqlText.Parse("DECLARE @n int = 5; SELECT TOP (@n) * FROM T WHERE Id > @id");
        Assert.Equal(new[] { "id" }, sql.ParameterNames);
        Assert.Contains("n", sql.DeclaredVariables);
        Assert.Contains("N", sql.DeclaredVariables); // case-insensitive
    }

    [Fact]
    public void Parameters_DeclareList()
    {
        var sql = SqlText.Parse("DECLARE @a int = @p, @b int = 2, @t TABLE (x int, y int); SELECT @a, @b, @q");
        Assert.Equal(new[] { "p", "q" }, sql.ParameterNames);
        Assert.Equal(new[] { "a", "b", "t" }, sql.DeclaredVariables.OrderBy(x => x, StringComparer.Ordinal));
    }

    [Fact]
    public void Parameters_DeclareEndsAtNextStatementWithoutSemicolon()
    {
        var sql = SqlText.Parse("DECLARE @n int = 5 SELECT a, @x FROM t");
        Assert.Equal(new[] { "x" }, sql.ParameterNames);
    }

    [Theory]
    [InlineData("SET @x = 1; SELECT @x, @p", "x")]
    [InlineData("SET @x = 1, @y = 2; SELECT @x + @y + @p", "x|y")]
    [InlineData("SELECT @x := 1, @p", "x")]
    [InlineData("SELECT a INTO @x FROM t WHERE b = @p; SELECT @x", "x")]
    [InlineData("SELECT a, b INTO @x, @y FROM t WHERE c = @p", "x|y")]
    [InlineData("FETCH NEXT FROM c INTO @x, @y; SELECT @p", "x|y")]
    public void Parameters_AssignedVariablesAreExcluded(string sql, string declared)
    {
        var text = SqlText.Parse(sql);
        Assert.Equal(new[] { "p" }, text.ParameterNames);
        Assert.Equal(declared.Split('|'), text.DeclaredVariables.OrderBy(x => x, StringComparer.Ordinal));
    }

    [Fact]
    public void Parameters_UpdateSetColumnIsNotAVariable()
    {
        var sql = SqlText.Parse("UPDATE t SET a = @a, b = @b WHERE id = @id");
        Assert.Equal(new[] { "a", "b", "id" }, sql.ParameterNames);
        Assert.Empty(sql.DeclaredVariables);
    }

    [Fact]
    public void Parameters_InsertIntoTableIsNotAVariable()
    {
        Assert.Equal(new[] { "a" }, Parameters("INSERT INTO t (a) VALUES (@a)"));
    }

    [Theory]
    [InlineData("EXEC dbo.Archive @before = @cutoff", "cutoff")]
    [InlineData("EXECUTE dbo.Archive @before=@cutoff, @other = 1", "cutoff")]
    [InlineData("exec p @a = @b; SELECT @a", "b|a")]
    [InlineData("DECLARE @r int EXEC @r = p @a = @b", "b")]
    [InlineData("INSERT INTO t EXEC p @a = @b", "b")]
    [InlineData("EXEC p @a", "a")]
    public void Parameters_NamedProcedureArgumentsAreExcluded(string sql, string expected)
    {
        Assert.Equal(expected.Split('|'), SqlText.Parse(sql).ParameterNames);
    }

    [Fact]
    public void Parameters_EqualsOutsideExecIsAParameter()
    {
        Assert.Equal(new[] { "x" }, Parameters("SELECT 1 WHERE @x = 1"));
    }

    // ---- positional markers ----

    [Theory]
    [InlineData("SELECT * FROM t WHERE a = ?")]
    [InlineData("SELECT * FROM t WHERE a = :1")]
    [InlineData("SELECT * FROM t WHERE a = $1")]
    public void PositionalMarker_Found(string sql)
    {
        Assert.True(SqlText.Parse(sql).HasPositionalParameters);
    }

    [Theory]
    [InlineData("SELECT '?' FROM t")]
    [InlineData("SELECT \"?\" FROM t")]
    [InlineData("SELECT [?] FROM t")]
    [InlineData("SELECT 1 -- ?")]
    [InlineData("SELECT 1 /* ? */")]
    [InlineData("SELECT @a")]
    public void PositionalMarker_NotFound(string sql)
    {
        Assert.False(SqlText.Parse(sql).HasPositionalParameters);
    }

    // ---- statements ----

    [Theory]
    [InlineData("SELECT 1", 1)]
    [InlineData("SELECT 1;", 1)]
    [InlineData("SELECT 1; -- done\n ;", 1)]
    [InlineData("SELECT ';'", 1)]
    [InlineData("DELETE FROM t; SELECT 1", 2)]
    [InlineData("", 0)]
    [InlineData("-- nothing", 0)]
    public void StatementCount(string sql, int expected)
    {
        Assert.Equal(expected, SqlText.Parse(sql).StatementCount);
    }
}
