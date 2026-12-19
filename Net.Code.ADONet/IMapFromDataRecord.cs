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
}
