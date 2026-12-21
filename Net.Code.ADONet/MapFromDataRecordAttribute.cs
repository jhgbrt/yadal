namespace Net.Code.ADONet;

/// <summary>
/// Marks a partial class for the source generator, which writes its mapper from <see cref="IDataRecord"/> and
/// implements <see cref="IMapFromDataRecord{T}"/>.
/// </summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false)]
public class MapFromDataRecordAttribute : Attribute
{
    /// <summary>How the generated mapper names the column of each property.</summary>
    public NamingConvention ColumnNamingConvention { get; set; } = NamingConvention.PascalCase;
}

/// <summary>How a generated mapper derives a column name from a property name.</summary>
public enum NamingConvention
{
    /// <summary>The property name as is: <c>BirthDate</c>.</summary>
    PascalCase = 0,
    /// <summary>Lower case with underscores: <c>birth_date</c>.</summary>
    lowercase = 1,
    /// <summary>Upper case with underscores: <c>BIRTH_DATE</c>.</summary>
    UPPERCASE = 2
}
