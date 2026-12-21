using System;
using System.IO;
using System.Text;
using Microsoft.Extensions.Logging;

/// <summary>Logs to a writer, such as the output of the current test (TUnit captures Console.Out per test).</summary>
internal class TestLogger : ILogger
{
    private readonly TextWriter _writer;
    private readonly LoggerExternalScopeProvider _scopeProvider;

    public static ILogger CreateLogger(TextWriter writer) => new TestLogger(writer, new LoggerExternalScopeProvider());

    private TestLogger(TextWriter writer, LoggerExternalScopeProvider scopeProvider)
    {
        _writer = writer;
        _scopeProvider = scopeProvider;
    }

    public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;

    public IDisposable BeginScope<TState>(TState state) where TState : notnull => _scopeProvider.Push(state);

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        var sb = new StringBuilder();
        sb.Append(GetLogLevelString(logLevel))
          .Append(formatter(state, exception));

        if (exception != null)
        {
            sb.Append('\n').Append(exception);
        }

        // Append scopes
        _scopeProvider.ForEachScope((scope, state) =>
        {
            state.Append("\n => ");
            state.Append(scope);
        }, sb);

        _writer.WriteLine(sb.ToString());
    }

    private static string GetLogLevelString(LogLevel logLevel) => logLevel.ToString();
}
