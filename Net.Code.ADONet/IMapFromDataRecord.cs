namespace Net.Code.ADONet;

/// <summary>
/// A type that maps itself from a data record. The source generator implements it (explicitly) for every
/// <c>partial</c> type marked <see cref="MapFromDataRecordAttribute"/>; the generic read methods of
/// <see cref="CommandBuilder"/>, such as <see cref="CommandBuilder.AsEnumerable{T}()"/>, require it.
/// </summary>
/// <typeparam name="T">the type itself</typeparam>
public interface IMapFromDataRecord<T> where T : IMapFromDataRecord<T>
{
    /// <summary>
    /// Maps the current row of <paramref name="record"/> to a new instance of <typeparamref name="T"/>.
    /// </summary>
    static abstract T Map(IDataRecord record);

    /// <summary>
    /// The columns that <see cref="Map"/> reads, one per mapped property. The generic read methods check them
    /// against the result before the first row, and throw <see cref="MappingException"/> on a mismatch.
    /// </summary>
    static abstract IReadOnlyList<MappedColumn> Columns { get; }
}

/// <summary>
/// A column that a mapped type reads.
/// </summary>
/// <param name="Name">The column name, as the mapper looks it up (after <c>[Column]</c> and the naming convention).</param>
/// <param name="Type">The property's type, without <see cref="Nullable{T}"/>.</param>
/// <param name="Nullable">Whether the property accepts <c>NULL</c>.</param>
public sealed record MappedColumn(string Name, Type Type, bool Nullable);
