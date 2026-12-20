using System.Runtime.CompilerServices;
using System.Threading;

namespace Net.Code.ADONet;

// Recording (see CommandRecording). When no recording is active, a command costs one null check more; the code
// below runs only for a recorded command.
public partial class CommandBuilder
{
    /// <summary>The Db that created this builder; its active recording, if any, records the commands.</summary>
    internal Db? Owner { get; init; }

    /// <summary>
    /// Runs before every execution: attaches the owner's transaction (see <see cref="AttachTransaction"/>), then
    /// starts a recording entry for this command, or returns null when no recording is active.
    /// </summary>
    private RecordedCommand? BeginEntry(RecordedCommandKind kind)
    {
        if (Owner is null)
            return null;
        AttachTransaction(Owner);
        return Owner.Recording?.Begin(kind, Command);
    }

    // The transaction this builder attached from its owner at its last execution, as opposed to one set with
    // InTransaction: it is replaced (or removed) once the owner's transaction has completed.
    private DbTransaction? _attachedTransaction;
    internal DbTransaction? AttachedTransaction { init => _attachedTransaction = value; }

    private void AttachTransaction(Db owner)
    {
        var requested = ReferenceEquals(Command.Transaction, _attachedTransaction) ? null : Command.Transaction;
        var transaction = owner.TransactionFor(requested);
        Command.Transaction = transaction;
        _attachedTransaction = requested is null ? transaction : null;
    }

    // The rows of a recorded reader: counted, and the entry completed when the enumeration ends or is disposed,
    // after the reader is closed (providers set output parameters then). prepare checks the result and returns the
    // mapping function. An exception thrown while reading or mapping completes the entry as failed.
    private static IEnumerable<T> RecordedRows<T>(DbDataReader reader, RecordedCommand entry, Func<DbDataReader, Func<IDataRecord, T>> prepare)
    {
        var rows = 0;
        try
        {
            var map = Prepare(reader, entry, prepare);
            while (Read(reader, entry))
            {
                rows++;
                yield return Map(reader, entry, map);
            }
        }
        finally
        {
            reader.Dispose();
            entry.CompleteRowsRead([rows]);
        }
    }

    private static async IAsyncEnumerable<T> RecordedRowsAsync<T>(DbDataReader reader, RecordedCommand entry, Func<DbDataReader, Func<IDataRecord, T>> prepare, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var rows = 0;
        try
        {
            var map = Prepare(reader, entry, prepare);
            while (await ReadAsync(reader, entry, cancellationToken).ConfigureAwait(false))
            {
                rows++;
                yield return Map(reader, entry, map);
            }
        }
        finally
        {
            await reader.DisposeAsync().ConfigureAwait(false);
            entry.CompleteRowsRead([rows]);
        }
    }

    // A mapping function that needs no check. A helper, so that the iterators that call it capture nothing when no
    // recording is active.
    private static Func<DbDataReader, Func<IDataRecord, T>> Unchecked<T>(Func<IDataRecord, T> map) => _ => map;

    // A try block that contains yield cannot have a catch clause, hence these helpers.
    private static Func<IDataRecord, T> Prepare<T>(DbDataReader reader, RecordedCommand entry, Func<DbDataReader, Func<IDataRecord, T>> prepare)
    {
        try
        {
            return prepare(reader);
        }
        catch (Exception e) when (entry.RecordFailure(e))
        {
            throw;
        }
    }

    private static bool Read(DbDataReader reader, RecordedCommand entry)
    {
        try
        {
            return reader.Read();
        }
        catch (Exception e) when (entry.RecordFailure(e))
        {
            throw;
        }
    }

    private static async Task<bool> ReadAsync(DbDataReader reader, RecordedCommand entry, CancellationToken cancellationToken)
    {
        try
        {
            return await reader.ReadAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception e) when (entry.RecordFailure(e))
        {
            throw;
        }
    }

    private static T Map<T>(DbDataReader reader, RecordedCommand entry, Func<IDataRecord, T> map)
    {
        try
        {
            return map(reader);
        }
        catch (Exception e) when (entry.RecordFailure(e))
        {
            throw;
        }
    }

    private async Task<DbDataReader> RecordedReaderAsync(RecordedCommand entry, CancellationToken cancellationToken)
    {
        var reader = await ExecuteAsync.Reader(entry, cancellationToken).ConfigureAwait(false);
        entry.CompleteUnknown();
        return reader;
    }
}
