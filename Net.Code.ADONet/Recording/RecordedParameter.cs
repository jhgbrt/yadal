namespace Net.Code.ADONet;

/// <summary>
/// A parameter of a recorded command.
/// </summary>
public sealed class RecordedParameter
{
    internal RecordedParameter(string name, DbType dbType, ParameterDirection direction, object? value)
    {
        Name = name;
        DbType = dbType;
        Direction = direction;
        Value = value;
    }

    internal static RecordedParameter From(IDataParameter parameter)
        => new(parameter.ParameterName ?? "", parameter.DbType, parameter.Direction, parameter.Value);

    internal RecordedParameter WithValue(object? value) => new(Name, DbType, Direction, value);

    internal static RecordedParameter[][] From(DbBatchCommandCollection commands)
    {
        var result = new RecordedParameter[commands.Count][];
        for (var i = 0; i < result.Length; i++)
            result[i] = From(commands[i].Parameters);
        return result;
    }

    internal static RecordedParameter[] From(IDataParameterCollection parameters)
    {
        if (parameters.Count == 0) return [];
        var result = new RecordedParameter[parameters.Count];
        for (var i = 0; i < result.Length; i++)
            result[i] = From((IDataParameter)parameters[i]!);
        return result;
    }

    /// <summary>The parameter name, as given to the command: with a prefix such as <c>@</c> only if it was given one.</summary>
    public string Name { get; }
    /// <summary>The parameter type.</summary>
    public DbType DbType { get; }
    /// <summary>The parameter direction.</summary>
    public ParameterDirection Direction { get; }
    /// <summary>
    /// The value (<see cref="DBNull.Value"/> or null for NULL): for an Input parameter, the value when the command
    /// started; for an Output, InputOutput or ReturnValue parameter, the value after execution when the entry
    /// completed with a result, else the value when the command started.
    /// </summary>
    public object? Value { get; }
}
