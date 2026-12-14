using System.Diagnostics.CodeAnalysis;
using System.Threading;

namespace Net.Code.ADONet;

/// <summary>
/// Simple CRUD helpers. Table and column names follow the mapping convention of the database
/// ([Table] and [Column] attributes override them); the key is the property marked with [Key],
/// or else the property named 'Id' or '{TypeName}Id'. Overloads with a <see cref="DbTransaction"/> run
/// the statements in that transaction, which some providers (SqlClient) require when one is active.
/// </summary>
public static class DbExtensions
{
    extension(IDb db)
    {
        /// <summary>
        /// Insert a list of items. When the provider supports it, the statements are sent in batches.
        /// </summary>
        [RequiresUnreferencedCode(Trimming.ReflectionMessage)]
        [RequiresDynamicCode(Trimming.DynamicCodeMessage)]
        public void Insert<T>(IEnumerable<T> items) => db.Insert(items, null);
        /// <summary>
        /// Insert a list of items in the given transaction (on the Db's connection), or without one when it is null.
        /// </summary>
        [RequiresUnreferencedCode(Trimming.ReflectionMessage)]
        [RequiresDynamicCode(Trimming.DynamicCodeMessage)]
        public void Insert<T>(IEnumerable<T> items, DbTransaction? transaction) => Do(db, QueryFactory<T>.INSERT(db.MappingConvention), QueryFactory<T>.InsertParameters(items), transaction);
        /// <summary>
        /// Insert a list of items. When the provider supports it, the statements are sent in batches.
        /// </summary>
        [RequiresUnreferencedCode(Trimming.ReflectionMessage)]
        [RequiresDynamicCode(Trimming.DynamicCodeMessage)]
        public ValueTask InsertAsync<T>(IEnumerable<T> items) => db.InsertAsync(items, CancellationToken.None);
        /// <summary>
        /// Insert a list of items. When the provider supports it, the statements are sent in batches.
        /// </summary>
        [RequiresUnreferencedCode(Trimming.ReflectionMessage)]
        [RequiresDynamicCode(Trimming.DynamicCodeMessage)]
        public ValueTask InsertAsync<T>(IEnumerable<T> items, CancellationToken cancellationToken) => db.InsertAsync(items, null, cancellationToken);
        /// <summary>
        /// Insert a list of items in the given transaction (on the Db's connection), or without one when it is null.
        /// </summary>
        [RequiresUnreferencedCode(Trimming.ReflectionMessage)]
        [RequiresDynamicCode(Trimming.DynamicCodeMessage)]
        public ValueTask InsertAsync<T>(IEnumerable<T> items, DbTransaction? transaction, CancellationToken cancellationToken) => DoAsync(db, QueryFactory<T>.INSERT(db.MappingConvention), QueryFactory<T>.InsertParameters(items), transaction, cancellationToken);
        /// <summary>
        /// Update a list of items. When the provider supports it, the statements are sent in batches.
        /// </summary>
        [RequiresUnreferencedCode(Trimming.ReflectionMessage)]
        [RequiresDynamicCode(Trimming.DynamicCodeMessage)]
        public void Update<T>(IEnumerable<T> items) => db.Update(items, null);
        /// <summary>
        /// Update a list of items in the given transaction (on the Db's connection), or without one when it is null.
        /// </summary>
        [RequiresUnreferencedCode(Trimming.ReflectionMessage)]
        [RequiresDynamicCode(Trimming.DynamicCodeMessage)]
        public void Update<T>(IEnumerable<T> items, DbTransaction? transaction) => Do(db, QueryFactory<T>.UPDATE(db.MappingConvention), QueryFactory<T>.UpdateParameters(items), transaction);
        /// <summary>
        /// Update a list of items. When the provider supports it, the statements are sent in batches.
        /// </summary>
        [RequiresUnreferencedCode(Trimming.ReflectionMessage)]
        [RequiresDynamicCode(Trimming.DynamicCodeMessage)]
        public ValueTask UpdateAsync<T>(IEnumerable<T> items) => db.UpdateAsync(items, CancellationToken.None);
        /// <summary>
        /// Update a list of items. When the provider supports it, the statements are sent in batches.
        /// </summary>
        [RequiresUnreferencedCode(Trimming.ReflectionMessage)]
        [RequiresDynamicCode(Trimming.DynamicCodeMessage)]
        public ValueTask UpdateAsync<T>(IEnumerable<T> items, CancellationToken cancellationToken) => db.UpdateAsync(items, null, cancellationToken);
        /// <summary>
        /// Update a list of items in the given transaction (on the Db's connection), or without one when it is null.
        /// </summary>
        [RequiresUnreferencedCode(Trimming.ReflectionMessage)]
        [RequiresDynamicCode(Trimming.DynamicCodeMessage)]
        public ValueTask UpdateAsync<T>(IEnumerable<T> items, DbTransaction? transaction, CancellationToken cancellationToken) => DoAsync(db, QueryFactory<T>.UPDATE(db.MappingConvention), QueryFactory<T>.UpdateParameters(items), transaction, cancellationToken);

        /// <summary>
        /// Select all items from a table
        /// </summary>
        [RequiresUnreferencedCode(Trimming.ReflectionMessage)]
        [RequiresDynamicCode(Trimming.DynamicCodeMessage)]
        public List<T> SelectAll<T>() => db.SelectAll<T>(null);
        /// <summary>
        /// Select all items from a table, in the given transaction (on the Db's connection), or without one when it is null.
        /// </summary>
        [RequiresUnreferencedCode(Trimming.ReflectionMessage)]
        [RequiresDynamicCode(Trimming.DynamicCodeMessage)]
        public List<T> SelectAll<T>(DbTransaction? transaction) => db.Sql(QueryFactory<T>.SELECTALL(db.MappingConvention)).InTransactionOrNot(transaction).AsEnumerable<T>().ToList();
        /// <summary>
        /// Select all items from a table
        /// </summary>
        [RequiresUnreferencedCode(Trimming.ReflectionMessage)]
        [RequiresDynamicCode(Trimming.DynamicCodeMessage)]
        public IAsyncEnumerable<T> SelectAllAsync<T>() => db.SelectAllAsync<T>(CancellationToken.None);
        /// <summary>
        /// Select all items from a table
        /// </summary>
        [RequiresUnreferencedCode(Trimming.ReflectionMessage)]
        [RequiresDynamicCode(Trimming.DynamicCodeMessage)]
        public IAsyncEnumerable<T> SelectAllAsync<T>(CancellationToken cancellationToken) => db.SelectAllAsync<T>(null, cancellationToken);
        /// <summary>
        /// Select all items from a table, in the given transaction (on the Db's connection), or without one when it is null.
        /// </summary>
        [RequiresUnreferencedCode(Trimming.ReflectionMessage)]
        [RequiresDynamicCode(Trimming.DynamicCodeMessage)]
        public IAsyncEnumerable<T> SelectAllAsync<T>(DbTransaction? transaction, CancellationToken cancellationToken) => db.Sql(QueryFactory<T>.SELECTALL(db.MappingConvention)).InTransactionOrNot(transaction).AsEnumerableAsync<T>(cancellationToken);

        /// <summary>
        /// Select a single item.
        /// </summary>
        [RequiresUnreferencedCode(Trimming.ReflectionMessage)]
        [RequiresDynamicCode(Trimming.DynamicCodeMessage)]
        public T? SelectOne<T>(object key) => db.SelectOne<T>(key, null);
        /// <summary>
        /// Select a single item, in the given transaction (on the Db's connection), or without one when it is null.
        /// </summary>
        [RequiresUnreferencedCode(Trimming.ReflectionMessage)]
        [RequiresDynamicCode(Trimming.DynamicCodeMessage)]
        public T? SelectOne<T>(object key, DbTransaction? transaction) => db
            .Sql(QueryFactory<T>.SELECTONE(db.MappingConvention))
            .InTransactionOrNot(transaction)
            .WithKey(QueryFactory<T>.ToKey(key))
            .AsEnumerable<T>().FirstOrDefault();
        /// <summary>
        /// Select a single item.
        /// </summary>
        [RequiresUnreferencedCode(Trimming.ReflectionMessage)]
        [RequiresDynamicCode(Trimming.DynamicCodeMessage)]
        public ValueTask<T?> SelectOneAsync<T>(object key) => db.SelectOneAsync<T>(key, CancellationToken.None);
        /// <summary>
        /// Select a single item.
        /// </summary>
        [RequiresUnreferencedCode(Trimming.ReflectionMessage)]
        [RequiresDynamicCode(Trimming.DynamicCodeMessage)]
        public ValueTask<T?> SelectOneAsync<T>(object key, CancellationToken cancellationToken) => db.SelectOneAsync<T>(key, null, cancellationToken);
        /// <summary>
        /// Select a single item, in the given transaction (on the Db's connection), or without one when it is null.
        /// </summary>
        [RequiresUnreferencedCode(Trimming.ReflectionMessage)]
        [RequiresDynamicCode(Trimming.DynamicCodeMessage)]
        public ValueTask<T?> SelectOneAsync<T>(object key, DbTransaction? transaction, CancellationToken cancellationToken) => AsyncEnumerableHelpers.FirstOrDefaultAsync(
            db.Sql(QueryFactory<T>.SELECTONE(db.MappingConvention))
              .InTransactionOrNot(transaction)
              .WithKey(QueryFactory<T>.ToKey(key))
              .AsEnumerableAsync<T>(cancellationToken),
            cancellationToken);

        /// <summary>
        /// Delete a list of items. When the provider supports it, the statements are sent in batches.
        /// </summary>
        [RequiresUnreferencedCode(Trimming.ReflectionMessage)]
        [RequiresDynamicCode(Trimming.DynamicCodeMessage)]
        public void Delete<T>(IEnumerable<T> items) => db.Delete(items, null);
        /// <summary>
        /// Delete a list of items in the given transaction (on the Db's connection), or without one when it is null.
        /// </summary>
        [RequiresUnreferencedCode(Trimming.ReflectionMessage)]
        [RequiresDynamicCode(Trimming.DynamicCodeMessage)]
        public void Delete<T>(IEnumerable<T> items, DbTransaction? transaction) => Do(db, QueryFactory<T>.DELETE(db.MappingConvention), QueryFactory<T>.DeleteParameters(items), transaction);
        /// <summary>
        /// Delete a list of items. When the provider supports it, the statements are sent in batches.
        /// </summary>
        [RequiresUnreferencedCode(Trimming.ReflectionMessage)]
        [RequiresDynamicCode(Trimming.DynamicCodeMessage)]
        public Task DeleteAsync<T>(IEnumerable<T> items) => db.DeleteAsync(items, CancellationToken.None);
        /// <summary>
        /// Delete a list of items. When the provider supports it, the statements are sent in batches.
        /// </summary>
        [RequiresUnreferencedCode(Trimming.ReflectionMessage)]
        [RequiresDynamicCode(Trimming.DynamicCodeMessage)]
        public Task DeleteAsync<T>(IEnumerable<T> items, CancellationToken cancellationToken) => db.DeleteAsync(items, null, cancellationToken);
        /// <summary>
        /// Delete a list of items in the given transaction (on the Db's connection), or without one when it is null.
        /// </summary>
        [RequiresUnreferencedCode(Trimming.ReflectionMessage)]
        [RequiresDynamicCode(Trimming.DynamicCodeMessage)]
        public async Task DeleteAsync<T>(IEnumerable<T> items, DbTransaction? transaction, CancellationToken cancellationToken) => await DoAsync(db, QueryFactory<T>.DELETE(db.MappingConvention), QueryFactory<T>.DeleteParameters(items), transaction, cancellationToken).ConfigureAwait(false);

        /// <summary>
        /// Count
        /// </summary>
        [RequiresUnreferencedCode(Trimming.ReflectionMessage)]
        [RequiresDynamicCode(Trimming.DynamicCodeMessage)]
        public int Count<T>() => db.Count<T>(null);
        /// <summary>
        /// Count, in the given transaction (on the Db's connection), or without one when it is null.
        /// </summary>
        [RequiresUnreferencedCode(Trimming.ReflectionMessage)]
        [RequiresDynamicCode(Trimming.DynamicCodeMessage)]
        public int Count<T>(DbTransaction? transaction) => db.Sql(QueryFactory<T>.COUNT(db.MappingConvention)).InTransactionOrNot(transaction).AsScalar<int>();

        /// <summary>
        /// Count
        /// </summary>
        [RequiresUnreferencedCode(Trimming.ReflectionMessage)]
        [RequiresDynamicCode(Trimming.DynamicCodeMessage)]
        public Task<int> CountAsync<T>() => db.CountAsync<T>(CancellationToken.None);

        /// <summary>
        /// Count
        /// </summary>
        [RequiresUnreferencedCode(Trimming.ReflectionMessage)]
        [RequiresDynamicCode(Trimming.DynamicCodeMessage)]
        public Task<int> CountAsync<T>(CancellationToken cancellationToken) => db.CountAsync<T>(null, cancellationToken);
        /// <summary>
        /// Count, in the given transaction (on the Db's connection), or without one when it is null.
        /// </summary>
        [RequiresUnreferencedCode(Trimming.ReflectionMessage)]
        [RequiresDynamicCode(Trimming.DynamicCodeMessage)]
        public Task<int> CountAsync<T>(DbTransaction? transaction, CancellationToken cancellationToken) => db.Sql(QueryFactory<T>.COUNT(db.MappingConvention)).InTransactionOrNot(transaction).AsScalarAsync<int>(cancellationToken);
    }

    private static CommandBuilder InTransactionOrNot(this CommandBuilder commandBuilder, DbTransaction? transaction)
        => transaction is null ? commandBuilder : commandBuilder.InTransaction(transaction);

    private static void Do(IDb db, string query, IEnumerable<IEnumerable<(string name, object? value)>> parameterSets, DbTransaction? transaction)
    {
        if (db is Db concrete)
        {
            concrete.ExecuteForEach(query, parameterSets, transaction);
            return;
        }
        using var commandBuilder = db.Sql(query).InTransactionOrNot(transaction);
        foreach (var parameters in parameterSets)
        {
            foreach (var (name, value) in parameters)
                commandBuilder.WithParameter(name, value);
            commandBuilder.AsNonQuery();
        }
    }

    private static async ValueTask DoAsync(IDb db, string query, IEnumerable<IEnumerable<(string name, object? value)>> parameterSets, DbTransaction? transaction, CancellationToken cancellationToken)
    {
        if (db is Db concrete)
        {
            await concrete.ExecuteForEachAsync(query, parameterSets, transaction, cancellationToken).ConfigureAwait(false);
            return;
        }
        using var commandBuilder = db.Sql(query).InTransactionOrNot(transaction);
        foreach (var parameters in parameterSets)
        {
            foreach (var (name, value) in parameters)
                commandBuilder.WithParameter(name, value);
            await commandBuilder.AsNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }
    }
}
