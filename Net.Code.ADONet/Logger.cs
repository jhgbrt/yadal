using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

using System.Diagnostics;

namespace Net.Code.ADONet;

/// <summary>
/// To enable logging, set the Log property of the Logger class
/// </summary>
public static partial class Logger
{

    [LoggerMessage(EventId = 1, Message = "SQL Query : {query}")]
    public static partial void LogQuery(ILogger logger, LogLevel level, string query);
    [LoggerMessage(EventId = 2, Message = "Parameters: {Parameters}")]
    public static partial void LogParameters(ILogger logger, LogLevel level, string parameters);
    [LoggerMessage(EventId = 3, Level = LogLevel.Trace, Message = "SQL Batch : {count} x {query}")]
    internal static partial void LogBatch(ILogger logger, string query, int count);

    [Obsolete("This is no longer used, pas an ILogger to the Db constructor instead", true)]
    public static Action<string>? Log = null;

    internal static void LogCommand(ILogger logger, IDbCommand command, bool includeValues = false)
    {
        if (logger.IsEnabled(LogLevel.Trace))
        {
            LogQuery(logger, LogLevel.Trace, command.CommandText);

            // values can be sensitive (passwords, personal data): only logged when asked for
            var kv = from p in command.Parameters.OfType<DbParameter>()
                     select includeValues ? $"{p.ParameterName}: \"{p.Value}\"" : $"{p.ParameterName}: ?";
            LogParameters(logger, LogLevel.Trace, $"{{ {string.Join(",", kv)} }}");
        }

    }
}
