using Net.Code.ADONet.SourceGenerators.Sql;

namespace Net.Code.ADONet.SourceGenerators.Tests.Sql;

public class SelectListTests
{
    static SelectList Get(string sql) => SqlText.Parse(sql).GetSelectList();

    [Theory]
    [InlineData("SELECT Id, Name FROM Product", "Id|Name")]
    [InlineData("select Id, Name from Product", "Id|Name")]
    [InlineData("SELECT Id, Name", "Id|Name")]
    [InlineData("SELECT Id, Name;", "Id|Name")]
    [InlineData("SELECT Id FROM t; -- trailing comment", "Id")]
    [InlineData("SELECT DISTINCT Id, Name FROM t", "Id|Name")]
    [InlineData("SELECT ALL Id FROM t", "Id")]
    [InlineData("SELECT DISTINCT ON (a, b) a, b FROM t", "a|b")]
    [InlineData("SELECT TOP 10 Id FROM t", "Id")]
    [InlineData("SELECT TOP (10) Id FROM t", "Id")]
    [InlineData("SELECT TOP (@n) Id FROM t", "Id")]
    [InlineData("SELECT TOP 10 PERCENT Id FROM t", "Id")]
    [InlineData("SELECT TOP (10) WITH TIES Id FROM t ORDER BY Id", "Id")]
    [InlineData("SELECT DISTINCT TOP 5 Id FROM t", "Id")]
    [InlineData("SELECT p.Id, p.ProductName AS Name, p.Price FROM Product p", "Id|Name|Price")]
    [InlineData("SELECT dbo.p.Id FROM dbo.p", "Id")]
    [InlineData("SELECT p.ProductName Name FROM Product p", "Name")]
    [InlineData("SELECT COUNT(*) AS n, MAX(x) m FROM t", "n|m")]
    [InlineData("SELECT price * qty AS total FROM t", "total")]
    [InlineData("SELECT a + b c FROM t", "c")]
    [InlineData("SELECT 1 AS one, 'x' two, @p three", "one|two|three")]
    [InlineData("SELECT [p].[Id], \"Na\"\"me\", `x` FROM t", "Id|Na\"me|x")]
    [InlineData("SELECT a AS [My Name], b AS \"Other\", c AS 'Third' FROM t", "My Name|Other|Third")]
    [InlineData("SELECT CASE WHEN a > 1 THEN 1 ELSE 0 END AS flag FROM t", "flag")]
    [InlineData("SELECT CASE WHEN a > 1 THEN 1 ELSE 0 END flag FROM t", "flag")]
    [InlineData("SELECT (SELECT MAX(x) FROM u WHERE u.a = t.a) AS mx, t.b FROM t", "mx|b")]
    [InlineData("SELECT f(g(a, b), (c)) AS v, d FROM t", "v|d")]
    [InlineData("SELECT EXTRACT(YEAR FROM d) AS y, TRIM(BOTH ' ' FROM n) AS n FROM t", "y|n")]
    [InlineData("SELECT a FROM t WHERE b IN (SELECT b FROM u); ", "a")]
    [InlineData("SELECT a FROM t UNION ALL SELECT b FROM u", "a")]
    [InlineData("SELECT a UNION SELECT b", "a")]
    [InlineData("SELECT a INTO #tmp FROM t", "a")]
    [InlineData("SELECT a, b FROM t ORDER BY a", "a|b")]
    [InlineData("SELECT a, b WHERE 1 = 1", "a|b")]
    [InlineData("SELECT arr[1] AS first FROM t", "first")]
    [InlineData("SELECT a::double precision AS x, b::int AS y FROM t", "x|y")]
    public void Names(string sql, string expected)
    {
        var list = Get(sql);
        Assert.Equal(SelectListStatus.Ok, list.Status);
        Assert.True(list.IsKnown);
        Assert.Equal(expected.Split('|'), list.Columns);
    }

    [Theory]
    [InlineData("WITH c AS (SELECT a FROM t) SELECT a FROM c", nameof(SelectListStatus.CommonTableExpression))]
    [InlineData("SELECT * FROM t", nameof(SelectListStatus.Star))]
    [InlineData("SELECT a, * FROM t", nameof(SelectListStatus.Star))]
    [InlineData("SELECT t.* FROM t", nameof(SelectListStatus.Star))]
    [InlineData("SELECT a, dbo.t.* FROM t", nameof(SelectListStatus.Star))]
    [InlineData("SELECT [t].* FROM t", nameof(SelectListStatus.Star))]
    [InlineData("SELECT COUNT(*) FROM t", nameof(SelectListStatus.UnnamedItem))]
    [InlineData("SELECT a + b FROM t", nameof(SelectListStatus.UnnamedItem))]
    [InlineData("SELECT 1", nameof(SelectListStatus.UnnamedItem))]
    [InlineData("SELECT 'x'", nameof(SelectListStatus.UnnamedItem))]
    [InlineData("SELECT @p", nameof(SelectListStatus.UnnamedItem))]
    [InlineData("SELECT NULL", nameof(SelectListStatus.UnnamedItem))]
    [InlineData("SELECT a, (b) FROM t", nameof(SelectListStatus.UnnamedItem))]
    [InlineData("SELECT Name = p.ProductName FROM p", nameof(SelectListStatus.UnnamedItem))]
    [InlineData("SELECT CASE WHEN a > 1 THEN 1 ELSE 0 END FROM t", nameof(SelectListStatus.UnnamedItem))]
    [InlineData("SELECT a COLLATE Latin1_General_CI_AS FROM t", nameof(SelectListStatus.UnnamedItem))]
    [InlineData("SELECT a::int FROM t", nameof(SelectListStatus.UnnamedItem))]
    [InlineData("SELECT a::double precision FROM t", nameof(SelectListStatus.UnnamedItem))]
    [InlineData("SELECT a::character varying FROM t", nameof(SelectListStatus.UnnamedItem))]
    [InlineData("SELECT b::int y FROM t", nameof(SelectListStatus.UnnamedItem))]
    [InlineData("SELECT a IS NULL FROM t", nameof(SelectListStatus.UnnamedItem))]
    [InlineData("SELECT a, FROM t", nameof(SelectListStatus.UnnamedItem))]
    [InlineData("SELECT a AS FROM t", nameof(SelectListStatus.UnnamedItem))]
    [InlineData("SELECT FROM t", nameof(SelectListStatus.UnnamedItem))]
    [InlineData("SELECT a FROM t; SELECT b FROM u", nameof(SelectListStatus.MultipleStatements))]
    [InlineData("SELECT a FROM t SELECT b FROM u", nameof(SelectListStatus.MultipleStatements))]
    [InlineData("DELETE FROM t", nameof(SelectListStatus.NotSelect))]
    [InlineData("(SELECT a FROM t)", nameof(SelectListStatus.NotSelect))]
    [InlineData("EXEC p", nameof(SelectListStatus.NotSelect))]
    [InlineData("", nameof(SelectListStatus.NotSelect))]
    [InlineData("SELECT 'a FROM t", nameof(SelectListStatus.Malformed))]
    public void BailOuts(string sql, string expected)
    {
        var list = Get(sql);
        Assert.Equal(expected, list.Status.ToString());
        Assert.False(list.IsKnown);
        Assert.Empty(list.Columns);
    }
}
