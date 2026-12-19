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
            var mapper = new MapperInfo(type);
            var properties = mapper.Properties.ToList();
            if (properties.Any(p => p.Getter is null)) return null;
            return properties.Select(p => p.ColumnName.Transform(mapper.NamingConvention)).ToList();
        }
        catch (InvalidOperationException)
        {
            // a record whose constructor the generator cannot pick (Single() in MapperInfo)
            return null;
        }
    }
}
