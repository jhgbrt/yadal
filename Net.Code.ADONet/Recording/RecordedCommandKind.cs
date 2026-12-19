namespace Net.Code.ADONet;

/// <summary>
/// How a recorded command was executed.
/// </summary>
public enum RecordedCommandKind
{
    /// <summary>The command returned a data reader (AsEnumerable, Single, AsMultiResultSet, AsReader, ...).</summary>
    Reader,
    /// <summary>The command returned a single value (AsScalar).</summary>
    Scalar,
    /// <summary>The command returned the number of rows affected (AsNonQuery, Execute).</summary>
    NonQuery,
    /// <summary>A CRUD helper ran several commands with the same text as one batch.</summary>
    Batch,
    /// <summary>Rows were written with SQL Server bulk copy.</summary>
    BulkCopy
}
