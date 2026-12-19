using System.Collections.Immutable;

namespace Net.Code.ADONet.SourceGenerators.Sql;

internal enum SelectListStatus
{
    /// <summary>Every select item has a name; see <see cref="SelectList.Columns"/>.</summary>
    Ok,
    /// <summary>The SQL has an unterminated string, quoted identifier or comment.</summary>
    Malformed,
    /// <summary>The first statement does not start with <c>SELECT</c> (or the SQL is empty).</summary>
    NotSelect,
    /// <summary>The statement starts with <c>WITH</c>.</summary>
    CommonTableExpression,
    /// <summary>More than one statement: a second statement after <c>;</c>, or a second top-level <c>SELECT</c>
    /// that does not follow a set operator.</summary>
    MultipleStatements,
    /// <summary>A select item is <c>*</c> or <c>alias.*</c>.</summary>
    Star,
    /// <summary>A select item has no name that can be determined (an expression without alias), or the list is empty.</summary>
    UnnamedItem,
}

/// <summary>
/// The column names of the select list of a single <c>SELECT</c> statement: the items between the first
/// <c>SELECT</c> (after <c>DISTINCT</c>, <c>DISTINCT ON (…)</c>, <c>ALL</c>, <c>TOP n</c>/<c>TOP (n)</c> with
/// <c>PERCENT</c> and <c>WITH TIES</c>) and the first top-level clause keyword (<c>FROM</c>, <c>INTO</c>,
/// <c>WHERE</c>, <c>UNION</c>, …) or the end. An item is named by <c>AS alias</c>, by a trailing alias after an
/// expression, or by the last part of a (dotted) column name; anything else stops the analysis.
/// </summary>
internal readonly struct SelectList
{
    static readonly ImmutableHashSet<string> ClauseKeywords = ImmutableHashSet.Create(StringComparer.OrdinalIgnoreCase,
        "FROM", "INTO", "WHERE", "GROUP", "HAVING", "ORDER", "UNION", "INTERSECT", "EXCEPT", "MINUS", "LIMIT",
        "OFFSET", "FETCH", "FOR", "WINDOW", "OPTION");

    static readonly ImmutableHashSet<string> SetOperators = ImmutableHashSet.Create(StringComparer.OrdinalIgnoreCase,
        "UNION", "INTERSECT", "EXCEPT", "MINUS", "ALL", "DISTINCT");

    /// <summary>Words that are never an alias and never a whole column expression on their own.</summary>
    static readonly ImmutableHashSet<string> Keywords = ImmutableHashSet.Create(StringComparer.OrdinalIgnoreCase,
        "SELECT", "FROM", "WHERE", "AS", "AND", "OR", "NOT", "NULL", "IS", "IN", "LIKE", "ILIKE", "BETWEEN", "CASE",
        "WHEN", "THEN", "ELSE", "END", "COLLATE", "DISTINCT", "ALL", "TOP", "ON", "JOIN", "INNER", "LEFT", "RIGHT",
        "OUTER", "FULL", "CROSS", "UNION", "EXCEPT", "INTERSECT", "MINUS", "INTO", "ORDER", "GROUP", "BY", "HAVING",
        "LIMIT", "OFFSET", "FETCH", "OVER", "PARTITION", "ASC", "DESC", "TRUE", "FALSE", "UNKNOWN", "EXISTS", "ANY",
        "SOME", "ESCAPE", "WITH", "AT", "ZONE", "PERCENT", "TIES", "WINDOW", "OPTION", "FOR", "SIMILAR", "REGEXP",
        "RLIKE", "DIV", "MOD", "XOR", "FILTER", "WITHIN");

    SelectList(SelectListStatus status, ImmutableArray<string> columns)
    {
        Status = status;
        Columns = columns;
    }

    public SelectListStatus Status { get; }

    /// <summary>The item names in order (unquoted, as written); empty unless <see cref="IsKnown"/>.</summary>
    public ImmutableArray<string> Columns { get; }

    public bool IsKnown => Status == SelectListStatus.Ok;

    static SelectList Fail(SelectListStatus status) => new(status, ImmutableArray<string>.Empty);

    internal static SelectList Parse(SqlText sql)
    {
        if (!sql.IsWellFormed) return Fail(SelectListStatus.Malformed);
        var tokens = sql.Tokens;
        if (tokens.Length == 0) return Fail(SelectListStatus.NotSelect);
        if (tokens[0].IsKeyword("WITH")) return Fail(SelectListStatus.CommonTableExpression);
        if (!tokens[0].IsKeyword("SELECT")) return Fail(SelectListStatus.NotSelect);
        if (sql.StatementCount > 1 || HasSecondSelect(tokens)) return Fail(SelectListStatus.MultipleStatements);

        var i = SkipModifiers(tokens, 1);

        var items = new List<List<SqlToken>>();
        var current = new List<SqlToken>();
        var depth = 0;
        for (; i < tokens.Length; i++)
        {
            var t = tokens[i];
            if (depth == 0)
            {
                if (t.IsOperator(";") || (t.Kind == SqlTokenKind.Identifier && ClauseKeywords.Contains(t.Text))) break;
                if (t.IsOperator(","))
                {
                    items.Add(current);
                    current = new List<SqlToken>();
                    continue;
                }
            }
            if (t.IsOperator("(") || t.IsOperator("[")) depth++;
            else if (t.IsOperator(")") || t.IsOperator("]")) depth--;
            current.Add(t);
        }
        items.Add(current);

        var columns = ImmutableArray.CreateBuilder<string>(items.Count);
        foreach (var item in items)
        {
            if (IsStar(item)) return Fail(SelectListStatus.Star);
            var name = NameOf(item);
            if (name is null) return Fail(SelectListStatus.UnnamedItem);
            columns.Add(name);
        }
        return new SelectList(SelectListStatus.Ok, columns.MoveToImmutable());
    }

    /// <summary>A top-level SELECT after the first one that does not follow UNION/INTERSECT/EXCEPT/MINUS [ALL|DISTINCT]:
    /// T-SQL statements written without <c>;</c>.</summary>
    static bool HasSecondSelect(ImmutableArray<SqlToken> tokens)
    {
        var depth = 0;
        for (var i = 1; i < tokens.Length; i++)
        {
            var t = tokens[i];
            if (t.IsOperator("(") || t.IsOperator("[")) depth++;
            else if (t.IsOperator(")") || t.IsOperator("]")) depth--;
            else if (depth == 0 && t.IsKeyword("SELECT")
                && !(tokens[i - 1].Kind == SqlTokenKind.Identifier && SetOperators.Contains(tokens[i - 1].Text)))
                return true;
        }
        return false;
    }

    static int SkipModifiers(ImmutableArray<SqlToken> tokens, int i)
    {
        while (i < tokens.Length)
        {
            var t = tokens[i];
            if (t.IsKeyword("DISTINCT"))
            {
                i++;
                if (i + 1 < tokens.Length && tokens[i].IsKeyword("ON") && tokens[i + 1].IsOperator("("))
                    i = SkipGroup(tokens, i + 1);
            }
            else if (t.IsKeyword("ALL"))
            {
                i++;
            }
            else if (t.IsKeyword("TOP"))
            {
                i++;
                i = i < tokens.Length && tokens[i].IsOperator("(") ? SkipGroup(tokens, i) : i + 1;
                if (i < tokens.Length && tokens[i].IsKeyword("PERCENT")) i++;
                if (i + 1 < tokens.Length && tokens[i].IsKeyword("WITH") && tokens[i + 1].IsKeyword("TIES")) i += 2;
            }
            else
            {
                break;
            }
        }
        return i;
    }

    /// <summary>Returns the index after the parenthesis that closes the one at <paramref name="open"/>.</summary>
    static int SkipGroup(ImmutableArray<SqlToken> tokens, int open)
    {
        var depth = 0;
        for (var i = open; i < tokens.Length; i++)
        {
            if (tokens[i].IsOperator("(")) depth++;
            else if (tokens[i].IsOperator(")") && --depth == 0) return i + 1;
        }
        return tokens.Length;
    }

    static bool IsStar(List<SqlToken> item)
        => item.Count > 0 && item[item.Count - 1].IsOperator("*") && (item.Count == 1 || item[item.Count - 2].IsOperator("."));

    static string? NameOf(List<SqlToken> item)
    {
        var n = item.Count;
        if (n == 0) return null;
        var last = item[n - 1];

        if (n == 1) return IsName(last) ? last.Value : null;

        if (IsDottedName(item)) return last.Value;

        var beforeLast = item[n - 2];
        if (beforeLast.IsKeyword("AS"))
            return n >= 3 && (IsName(last) || last.Kind == SqlTokenKind.String) ? last.Value : null;

        // a::double precision, a::character varying: the type name may be several words, so a trailing word
        // after a cast is not an alias.
        if (HasTopLevelCast(item)) return null;

        return IsName(last) && EndsExpression(beforeLast) ? last.Value : null;
    }

    static bool HasTopLevelCast(List<SqlToken> item)
    {
        var depth = 0;
        foreach (var t in item)
        {
            if (t.IsOperator("(") || t.IsOperator("[")) depth++;
            else if (t.IsOperator(")") || t.IsOperator("]")) depth--;
            else if (depth == 0 && t.IsOperator("::")) return true;
        }
        return false;
    }

    /// <summary>An unquoted non-keyword identifier or a quoted identifier.</summary>
    static bool IsName(SqlToken t)
        => t.Kind == SqlTokenKind.QuotedIdentifier || (t.Kind == SqlTokenKind.Identifier && !Keywords.Contains(t.Text));

    /// <summary><c>a.b.c</c>, where any part may be quoted; the parts after the first may be keywords (<c>t.left</c>).</summary>
    static bool IsDottedName(List<SqlToken> item)
    {
        if (item.Count % 2 == 0 || !IsName(item[0])) return false;
        for (var i = 1; i < item.Count; i += 2)
        {
            var part = item[i + 1];
            if (!item[i].IsOperator(".") || !(part.Kind is SqlTokenKind.Identifier or SqlTokenKind.QuotedIdentifier)) return false;
        }
        return true;
    }

    /// <summary>True when the token can be the last token of an expression, so that an identifier after it is an alias.</summary>
    static bool EndsExpression(SqlToken t) => t.Kind switch
    {
        SqlTokenKind.Identifier => !Keywords.Contains(t.Text) || t.IsKeyword("END") || t.IsKeyword("NULL") || t.IsKeyword("TRUE") || t.IsKeyword("FALSE"),
        SqlTokenKind.QuotedIdentifier or SqlTokenKind.String or SqlTokenKind.Number
            or SqlTokenKind.NamedParameter or SqlTokenKind.PositionalParameter or SqlTokenKind.GlobalVariable => true,
        SqlTokenKind.Operator => t.IsOperator(")") || t.IsOperator("]"),
        _ => false,
    };
}
