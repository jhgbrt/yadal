using Microsoft.CodeAnalysis;

namespace Net.Code.ADONet.SourceGenerators.Sql;

/// <summary>The column names a generated mapper reads, from the generator's own model (<see cref="MapperInfo"/>), so the
/// analyzer and the generated <c>GetOrdinal</c> calls cannot disagree.</summary>
internal static class MappedColumns
{
    /// <summary>The column names, or null when the generator generates no mapper for the type (an unsupported property)
    /// or its model cannot be built.</summary>
    public static IReadOnlyList<string>? Of(ITypeSymbol type)
    {
        try
        {
            var properties = new MapperInfo(type).Properties.ToList();
            if (properties.Any(p => p.Getter is null)) return null;
            // ColumnName already has [Column] and the naming convention applied
            return properties.Select(p => p.ColumnName).ToList();
        }
        catch (InvalidOperationException)
        {
            // a record without exactly one constructor that takes all its init-only properties (Single() in MapperInfo),
            // e.g. a non-positional record: the generator cannot map it either
            return null;
        }
    }
}
