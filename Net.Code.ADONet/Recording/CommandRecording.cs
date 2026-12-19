namespace Net.Code.ADONet;

/// <summary>
/// The commands a <see cref="Db"/> executed while the recording was active. Dispose it to stop recording; the
/// entries recorded so far stay readable. Meant for tests: it keeps every command in memory.
/// </summary>
public sealed class CommandRecording : IDisposable
{
    private readonly object _lock = new();
    private readonly List<RecordedCommand> _commands = [];
    private readonly Action<CommandRecording>? _onDispose;
    private bool _disposed;

    internal CommandRecording(RecordingOptions? options, Action<CommandRecording>? onDispose = null)
    {
        Options = options ?? new RecordingOptions();
        _onDispose = onDispose;
    }

    /// <summary>The options this recording was started with.</summary>
    public RecordingOptions Options { get; }

    /// <summary>True until the recording is disposed.</summary>
    public bool IsRecording
    {
        get { lock (_lock) return !_disposed; }
    }

    /// <summary>The recorded entries in execution order (a snapshot).</summary>
    public IReadOnlyList<RecordedCommand> Commands
    {
        get { lock (_lock) return _commands.ToArray(); }
    }

    /// <summary>
    /// The recording as stable text for approval and snapshot tests: per entry a header line
    /// (<c>#sequence kind CommandType: outcome</c>), the command text and one line per parameter
    /// (<c>name (DbType, direction) = value</c>); entries separated by an empty line. Invariant culture,
    /// <c>\n</c> line endings, no elapsed times.
    /// </summary>
    public string ToText() => RecordingTextFormatter.Format(Commands, Options);

    /// <summary>Stops recording. Commands executed afterwards are not recorded.</summary>
    public void Dispose()
    {
        lock (_lock)
        {
            if (_disposed) return;
            _disposed = true;
        }
        _onDispose?.Invoke(this);
    }

    /// <summary>Starts an entry for a single command; null when the recording is disposed.</summary>
    internal RecordedCommand? Begin(RecordedCommandKind kind, IDbCommand command)
    {
        var entry = Begin(kind, command.CommandType, command.CommandText ?? "", RecordedParameter.From(command.Parameters));
        entry?.CaptureOutputOnCompletion(command.Parameters);
        return entry;
    }

    /// <summary>Starts an entry for a single command; null when the recording is disposed.</summary>
    internal RecordedCommand? Begin(RecordedCommandKind kind, CommandType commandType, string commandText, IReadOnlyList<RecordedParameter> parameters)
        => Add(sequence => RecordedCommand.Single(sequence, kind, commandType, commandText, parameters));

    /// <summary>Starts a batch entry with one parameter set per command; null when the recording is disposed.</summary>
    internal RecordedCommand? BeginBatch(CommandType commandType, string commandText, IReadOnlyList<IReadOnlyList<RecordedParameter>> parameterSets)
        => Add(sequence => RecordedCommand.Batch(sequence, commandType, commandText, parameterSets));

    /// <summary>Starts a bulk copy entry; complete it with <c>CompleteNonQuery(rowCount)</c>. Null when the recording is disposed.</summary>
    internal RecordedCommand? BeginBulkCopy(string table, IReadOnlyList<string> columns)
        => Add(sequence => RecordedCommand.BulkCopy(sequence, table, columns));

    private RecordedCommand? Add(Func<int, RecordedCommand> create)
    {
        lock (_lock)
        {
            if (_disposed) return null;
            var entry = create(_commands.Count + 1);
            _commands.Add(entry);
            return entry;
        }
    }
}
