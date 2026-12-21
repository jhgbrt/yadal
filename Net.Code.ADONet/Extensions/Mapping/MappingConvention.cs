namespace Net.Code.ADONet;
/// <summary>
/// How .NET names map to database names.
/// </summary>
/// <param name="ToDb">Turns a property or type name into a column or table name (e.g. OrderDate to ORDER_DATE).</param>
/// <param name="FromDb">
/// Turns a column name into a .NET name (e.g. ORDER_DATE to OrderDate). Used when mapping rows: a column that
/// matches no property through <paramref name="ToDb"/> is matched by comparing the .NET names, ignoring case.
/// </param>
/// <param name="Escape">The parameter prefix in SQL, such as '@' or ':'.</param>
/// <remarks>
/// Conventions are compared by their delegates. Create a convention (or a <see cref="DbConfig"/>) once and reuse it:
/// a new one with new lambdas for every Db defeats the caches that are kept per convention.
/// </remarks>
public record struct MappingConvention(Func<string, string> ToDb, Func<string, string> FromDb, char Escape)
{
    /// <summary>
    /// Maps column names to property names by name, without transformation: database artefacts are named like
    /// the .Net objects. Columns are matched exactly first, then case-insensitively.
    /// </summary>
    public static readonly MappingConvention Default = new(StringExtensions.NoOp, StringExtensions.NoOp, '@');

    /// <summary>The parameter name for a name, with the escape character in front, such as <c>@Id</c>.</summary>
    /// <param name="s">The name.</param>
    public string Parameter(string s) => $"{Escape}{s}";
}
