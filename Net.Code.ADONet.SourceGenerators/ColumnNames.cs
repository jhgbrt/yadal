using Microsoft.CodeAnalysis;

namespace Net.Code.ADONet.SourceGenerators
{
    /// <summary>
    /// The column names a generated mapper looks up. Pure functions of the symbols, shared by the generator
    /// (GetOrdinal calls and IMapFromDataRecord&lt;T&gt;.Columns) and analyzers that check SQL against a mapped type.
    /// </summary>
    internal static class ColumnNames
    {
        /// <summary>
        /// The column name for <paramref name="property"/>: the name in its <c>[Column]</c> attribute, or else the
        /// property name, transformed by <paramref name="convention"/> (the convention applies to <c>[Column]</c>
        /// names too).
        /// </summary>
        internal static string GetColumnName(IPropertySymbol property, NamingConvention convention)
            => GetDeclaredName(property).Transform(convention);

        /// <summary>
        /// The <c>ColumnNamingConvention</c> of the type's <c>[MapFromDataRecord]</c> attribute; PascalCase (no
        /// transformation) when it is not set.
        /// </summary>
        internal static NamingConvention GetNamingConvention(ITypeSymbol type) => (
                from a in type.GetAttributes()
                where a.AttributeClass?.Name == "MapFromDataRecordAttribute"
                let columnNamingConvention = (from n in a.NamedArguments
                                              where n.Key == "ColumnNamingConvention"
                                              select n.Value.Value).FirstOrDefault()
                select (NamingConvention?)((int?)columnNamingConvention)
                ).SingleOrDefault() ?? NamingConvention.PascalCase;

        // Only a [Column] attribute that is the property's single attribute renames it (unchanged generator behaviour).
        private static string GetDeclaredName(IPropertySymbol property) => property.GetAttributes() switch
        {
            [{ AttributeClass.Name: "ColumnAttribute", ConstructorArguments: [{ Value: string n }] }] => n,
            _ => property.Name
        };
    }
}
