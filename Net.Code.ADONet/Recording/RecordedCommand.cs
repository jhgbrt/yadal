using System.Diagnostics;

namespace Net.Code.ADONet;

/// <summary>
/// One entry of a <see cref="CommandRecording"/>: what ran and what it did.
/// </summary>
public sealed class RecordedCommand
{
    private static readonly IReadOnlyList<RecordedParameter> NoParameters = Array.Empty<RecordedParameter>();
    private static readonly IReadOnlyList<IReadOnlyList<RecordedParameter>> NoParameterSets = Array.Empty<IReadOnlyList<RecordedParameter>>();
    private static readonly IReadOnlyList<string> NoColumns = Array.Empty<string>();

    private readonly long _startTimestamp;

    // for Output, InputOutput and ReturnValue parameters: the command's parameters, read again on completion
    private IDataParameterCollection? _outputSource;

    private RecordedCommand(
        int sequence,
        RecordedCommandKind kind,
        CommandType commandType,
        string commandText,
        IReadOnlyList<RecordedParameter> parameters,
        IReadOnlyList<IReadOnlyList<RecordedParameter>> parameterSets,
        IReadOnlyList<string> columns)
    {
        Sequence = sequence;
        Kind = kind;
        CommandType = commandType;
        CommandText = commandText;
        Parameters = parameters;
        ParameterSets = parameterSets;
        Columns = columns;
        _startTimestamp = Stopwatch.GetTimestamp();
    }

    internal static RecordedCommand Single(int sequence, RecordedCommandKind kind, CommandType commandType, string commandText, IReadOnlyList<RecordedParameter> parameters)
        => new(sequence, kind, commandType, commandText, parameters, NoParameterSets, NoColumns);

    internal static RecordedCommand Batch(int sequence, CommandType commandType, string commandText, IReadOnlyList<IReadOnlyList<RecordedParameter>> parameterSets)
        => new(sequence, RecordedCommandKind.Batch, commandType, commandText, NoParameters, parameterSets, NoColumns);

    internal static RecordedCommand BulkCopy(int sequence, string table, IReadOnlyList<string> columns)
        => new(sequence, RecordedCommandKind.BulkCopy, CommandType.TableDirect, table, NoParameters, NoParameterSets, columns);

    /// <summary>
    /// Reads the values of the Output, InputOutput and ReturnValue parameters again from <paramref name="source"/>
    /// when the entry completes with a result; <see cref="Parameters"/> must be the array copied from it.
    /// </summary>
    internal void CaptureOutputOnCompletion(IDataParameterCollection source)
    {
        foreach (var p in Parameters)
        {
            if (p.Direction != ParameterDirection.Input)
            {
                _outputSource = source;
                return;
            }
        }
    }

    /// <summary>The position of this entry in the recording, starting at 1.</summary>
    public int Sequence { get; }

    /// <summary>How the command was executed.</summary>
    public RecordedCommandKind Kind { get; }

    /// <summary>The command type. <see cref="CommandType.TableDirect"/> for a bulk copy.</summary>
    public CommandType CommandType { get; }

    /// <summary>The command text. For a bulk copy, the destination table.</summary>
    public string CommandText { get; }

    /// <summary>
    /// The parameters of the command. Empty for a batch (see <see cref="ParameterSets"/>) and a bulk copy.
    /// Input parameters have the value they had when the command started; Output, InputOutput and ReturnValue
    /// parameters the value after execution, when the entry completed with a result.
    /// </summary>
    public IReadOnlyList<RecordedParameter> Parameters { get; }

    /// <summary>For a batch, the parameters of each command in the batch; empty for other kinds.</summary>
    public IReadOnlyList<IReadOnlyList<RecordedParameter>> ParameterSets { get; }

    /// <summary>The number of commands: the number of parameter sets for a batch, 1 otherwise.</summary>
    public int CommandCount => Kind == RecordedCommandKind.Batch ? ParameterSets.Count : 1;

    /// <summary>For a bulk copy, the destination column names; empty for other kinds.</summary>
    public IReadOnlyList<string> Columns { get; }

    /// <summary>True when the outcome of the command is known or the command failed.</summary>
    public bool IsCompleted { get; private set; }

    /// <summary>
    /// The rows affected for a non-query or a batch, as returned by the provider; the rows copied for a bulk copy.
    /// Null for other kinds, when the command failed or is not completed.
    /// </summary>
    public int? RowsAffected { get; private set; }

    /// <summary>
    /// For a reader, the rows read per result set. Null when unknown (a reader returned by AsReader), when the command
    /// failed or is not completed.
    /// </summary>
    public IReadOnlyList<int>? RowsRead { get; private set; }

    /// <summary>
    /// For a scalar, the value as the provider returned it, before conversion to the type asked for
    /// (null or <see cref="DBNull.Value"/> for NULL).
    /// </summary>
    public object? ScalarValue { get; private set; }

    /// <summary>The type of the exception thrown by the execution, or null when it did not fail.</summary>
    public Type? ExceptionType { get; private set; }

    /// <summary>The time from the start of the execution to its completion. Not part of <see cref="CommandRecording.ToText"/>.</summary>
    public TimeSpan Elapsed { get; private set; }

    // Completion: the first call wins, later calls (e.g. a dispose after the end of an enumeration) are ignored.

    internal void CompleteNonQuery(int rowsAffected)
    {
        if (!TryComplete(captureOutput: true)) return;
        RowsAffected = rowsAffected;
    }

    internal void CompleteScalar(object? value)
    {
        if (!TryComplete(captureOutput: true)) return;
        ScalarValue = value;
    }

    internal void CompleteRowsRead(IReadOnlyList<int> rowsPerResultSet)
    {
        if (!TryComplete(captureOutput: true)) return;
        RowsRead = rowsPerResultSet.ToArray();
    }

    internal void CompleteUnknown() => TryComplete(captureOutput: false);

    internal void Fail(Exception exception)
    {
        if (!TryComplete(captureOutput: false)) return;
        ExceptionType = exception.GetType();
    }

    /// <summary>Records the failure and returns false, for an exception filter: the exception is not caught.</summary>
    internal bool RecordFailure(Exception exception)
    {
        Fail(exception);
        return false;
    }

    private bool TryComplete(bool captureOutput)
    {
        if (IsCompleted) return false;
        IsCompleted = true;
        if (captureOutput && _outputSource is { } source && Parameters is RecordedParameter[] parameters)
        {
            for (var i = 0; i < parameters.Length && i < source.Count; i++)
            {
                if (parameters[i].Direction != ParameterDirection.Input && source[i] is IDataParameter p)
                    parameters[i] = parameters[i].WithValue(p.Value);
            }
        }
        _outputSource = null;
        var ticks = (Stopwatch.GetTimestamp() - _startTimestamp) * ((double)TimeSpan.TicksPerSecond / Stopwatch.Frequency);
        Elapsed = TimeSpan.FromTicks((long)ticks);
        return true;
    }
}
