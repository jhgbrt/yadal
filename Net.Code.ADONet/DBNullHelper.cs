namespace Net.Code.ADONet;

/// <summary>Converts between null and <see cref="DBNull"/>.</summary>
public static class DBNullHelper
{
    /// <summary>Whether a value is null or <see cref="DBNull"/>.</summary>
    /// <param name="o">The value.</param>
    public static bool IsNull(object? o) => o == null || DBNull.Value.Equals(o);
    /// <summary>A value read from the database, with <see cref="DBNull"/> as null.</summary>
    /// <param name="o">The value read from the database.</param>
    public static object? FromDb(object? o) => IsNull(o) ? null : o;
    /// <summary>A value to send to the database, with null as <see cref="DBNull"/>.</summary>
    /// <param name="o">The value.</param>
    public static object ToDb(object? o) => IsNull(o) ? DBNull.Value : o!;
}
