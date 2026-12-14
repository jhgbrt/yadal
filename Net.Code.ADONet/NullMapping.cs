namespace Net.Code.ADONet;

internal static class NullMapping
{
    /// <summary>
    /// The exception for a NULL in a column that maps to a non-nullable value type. The same type as
    /// <see cref="ConvertTo{T}"/> throws, with the column and type in the message.
    /// </summary>
    public static NullReferenceException NotNullable(string column, Type type)
        => new($"Column '{column}' is NULL, but the {type.Name} member it maps to is a non-nullable value type. Make that member nullable (e.g. int?), or filter or replace NULL in the query.");
}
