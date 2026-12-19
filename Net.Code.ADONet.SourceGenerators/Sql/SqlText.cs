using System.Collections.Immutable;

namespace Net.Code.ADONet.SourceGenerators.Sql;

/// <summary>A parameter occurrence in the SQL. <see cref="Start"/> and <see cref="Length"/> (prefix included) index
/// the SQL string value, not the C# source text of the literal.</summary>
internal readonly struct SqlParameterReference
{
    public SqlParameterReference(string name, char prefix, int start, int length)
    {
        Name = name;
        Prefix = prefix;
        Start = start;
        Length = length;
    }

    /// <summary>The name without its prefix, as written.</summary>
    public string Name { get; }
    /// <summary><c>@</c> or <c>:</c>.</summary>
    public char Prefix { get; }
    public int Start { get; }
    public int Length { get; }

    public override string ToString() => Prefix + Name;
}

/// <summary>
/// The result of lexing a constant SQL string once: its parameters, the variables it declares, whether it uses
/// positional markers, its statement count and (on demand) its select list.
/// </summary>
/// <remarks>
/// When <see cref="IsWellFormed"/> is false (an unterminated string, quoted identifier or comment) the other
/// members describe only the text before the error; callers should report nothing.
/// </remarks>
internal sealed class SqlText
{
    /// <summary>Words that start a statement. At the top level they end a <c>DECLARE</c>, <c>SET</c> or <c>EXEC</c>
    /// context when T-SQL statements are not separated by <c>;</c>.</summary>
    static readonly ImmutableHashSet<string> StatementKeywords = ImmutableHashSet.Create(StringComparer.OrdinalIgnoreCase,
        "SELECT", "INSERT", "UPDATE", "DELETE", "MERGE", "DECLARE", "SET", "IF", "WHILE", "BEGIN", "RETURN",
        "PRINT", "EXEC", "EXECUTE", "WITH", "TRUNCATE", "CREATE", "ALTER", "DROP", "FETCH", "OPEN", "CLOSE",
        "DEALLOCATE", "RAISERROR", "THROW", "CALL");

    SqlText(string sql, ImmutableArray<SqlToken> tokens, bool wellFormed)
    {
        Sql = sql;
        Tokens = tokens;
        IsWellFormed = wellFormed;
        StatementCount = CountStatements(tokens);
        HasPositionalParameters = tokens.Any(t => t.Kind == SqlTokenKind.PositionalParameter);

        var excluded = new bool[tokens.Length];
        DeclaredVariables = FindVariables(tokens, excluded);

        var parameters = ImmutableArray.CreateBuilder<SqlParameterReference>();
        var names = ImmutableArray.CreateBuilder<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < tokens.Length; i++)
        {
            var t = tokens[i];
            if (t.Kind != SqlTokenKind.NamedParameter || excluded[i] || DeclaredVariables.Contains(t.Value)) continue;
            parameters.Add(new SqlParameterReference(t.Value, t.Text[0], t.Start, t.Length));
            if (seen.Add(t.Value)) names.Add(t.Value);
        }
        Parameters = parameters.ToImmutable();
        ParameterNames = names.ToImmutable();
    }

    public static SqlText Parse(string sql)
    {
        var tokens = SqlLexer.Tokenize(sql, out var wellFormed);
        return new SqlText(sql, tokens, wellFormed);
    }

    public string Sql { get; }

    /// <summary>The tokens, without whitespace and comments.</summary>
    public ImmutableArray<SqlToken> Tokens { get; }

    /// <summary>False when a string, quoted identifier or comment is not terminated.</summary>
    public bool IsWellFormed { get; }

    /// <summary>Every <c>@name</c> and <c>:name</c> occurrence that is a parameter, in order. Excluded: text in
    /// strings, quoted identifiers and comments, <c>@@globals</c>, <c>::</c> casts, <c>:=</c>, a <c>:</c> after an
    /// identifier character, digit, <c>]</c>, <c>)</c> or closing quote, every occurrence of a name in
    /// <see cref="DeclaredVariables"/>, and named procedure arguments (<c>@arg =</c> in an <c>EXEC</c>).</summary>
    public ImmutableArray<SqlParameterReference> Parameters { get; }

    /// <summary>The distinct names of <see cref="Parameters"/> (case-insensitive), in order of first use.</summary>
    public ImmutableArray<string> ParameterNames { get; }

    /// <summary>
    /// Names (without <c>@</c>, case-insensitive) the SQL declares or assigns itself: <c>DECLARE @x</c> (and each
    /// further <c>, @y</c> at the top level of the same DECLARE), <c>SET @x</c> (and <c>, @y =</c> after it),
    /// <c>@x :=</c>, <c>INTO @x</c> (and <c>, @y</c> after it). A name here is not a parameter; it may still be a
    /// supplied parameter that the SQL assigns (T-SQL <c>SET @p = @p + 1</c>), so an analyzer should neither require
    /// it nor report it as unused.
    /// </summary>
    public ImmutableHashSet<string> DeclaredVariables { get; }

    /// <summary>True when a positional marker (<c>?</c>, <c>:1</c> or <c>$1</c>) occurs outside strings, quoted
    /// identifiers and comments.</summary>
    public bool HasPositionalParameters { get; }

    /// <summary>The number of non-empty statements separated by <c>;</c>.</summary>
    public int StatementCount { get; }

    public SelectList GetSelectList() => SelectList.Parse(this);

    static int CountStatements(ImmutableArray<SqlToken> tokens)
    {
        var count = 0;
        var empty = true;
        foreach (var t in tokens)
        {
            if (t.IsOperator(";"))
            {
                if (!empty) count++;
                empty = true;
            }
            else
            {
                empty = false;
            }
        }
        return empty ? count : count + 1;
    }

    static ImmutableHashSet<string> FindVariables(ImmutableArray<SqlToken> tokens, bool[] excluded)
    {
        var declared = ImmutableHashSet.CreateBuilder<string>(StringComparer.OrdinalIgnoreCase);
        var depth = 0;
        bool inDeclare = false, inSet = false, inExec = false;

        for (var i = 0; i < tokens.Length; i++)
        {
            var t = tokens[i];
            if (t.IsOperator("(") || t.IsOperator("[")) { depth++; continue; }
            if (t.IsOperator(")") || t.IsOperator("]")) { depth = Math.Max(0, depth - 1); continue; }
            if (t.IsOperator(";"))
            {
                depth = 0;
                inDeclare = inSet = inExec = false;
                continue;
            }
            if (depth == 0 && t.Kind == SqlTokenKind.Identifier && StatementKeywords.Contains(t.Text))
            {
                inDeclare = t.IsKeyword("DECLARE");
                inSet = false;
                inExec = t.IsKeyword("EXEC") || t.IsKeyword("EXECUTE");
                continue;
            }
            if (t.Kind != SqlTokenKind.NamedParameter || t.Text[0] != '@') continue;

            var previous = i > 0 ? tokens[i - 1] : default;
            var next = i + 1 < tokens.Length ? tokens[i + 1] : default;
            var afterTopLevelComma = depth == 0 && previous.IsOperator(",");
            var assigned = next.IsOperator("=") || next.IsOperator(":=");

            if (previous.IsKeyword("SET")) inSet = true;

            if (previous.IsKeyword("DECLARE")
                || (inDeclare && afterTopLevelComma)
                || previous.IsKeyword("SET")
                || (inSet && afterTopLevelComma && assigned)
                || next.IsOperator(":=")
                || FollowsInto(tokens, i))
            {
                declared.Add(t.Value);
            }
            else if (inExec && next.IsOperator("="))
            {
                excluded[i] = true;
            }
        }
        return declared.ToImmutable();
    }

    /// <summary>True for <c>INTO @x</c> and for <c>@y</c> in <c>INTO @x, @y</c>.</summary>
    static bool FollowsInto(ImmutableArray<SqlToken> tokens, int i)
    {
        var j = i - 1;
        while (j >= 1 && tokens[j].IsOperator(",") && tokens[j - 1].Kind == SqlTokenKind.NamedParameter && tokens[j - 1].Text[0] == '@')
            j -= 2;
        return j >= 0 && tokens[j].IsKeyword("INTO");
    }
}
