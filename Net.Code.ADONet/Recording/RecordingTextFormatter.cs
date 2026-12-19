using System.Globalization;

namespace Net.Code.ADONet;

/// <summary>
/// Writes a recording in the stable text format of the command-recording spec. Changing the output breaks
/// recordings that users checked in, so it needs a major version.
/// </summary>
internal static class RecordingTextFormatter
{
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    public static string Format(IReadOnlyList<RecordedCommand> commands, RecordingOptions options)
    {
        var sb = new StringBuilder();
        for (var i = 0; i < commands.Count; i++)
        {
            if (i > 0) sb.Append('\n');
            AppendEntry(sb, commands[i], options);
        }
        // one rule for command text, string values and replacement text alike
        return sb.Replace("\r\n", "\n").Replace('\r', '\n').ToString();
    }

    private static void AppendEntry(StringBuilder sb, RecordedCommand entry, RecordingOptions options)
    {
        // header: #sequence kind [CommandType] [(n commands)]: outcome
        sb.Append('#').Append(entry.Sequence.ToString(Invariant)).Append(' ').Append(KindText(entry.Kind));
        if (entry.Kind != RecordedCommandKind.BulkCopy)
            sb.Append(' ').Append(CommandTypeText(entry.CommandType));
        if (entry.Kind == RecordedCommandKind.Batch)
        {
            var count = entry.CommandCount;
            sb.Append(" (").Append(count.ToString(Invariant)).Append(count == 1 ? " command)" : " commands)");
        }
        sb.Append(": ");
        AppendOutcome(sb, entry, options);
        sb.Append('\n');

        sb.Append(TrimTrailingLineBreaks(entry.CommandText)).Append('\n');

        switch (entry.Kind)
        {
            case RecordedCommandKind.Batch:
                for (var i = 0; i < entry.ParameterSets.Count; i++)
                {
                    sb.Append("  [").Append((i + 1).ToString(Invariant)).Append("]\n");
                    AppendParameters(sb, entry, entry.ParameterSets[i], "    ", options);
                }
                break;
            case RecordedCommandKind.BulkCopy:
                sb.Append("  columns: ").Append(string.Join(", ", entry.Columns)).Append('\n');
                break;
            default:
                AppendParameters(sb, entry, entry.Parameters, "  ", options);
                break;
        }
    }

    private static void AppendOutcome(StringBuilder sb, RecordedCommand entry, RecordingOptions options)
    {
        if (entry.ExceptionType is { } exceptionType)
        {
            sb.Append("failed ").Append(exceptionType.FullName ?? exceptionType.Name);
            return;
        }
        if (!entry.IsCompleted)
        {
            sb.Append("not completed");
            return;
        }
        switch (entry.Kind)
        {
            case RecordedCommandKind.Reader:
                sb.Append("rows read ");
                if (entry.RowsRead is null)
                    sb.Append("unknown");
                else
                    sb.Append(string.Join(", ", entry.RowsRead.Select(n => n.ToString(Invariant))));
                break;
            case RecordedCommandKind.Scalar:
                sb.Append("value ").Append(ValueText(entry, null, entry.ScalarValue, options));
                break;
            case RecordedCommandKind.BulkCopy:
                sb.Append("rows copied ").Append(CountText(entry.RowsAffected));
                break;
            default:
                sb.Append("rows affected ").Append(CountText(entry.RowsAffected));
                break;
        }
    }

    private static string CountText(int? count) => count?.ToString(Invariant) ?? "unknown";

    private static void AppendParameters(StringBuilder sb, RecordedCommand entry, IReadOnlyList<RecordedParameter> parameters, string indent, RecordingOptions options)
    {
        foreach (var p in parameters)
        {
            sb.Append(indent).Append(p.Name)
              .Append(" (").Append(DbTypeText(p.DbType)).Append(", ").Append(DirectionText(p.Direction)).Append(") = ")
              .Append(ValueText(entry, p.Name, p.Value, options))
              .Append('\n');
        }
    }

    private static string ValueText(RecordedCommand entry, string? parameterName, object? value, RecordingOptions options)
    {
        if (!options.IncludeValues) return "?";
        if (options.ReplaceValue?.Invoke(entry, parameterName) is { } replaced) return replaced;
        return FormatValue(value);
    }

    internal static string FormatValue(object? value) => value switch
    {
        null => "NULL",
        DBNull => "NULL",
        string s => Quote(s),
        char c => Quote(c.ToString()),
        bool b => b ? "true" : "false",
        byte[] bytes => "<" + bytes.Length.ToString(Invariant) + " bytes>",
        // no offset for Local: it would depend on the machine's time zone
        DateTime dt => dt.ToString("yyyy-MM-dd'T'HH:mm:ss.FFFFFFF", Invariant) + (dt.Kind == DateTimeKind.Utc ? "Z" : ""),
        DateTimeOffset dto => dto.ToString("yyyy-MM-dd'T'HH:mm:ss.FFFFFFFzzz", Invariant),
#if NET6_0_OR_GREATER
        DateOnly d => d.ToString("yyyy-MM-dd", Invariant),
        TimeOnly t => t.ToString("HH:mm:ss.FFFFFFF", Invariant),
#endif
        TimeSpan ts => ts.ToString("c", Invariant),
        Guid g => g.ToString("D", Invariant),
        Enum e => e.ToString(),
        IFormattable f => f.ToString(null, Invariant),
        _ => value.ToString() ?? ""
    };

    private static string Quote(string s) => "'" + s.Replace("'", "''") + "'";

    private static string TrimTrailingLineBreaks(string text) => text.TrimEnd('\r', '\n');

    private static string KindText(RecordedCommandKind kind) => kind switch
    {
        RecordedCommandKind.Reader => "reader",
        RecordedCommandKind.Scalar => "scalar",
        RecordedCommandKind.NonQuery => "non-query",
        RecordedCommandKind.Batch => "batch",
        RecordedCommandKind.BulkCopy => "bulk-copy",
        _ => ((int)kind).ToString(Invariant)
    };

    private static string CommandTypeText(CommandType commandType) => commandType switch
    {
        CommandType.Text => "Text",
        CommandType.StoredProcedure => "StoredProcedure",
        CommandType.TableDirect => "TableDirect",
        _ => ((int)commandType).ToString(Invariant)
    };

    private static string DirectionText(ParameterDirection direction) => direction switch
    {
        ParameterDirection.Input => "Input",
        ParameterDirection.Output => "Output",
        ParameterDirection.InputOutput => "InputOutput",
        ParameterDirection.ReturnValue => "ReturnValue",
        _ => ((int)direction).ToString(Invariant)
    };

    // DbType names are part of the format; Enum.ToString gives the declared name and needs no reflection metadata
    // beyond what the runtime keeps for enums.
    private static string DbTypeText(DbType dbType) => dbType.ToString();
}
