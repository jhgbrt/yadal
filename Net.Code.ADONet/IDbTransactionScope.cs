using System.Threading;

namespace Net.Code.ADONet;

/// <summary>
/// A transaction begun through <see cref="IDb.BeginTransaction"/>. While it is active, every command the Db executes
/// runs in it. Commit or roll it back through this object, and dispose it: disposing a transaction that was neither
/// committed nor rolled back rolls it back. Either way, the Db stops using the transaction and a new one can begin.
/// </summary>
public interface IDbTransactionScope : IDisposable, IAsyncDisposable
{
    /// <summary>
    /// The provider's transaction, for code that works on the connection directly (Dapper, a provider-specific API).
    /// End the transaction through this scope, not through this object: some providers (Npgsql, MySqlConnector) do
    /// not let the Db see that a transaction they committed directly has ended.
    /// </summary>
    DbTransaction Transaction { get; }

    /// <summary>True once the transaction was committed, rolled back or disposed through this scope.</summary>
    bool IsCompleted { get; }

    /// <summary>Commits the transaction and disposes it.</summary>
    void Commit();

    /// <summary>Commits the transaction and disposes it, asynchronously.</summary>
    Task CommitAsync(CancellationToken cancellationToken = default);

    /// <summary>Rolls the transaction back and disposes it.</summary>
    void Rollback();

    /// <summary>Rolls the transaction back and disposes it, asynchronously.</summary>
    Task RollbackAsync(CancellationToken cancellationToken = default);
}

internal sealed class DbTransactionScope(Db owner, DbTransaction transaction) : IDbTransactionScope
{
    public DbTransaction Transaction => transaction;

    public bool IsCompleted { get; private set; }

    public void Commit()
    {
        ThrowIfCompleted();
        transaction.Commit();
        End();
        transaction.Dispose();
    }

    public async Task CommitAsync(CancellationToken cancellationToken = default)
    {
        ThrowIfCompleted();
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        End();
        await transaction.DisposeAsync().ConfigureAwait(false);
    }

    public void Rollback()
    {
        ThrowIfCompleted();
        transaction.Rollback();
        End();
        transaction.Dispose();
    }

    public async Task RollbackAsync(CancellationToken cancellationToken = default)
    {
        ThrowIfCompleted();
        await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
        End();
        await transaction.DisposeAsync().ConfigureAwait(false);
    }

    // The provider rolls back a transaction that is disposed before it is committed or rolled back.
    public void Dispose()
    {
        if (IsCompleted) return;
        End();
        transaction.Dispose();
    }

    public async ValueTask DisposeAsync()
    {
        if (IsCompleted) return;
        End();
        await transaction.DisposeAsync().ConfigureAwait(false);
    }

    private void End()
    {
        IsCompleted = true;
        owner.Ended(this);
    }

    private void ThrowIfCompleted()
    {
        if (IsCompleted)
            throw new InvalidOperationException("The transaction was already committed, rolled back or disposed.");
    }
}
