using Microsoft.Extensions.Logging;

namespace Net.Code.ADONet;

public partial class CommandBuilder
{
    // entry: the recording entry of this execution, or null when no recording is active. A failure is recorded
    // through an exception filter, which does not catch: the exception reaches the caller unchanged.
    private record struct Executor(DbCommand Command, ILogger logger, bool logParameterValues)
    {
        /// <summary>
        /// executes the query as a datareader; the caller completes the entry
        /// </summary>
        public DbDataReader Reader(RecordedCommand? entry)
        {
            try
            {
                return Prepare().ExecuteReader();
            }
            catch (Exception e) when (entry is not null && entry.RecordFailure(e))
            {
                throw;
            }
        }

        /// <summary>
        /// Executes the command, returning the first column of the first result as a scalar value
        /// </summary>
        public object? Scalar(RecordedCommand? entry)
        {
            try
            {
                var value = Prepare().ExecuteScalar();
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
        public int NonQuery(RecordedCommand? entry)
        {
            try
            {
                var rowsAffected = Prepare().ExecuteNonQuery();
                entry?.CompleteNonQuery(rowsAffected);
                return rowsAffected;
            }
            catch (Exception e) when (entry is not null && entry.RecordFailure(e))
            {
                throw;
            }
        }

        private DbCommand Prepare()
        {
            Logger.LogCommand(logger, Command, logParameterValues);
            var connection = Command.Connection ?? throw new InvalidOperationException("The command has no connection");
            if (connection.State == ConnectionState.Closed)
                connection.Open();
            return Command;
        }
    }
}
