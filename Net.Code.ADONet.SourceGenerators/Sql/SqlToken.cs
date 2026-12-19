namespace Net.Code.ADONet.SourceGenerators.Sql;

internal enum SqlTokenKind
{
    /// <summary>An unquoted word: a keyword or an identifier (letters, digits, <c>_</c>, <c>$</c>, <c>#</c>).</summary>
    Identifier,
    /// <summary><c>"…"</c>, <c>[…]</c> or <c>`…`</c>. <see cref="SqlToken.Value"/> is the unquoted name.</summary>
    QuotedIdentifier,
    /// <summary><c>'…'</c>, <c>N'…'</c>, <c>E'…'</c>, <c>$$…$$</c>, <c>$tag$…$tag$</c>. <see cref="SqlToken.Value"/> is the content.</summary>
    String,
    Number,
    /// <summary><c>@name</c> or <c>:name</c>. <see cref="SqlToken.Value"/> is the name without its prefix.</summary>
    NamedParameter,
    /// <summary><c>?</c>, <c>:1</c> or <c>$1</c>.</summary>
    PositionalParameter,
    /// <summary>A T-SQL global such as <c>@@ROWCOUNT</c>.</summary>
    GlobalVariable,
    /// <summary>Any other character; <c>::</c> and <c>:=</c> are single operators.</summary>
    Operator,
}

/// <summary>A token of a SQL text. <see cref="Start"/> and <see cref="Length"/> index the SQL string value,
/// not the C# source text of the literal.</summary>
internal readonly struct SqlToken
{
    public SqlToken(SqlTokenKind kind, int start, string text, string value)
    {
        Kind = kind;
        Start = start;
        Text = text;
        Value = value;
    }

    public SqlTokenKind Kind { get; }
    public int Start { get; }
    public int Length => Text.Length;
    /// <summary>The token as written in the SQL.</summary>
    public string Text { get; }
    /// <summary>The unquoted identifier, the string content, the parameter name without prefix, or else <see cref="Text"/>.</summary>
    public string Value { get; }

    public bool IsKeyword(string keyword)
        => Kind == SqlTokenKind.Identifier && string.Equals(Text, keyword, StringComparison.OrdinalIgnoreCase);

    public bool IsOperator(string op)
        => Kind == SqlTokenKind.Operator && string.Equals(Text, op, StringComparison.Ordinal);

    public override string ToString() => Kind + " " + Text;
}
