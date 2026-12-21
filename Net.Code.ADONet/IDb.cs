using System.Threading;

namespace Net.Code.ADONet;

/// <summary>
/// A database: its connection, and the commands (<see cref="Sql(string)"/>, <see cref="StoredProcedure(string)"/>)
/// that run on it. <see cref="Db"/> implements it.
/// </summary>
public interface IDb : IDisposable, IAsyncDisposable
{
    /// <summary>
    /// Open a connection to the database. Not required.
    /// </summary>
    void Connect();
    /// <summary>
    /// Disconnect from the database.
    /// </summary>
    void Disconnect();
    /// <summary>
    /// Open a connection to the database. Not required.
    /// </summary>
    Task ConnectAsync(CancellationToken cancellationToken = default);
    /// <summary>
    /// The actual DbConnection (which will be open)
    /// </summary>
    DbConnection Connection { get; }
    /// <summary>
    /// The ADO.Net connection string
    /// </summary>
    string ConnectionString { get; }
    /// <summary>
    /// Opens the connection if needed and begins a transaction on it. Until the transaction is committed, rolled
    /// back or disposed through the returned scope, every command this Db executes runs in it, without
    /// <see cref="CommandBuilder.InTransaction"/> or a transaction argument. Throws
    /// <see cref="InvalidOperationException"/> when a transaction begun through this Db is active.
    /// </summary>
    /// <param name="isolationLevel">the isolation level; the provider's default when unspecified</param>
    /// <returns>the scope of the transaction; the caller commits or rolls it back, and disposes it</returns>
    IDbTransactionScope BeginTransaction(IsolationLevel isolationLevel = IsolationLevel.Unspecified);
    /// <summary>
    /// Opens the connection if needed and begins a transaction on it, asynchronously. See
    /// <see cref="BeginTransaction(IsolationLevel)"/>.
    /// </summary>
    ValueTask<IDbTransactionScope> BeginTransactionAsync(IsolationLevel isolationLevel = IsolationLevel.Unspecified, CancellationToken cancellationToken = default);
    /// <summary>
    /// Create a SQL query command builder
    /// </summary>
    /// <param name="sqlQuery"></param>
    /// <returns>a CommandBuilder instance</returns>
    CommandBuilder Sql(string sqlQuery);
    /// <summary>
    /// Create a Stored Procedure command
    /// </summary>
    /// <param name="sprocName">name of the stored procedure</param>
    /// <returns>a CommandBuilder instance</returns>
    CommandBuilder StoredProcedure(string sprocName);
    /// <summary>
    /// Create a SQL command and execute it immediately (non query)
    /// </summary>
    /// <param name="command"></param>
    int Execute(string command);
    /// <summary>
    /// DB name mapping convention
    /// </summary>
    MappingConvention MappingConvention { get; }
    /// <summary>
    /// Starts recording the commands this Db executes, until the returned recording is disposed: their text,
    /// parameters and outcome. Meant for tests. Throws <see cref="InvalidOperationException"/> when a recording
    /// on this Db is active.
    /// </summary>
    /// <param name="options">what the text of the recording shows; values are included by default</param>
    CommandRecording StartRecording(RecordingOptions? options = null);
}
