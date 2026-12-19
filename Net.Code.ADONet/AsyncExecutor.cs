using System.Threading;

using Microsoft.Extensions.Logging;

namespace Net.Code.ADONet;

public partial class CommandBuilder
{
    // entry: see Executor
    private record struct AsyncExecutor(DbCommand Command, ILogger logger, bool logParameterValues)
    {
        /// <summary>
        /// executes the query as a datareader; the caller completes the entry
        /// </summary>
        public async Task<DbDataReader> Reader(RecordedCommand? entry, CancellationToken cancellationToken)
        {
            try
            {
                var command = await PrepareAsync(cancellationToken).ConfigureAwait(false);
                return await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (Exception e) when (entry is not null && entry.RecordFailure(e))
            {
                throw;
            }
        }

        /// <summary>
        /// Executes the command, returning the first column of the first result as a scalar value
        /// </summary>
        public async Task<object?> Scalar(RecordedCommand? entry, CancellationToken cancellationToken)
        {
            try
            {
                var command = await PrepareAsync(cancellationToken).ConfigureAwait(false);
                var value = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
                entry?.CompleteScalar(value);
                return value;
            }
            catch (Exception e) when (entry is not null && entry.RecordFailure(e))
            {
                throw;
            }
        }

        /// <summary>
        /// Executes the command as a SQL statement, returning the number of rows affected
        /// </summary>
        public async Task<int> NonQuery(RecordedCommand? entry, CancellationToken cancellationToken)
        {
            try
            {
                var command = await PrepareAsync(cancellationToken).ConfigureAwait(false);
                var rowsAffected = await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
                entry?.CompleteNonQuery(rowsAffected);
                return rowsAffected;
            }
            catch (Exception e) when (entry is not null && entry.RecordFailure(e))
            {
                throw;
            }
        }

        private async Task<DbCommand> PrepareAsync(CancellationToken cancellationToken)
        {
            Logger.LogCommand(logger, Command, logParameterValues);
            var connection = Command.Connection ?? throw new InvalidOperationException("The command has no connection");
            if (connection.State == ConnectionState.Closed)
                await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
            return Command;
        }
    }
}
