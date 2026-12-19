namespace Net.Code.ADONet;

/// <summary>
/// A parameter of a recorded command, as it was when the command was executed.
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

    internal static RecordedParameter[] From(IDataParameterCollection parameters)
    {
        if (parameters.Count == 0) return [];
        var result = new RecordedParameter[parameters.Count];
        for (var i = 0; i < result.Length; i++)
            result[i] = From((IDataParameter)parameters[i]!);
        return result;
    }

    /// <summary>The parameter name, as given to the command.</summary>
    public string Name { get; }
    /// <summary>The parameter type.</summary>
    public DbType DbType { get; }
    /// <summary>The parameter direction.</summary>
    public ParameterDirection Direction { get; }
    /// <summary>The value when the command was started (<see cref="DBNull.Value"/> or null for NULL).</summary>
    public object? Value { get; }
}
