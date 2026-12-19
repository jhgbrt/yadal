using System.Collections.Immutable;

namespace Net.Code.ADONet.SourceGenerators.Sql;

/// <summary>
/// A dialect-neutral SQL lexer: enough of T-SQL, PostgreSQL, MySQL, Oracle and SQLite to find parameters and the
/// select list without being fooled by strings, quoted identifiers and comments. Whitespace and comments are dropped.
/// </summary>
internal static class SqlLexer
{
    /// <param name="wellFormed">false when a string, quoted identifier or comment is not terminated; the tokens up
    /// to that point are returned.</param>
    public static ImmutableArray<SqlToken> Tokenize(string sql, out bool wellFormed)
    {
        var tokens = ImmutableArray.CreateBuilder<SqlToken>();
        wellFormed = true;
        var i = 0;
        while (i < sql.Length)
        {
            var c = sql[i];
            var next = i + 1 < sql.Length ? sql[i + 1] : '\0';
            var previous = i > 0 ? sql[i - 1] : '\0';
            int end;

            if (char.IsWhiteSpace(c))
            {
                i++;
                continue;
            }

            if (c == '-' && next == '-')
            {
                end = sql.IndexOf('\n', i);
                i = end < 0 ? sql.Length : end + 1;
                continue;
            }

            if (c == '/' && next == '*')
            {
                end = SkipBlockComment(sql, i);
                if (end < 0) { wellFormed = false; break; }
                i = end;
                continue;
            }

            if (c == '\'')
            {
                end = ReadString(sql, i, backslashEscapes: false);
                if (end < 0) { wellFormed = false; break; }
                tokens.Add(StringToken(sql, i, i, end));
                i = end;
                continue;
            }

            if (IsIdentifierStart(c))
            {
                end = i + 1;
                while (end < sql.Length && IsIdentifierPart(sql[end])) end++;
                if (end - i == 1 && end < sql.Length && sql[end] == '\'' && IsStringPrefix(c))
                {
                    var stringEnd = ReadString(sql, end, backslashEscapes: c is 'E' or 'e');
                    if (stringEnd < 0) { wellFormed = false; break; }
                    tokens.Add(StringToken(sql, i, end, stringEnd));
                    i = stringEnd;
                    continue;
                }
                if (end < sql.Length && sql[end] == '\'' && IsOracleQuotePrefix(sql, i, end))
                {
                    var quotedEnd = ReadOracleQuoted(sql, end);
                    if (quotedEnd < 0) { wellFormed = false; break; }
                    tokens.Add(new SqlToken(SqlTokenKind.String, i, sql.Substring(i, quotedEnd - i), sql.Substring(end + 2, quotedEnd - end - 4)));
                    i = quotedEnd;
                    continue;
                }
                var word = sql.Substring(i, end - i);
                tokens.Add(new SqlToken(SqlTokenKind.Identifier, i, word, word));
                i = end;
                continue;
            }

            if (char.IsDigit(c))
            {
                end = i + 1;
                while (end < sql.Length && (char.IsLetterOrDigit(sql[end]) || sql[end] == '_' || sql[end] == '.')) end++;
                var number = sql.Substring(i, end - i);
                tokens.Add(new SqlToken(SqlTokenKind.Number, i, number, number));
                i = end;
                continue;
            }

            if (c == '"' || c == '`' || (c == '[' && !EndsOperand(previous)))
            {
                var close = c == '[' ? ']' : c;
                end = ReadQuoted(sql, i, close);
                if (end < 0) { wellFormed = false; break; }
                var text = sql.Substring(i, end - i);
                var value = text.Substring(1, text.Length - 2).Replace(new string(close, 2), new string(close, 1));
                tokens.Add(new SqlToken(SqlTokenKind.QuotedIdentifier, i, text, value));
                i = end;
                continue;
            }

            if (c == '$' && !IsIdentifierPart(previous))
            {
                if (char.IsDigit(next))
                {
                    end = ScanDigits(sql, i + 1);
                    AddText(tokens, SqlTokenKind.PositionalParameter, sql, i, end);
                    i = end;
                    continue;
                }
                var tagEnd = DollarTagEnd(sql, i);
                if (tagEnd > 0)
                {
                    var tag = sql.Substring(i, tagEnd - i);
                    var close = sql.IndexOf(tag, tagEnd, StringComparison.Ordinal);
                    if (close < 0) { wellFormed = false; break; }
                    end = close + tag.Length;
                    tokens.Add(new SqlToken(SqlTokenKind.String, i, sql.Substring(i, end - i), sql.Substring(tagEnd, close - tagEnd)));
                    i = end;
                    continue;
                }
            }

            if (c == '@')
            {
                if (next == '@')
                {
                    end = ScanIdentifier(sql, i + 2);
                    AddText(tokens, SqlTokenKind.GlobalVariable, sql, i, end);
                    i = end;
                    continue;
                }
                if (IsParameterNameStart(next))
                {
                    end = ScanIdentifier(sql, i + 1);
                    AddParameter(tokens, sql, i, end);
                    i = end;
                    continue;
                }
            }

            if (c == ':')
            {
                if (next == ':' || next == '=')
                {
                    AddText(tokens, SqlTokenKind.Operator, sql, i, i + 2);
                    i += 2;
                    continue;
                }
                // a[1:n], a[lo:hi], f(x):y, 10:30 and JSON 'key':value are no parameters.
                if (!EndsOperand(previous) && !char.IsDigit(previous) && previous is not ('\'' or '"' or '`'))
                {
                    if (IsParameterNameStart(next))
                    {
                        end = ScanIdentifier(sql, i + 1);
                        AddParameter(tokens, sql, i, end);
                        i = end;
                        continue;
                    }
                    if (char.IsDigit(next))
                    {
                        end = ScanDigits(sql, i + 1);
                        AddText(tokens, SqlTokenKind.PositionalParameter, sql, i, end);
                        i = end;
                        continue;
                    }
                }
            }

            AddText(tokens, c == '?' ? SqlTokenKind.PositionalParameter : SqlTokenKind.Operator, sql, i, i + 1);
            i++;
        }
        return tokens.ToImmutable();
    }

    static bool IsIdentifierStart(char c) => char.IsLetter(c) || c == '_' || c == '#';

    static bool IsIdentifierPart(char c) => char.IsLetterOrDigit(c) || c == '_' || c == '$' || c == '#';

    static bool IsParameterNameStart(char c) => char.IsLetter(c) || c == '_';

    /// <summary>True for a character directly before <c>[</c> or <c>:</c> that makes it a subscript or a slice
    /// rather than a quoted identifier or a parameter.</summary>
    static bool EndsOperand(char c) => IsIdentifierPart(c) || c == ']' || c == ')';

    static bool IsStringPrefix(char c) => c is 'N' or 'n' or 'E' or 'e' or 'X' or 'x' or 'B' or 'b';

    static int ScanIdentifier(string sql, int i)
    {
        while (i < sql.Length && IsIdentifierPart(sql[i])) i++;
        return i;
    }

    static int ScanDigits(string sql, int i)
    {
        while (i < sql.Length && char.IsDigit(sql[i])) i++;
        return i;
    }

    static void AddText(ImmutableArray<SqlToken>.Builder tokens, SqlTokenKind kind, string sql, int start, int end)
    {
        var text = sql.Substring(start, end - start);
        tokens.Add(new SqlToken(kind, start, text, text));
    }

    static void AddParameter(ImmutableArray<SqlToken>.Builder tokens, string sql, int start, int end)
        => tokens.Add(new SqlToken(SqlTokenKind.NamedParameter, start, sql.Substring(start, end - start), sql.Substring(start + 1, end - start - 1)));

    static SqlToken StringToken(string sql, int start, int quote, int end)
        => new(SqlTokenKind.String, start, sql.Substring(start, end - start), sql.Substring(quote + 1, end - quote - 2).Replace("''", "'"));

    /// <summary>Returns the index after the closing quote of the string that starts at <paramref name="quote"/>, or -1.</summary>
    static int ReadString(string sql, int quote, bool backslashEscapes)
    {
        var i = quote + 1;
        while (i < sql.Length)
        {
            var c = sql[i];
            if (backslashEscapes && c == '\\') { i += 2; continue; }
            if (c == '\'')
            {
                if (i + 1 < sql.Length && sql[i + 1] == '\'') { i += 2; continue; }
                return i + 1;
            }
            i++;
        }
        return -1;
    }

    /// <summary>Oracle alternative quoting: <c>q'</c> or <c>nq'</c> (any case).</summary>
    static bool IsOracleQuotePrefix(string sql, int start, int end)
        => (end - start == 1 && sql[start] is 'q' or 'Q')
            || (end - start == 2 && sql[start] is 'n' or 'N' && sql[start + 1] is 'q' or 'Q');

    /// <summary>For <c>q'&lt;d&gt;…&lt;d&gt;'</c> with the quote at <paramref name="quote"/>, the index after the closing
    /// quote, or -1. <c>[</c>, <c>{</c>, <c>(</c> and <c>&lt;</c> close with their pair, any other delimiter with itself.</summary>
    static int ReadOracleQuoted(string sql, int quote)
    {
        if (quote + 1 >= sql.Length || char.IsWhiteSpace(sql[quote + 1])) return -1;
        var close = sql[quote + 1] switch { '[' => ']', '{' => '}', '(' => ')', '<' => '>', var d => d };
        for (var i = quote + 2; i + 1 < sql.Length; i++)
        {
            if (sql[i] == close && sql[i + 1] == '\'') return i + 2;
        }
        return -1;
    }

    static int ReadQuoted(string sql, int open, char close)
    {
        var i = open + 1;
        while (i < sql.Length)
        {
            if (sql[i] == close)
            {
                if (i + 1 < sql.Length && sql[i + 1] == close) { i += 2; continue; }
                return i + 1;
            }
            i++;
        }
        return -1;
    }

    /// <summary>Block comments nest, as in T-SQL and PostgreSQL. Returns the index after the comment, or -1.</summary>
    static int SkipBlockComment(string sql, int start)
    {
        var depth = 0;
        var i = start;
        while (i + 1 < sql.Length)
        {
            if (sql[i] == '/' && sql[i + 1] == '*') { depth++; i += 2; continue; }
            if (sql[i] == '*' && sql[i + 1] == '/')
            {
                depth--;
                i += 2;
                if (depth == 0) return i;
                continue;
            }
            i++;
        }
        return -1;
    }

    /// <summary>For <c>$$</c> or <c>$tag$</c> at <paramref name="start"/>, the index after the opening tag; else -1.</summary>
    static int DollarTagEnd(string sql, int start)
    {
        var i = start + 1;
        if (i < sql.Length && sql[i] == '$') return i + 1;
        if (i >= sql.Length || !(char.IsLetter(sql[i]) || sql[i] == '_')) return -1;
        while (i < sql.Length && (char.IsLetterOrDigit(sql[i]) || sql[i] == '_')) i++;
        return i < sql.Length && sql[i] == '$' ? i + 1 : -1;
    }
}
