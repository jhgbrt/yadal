using System.Threading.Tasks;
using Net.Code.ADONet.SourceGenerators.Sql;

namespace Net.Code.ADONet.SourceGenerators.Tests.Sql;

public class SelectListTests
{
    static SelectList Get(string sql) => SqlText.Parse(sql).GetSelectList();

    [Test]
    [Arguments("SELECT Id, Name FROM Product", "Id|Name")]
    [Arguments("select Id, Name from Product", "Id|Name")]
    [Arguments("SELECT Id, Name", "Id|Name")]
    [Arguments("SELECT Id, Name;", "Id|Name")]
    [Arguments("SELECT Id FROM t; -- trailing comment", "Id")]
    [Arguments("SELECT DISTINCT Id, Name FROM t", "Id|Name")]
    [Arguments("SELECT ALL Id FROM t", "Id")]
    [Arguments("SELECT DISTINCT ON (a, b) a, b FROM t", "a|b")]
    [Arguments("SELECT TOP 10 Id FROM t", "Id")]
    [Arguments("SELECT TOP (10) Id FROM t", "Id")]
    [Arguments("SELECT TOP (@n) Id FROM t", "Id")]
    [Arguments("SELECT TOP 10 PERCENT Id FROM t", "Id")]
    [Arguments("SELECT TOP (10) WITH TIES Id FROM t ORDER BY Id", "Id")]
    [Arguments("SELECT DISTINCT TOP 5 Id FROM t", "Id")]
    [Arguments("SELECT p.Id, p.ProductName AS Name, p.Price FROM Product p", "Id|Name|Price")]
    [Arguments("SELECT dbo.p.Id FROM dbo.p", "Id")]
    [Arguments("SELECT p.ProductName Name FROM Product p", "Name")]
    [Arguments("SELECT COUNT(*) AS n, MAX(x) m FROM t", "n|m")]
    [Arguments("SELECT price * qty AS total FROM t", "total")]
    [Arguments("SELECT a + b c FROM t", "c")]
    [Arguments("SELECT 1 AS one, 'x' two, @p three", "one|two|three")]
    [Arguments("SELECT [p].[Id], \"Na\"\"me\", `x` FROM t", "Id|Na\"me|x")]
    [Arguments("SELECT a AS [My Name], b AS \"Other\", c AS 'Third' FROM t", "My Name|Other|Third")]
    [Arguments("SELECT CASE WHEN a > 1 THEN 1 ELSE 0 END AS flag FROM t", "flag")]
    [Arguments("SELECT CASE WHEN a > 1 THEN 1 ELSE 0 END flag FROM t", "flag")]
    [Arguments("SELECT (SELECT MAX(x) FROM u WHERE u.a = t.a) AS mx, t.b FROM t", "mx|b")]
    [Arguments("SELECT f(g(a, b), (c)) AS v, d FROM t", "v|d")]
    [Arguments("SELECT EXTRACT(YEAR FROM d) AS y, TRIM(BOTH ' ' FROM n) AS n FROM t", "y|n")]
    [Arguments("SELECT a FROM t WHERE b IN (SELECT b FROM u); ", "a")]
    [Arguments("SELECT a FROM t UNION ALL SELECT b FROM u", "a")]
    [Arguments("SELECT a UNION SELECT b", "a")]
    [Arguments("SELECT a INTO #tmp FROM t", "a")]
    [Arguments("SELECT a, b FROM t ORDER BY a", "a|b")]
    [Arguments("SELECT a, b WHERE 1 = 1", "a|b")]
    [Arguments("SELECT arr[1] AS first FROM t", "first")]
    [Arguments("SELECT a::double precision AS x, b::int AS y FROM t", "x|y")]
    public async Task Names(string sql, string expected)
    {
        var list = Get(sql);
        await Assert.That(list.Status).IsEqualTo(SelectListStatus.Ok);
        await Assert.That(list.IsKnown).IsTrue();
        await Assert.That(list.Columns).IsEquivalentTo(expected.Split('|'), CollectionOrdering.Matching);
    }

    [Test]
    [Arguments("WITH c AS (SELECT a FROM t) SELECT a FROM c", nameof(SelectListStatus.CommonTableExpression))]
    [Arguments("SELECT * FROM t", nameof(SelectListStatus.Star))]
    [Arguments("SELECT a, * FROM t", nameof(SelectListStatus.Star))]
    [Arguments("SELECT t.* FROM t", nameof(SelectListStatus.Star))]
    [Arguments("SELECT a, dbo.t.* FROM t", nameof(SelectListStatus.Star))]
    [Arguments("SELECT [t].* FROM t", nameof(SelectListStatus.Star))]
    [Arguments("SELECT COUNT(*) FROM t", nameof(SelectListStatus.UnnamedItem))]
    [Arguments("SELECT a + b FROM t", nameof(SelectListStatus.UnnamedItem))]
    [Arguments("SELECT 1", nameof(SelectListStatus.UnnamedItem))]
    [Arguments("SELECT 'x'", nameof(SelectListStatus.UnnamedItem))]
    [Arguments("SELECT @p", nameof(SelectListStatus.UnnamedItem))]
    [Arguments("SELECT NULL", nameof(SelectListStatus.UnnamedItem))]
    [Arguments("SELECT a, (b) FROM t", nameof(SelectListStatus.UnnamedItem))]
    [Arguments("SELECT Name = p.ProductName FROM p", nameof(SelectListStatus.UnnamedItem))]
    [Arguments("SELECT CASE WHEN a > 1 THEN 1 ELSE 0 END FROM t", nameof(SelectListStatus.UnnamedItem))]
    [Arguments("SELECT a COLLATE Latin1_General_CI_AS FROM t", nameof(SelectListStatus.UnnamedItem))]
    [Arguments("SELECT a::int FROM t", nameof(SelectListStatus.UnnamedItem))]
    [Arguments("SELECT a::double precision FROM t", nameof(SelectListStatus.UnnamedItem))]
    [Arguments("SELECT a::character varying FROM t", nameof(SelectListStatus.UnnamedItem))]
    [Arguments("SELECT b::int y FROM t", nameof(SelectListStatus.UnnamedItem))]
    [Arguments("SELECT a IS NULL FROM t", nameof(SelectListStatus.UnnamedItem))]
    [Arguments("SELECT a, FROM t", nameof(SelectListStatus.UnnamedItem))]
    [Arguments("SELECT a AS FROM t", nameof(SelectListStatus.UnnamedItem))]
    [Arguments("SELECT FROM t", nameof(SelectListStatus.UnnamedItem))]
    [Arguments("SELECT a FROM t; SELECT b FROM u", nameof(SelectListStatus.MultipleStatements))]
    [Arguments("SELECT a FROM t SELECT b FROM u", nameof(SelectListStatus.MultipleStatements))]
    [Arguments("DELETE FROM t", nameof(SelectListStatus.NotSelect))]
    [Arguments("(SELECT a FROM t)", nameof(SelectListStatus.NotSelect))]
    [Arguments("EXEC p", nameof(SelectListStatus.NotSelect))]
    [Arguments("", nameof(SelectListStatus.NotSelect))]
    [Arguments("SELECT 'a FROM t", nameof(SelectListStatus.Malformed))]
    public async Task BailOuts(string sql, string expected)
    {
        var list = Get(sql);
        await Assert.That(list.Status.ToString()).IsEqualTo(expected);
        await Assert.That(list.IsKnown).IsFalse();
        await Assert.That(list.Columns).IsEmpty();
    }
}
