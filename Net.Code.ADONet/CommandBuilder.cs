using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Threading;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Net.Code.ADONet;

/// <summary>
/// Builds and runs one command: set its text, parameters, timeout and transaction, then execute it with one of the
/// <c>As...</c> methods. <see cref="IDb.Sql(string)"/> and <see cref="IDb.StoredProcedure(string)"/> create it.
/// </summary>
/// <param name="command">The ADO.NET command to build and run.</param>
/// <param name="config">The provider's configuration (parameter prefix, naming convention, command preparation).</param>
/// <param name="logger">Where the command text and parameters are logged; nothing is logged when it is null.</param>
public partial class CommandBuilder(DbCommand command, DbConfig config, ILogger? logger = null) : IDisposable
{
    /// <summary>
    /// Sets the command text
    /// </summary>
    /// <param name="text"></param>
    public CommandBuilder WithCommandText(string text)
    {
        Command.CommandText = text;
        return this;
    }

    /// <summary>
    /// Sets the command type
    /// </summary>
    /// <param name="type"></param>
    public CommandBuilder OfType(CommandType type)
    {
        Command.CommandType = type;
        return this;
    }

    /// <summary>
    /// Adds a parameter for each property of the given object, with the property name as the name
    /// of the parameter and the property value as the corresponding parameter value
    /// </summary>
    /// <param name="parameters"></param>
    [RequiresUnreferencedCode(Trimming.ReflectionMessage)]
    [RequiresDynamicCode(Trimming.DynamicCodeMessage)]
    public CommandBuilder WithParameters<T>(T parameters)
    {
        if (parameters == null)
            throw new ArgumentNullException(nameof(parameters));

        var runtimeType = parameters.GetType();
        if (runtimeType == typeof(T))
        {
            foreach (var getter in FastReflection<T>.Instance.GetGettersForType())
            {
                WithParameter(getter.Key, getter.Value(parameters));
            }
        }
        else
        {
            // the static type T differs from the runtime type (e.g. T is object or a base class):
            // use the properties and getters of the runtime type
            foreach (var (name, getter) in FastReflection.GetGetters(runtimeType))
            {
                WithParameter(name, getter(parameters));
            }
        }
        return this;
    }

    internal CommandBuilder WithKey(DbKey key)
    {
        foreach (var v in key.values)
        {
            WithParameter(v.name, v.value);
        }
        return this;
    }

    /// <summary>
    /// Builder method - sets the command timeout. The timeout is rounded up to whole seconds;
    /// <see cref="TimeSpan.Zero"/> means no timeout.
    /// </summary>
    /// <param name="timeout"></param>
    public CommandBuilder WithTimeout(TimeSpan timeout)
    {
        if (timeout < TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(timeout), timeout, "The timeout must not be negative");
        // ADO.NET timeouts are whole seconds, and 0 means 'wait indefinitely':
        // round up, so that a sub-second timeout does not silently become 'no timeout'
        Command.CommandTimeout = checked((int)Math.Ceiling(timeout.TotalSeconds));
        return this;
    }

    /// <summary>
    /// Builder method - adds a name/value pair as parameter
    /// </summary>
    /// <param name="name">the parameter name</param>
    /// <param name="value">the parameter value</param>
    /// <returns>the same CommandBuilder instance</returns>
    public CommandBuilder WithParameter(string name, object? value)
    {
        GetOrAddParameter(name).Value = DBNullHelper.ToDb(value);
        return this;
    }

    /// <summary>
    /// Builder method - adds a name/value pair as parameter, with an explicit database type and (optionally) size.
    /// Setting the type avoids relying on the provider's type inference; setting a size for variable-length
    /// types (strings, binary) lets the database reuse query plans across different value lengths.
    /// </summary>
    /// <param name="name">the parameter name</param>
    /// <param name="value">the parameter value</param>
    /// <param name="dbType">the database type of the parameter</param>
    /// <param name="size">the size of the parameter (for variable-length types)</param>
    /// <returns>the same CommandBuilder instance</returns>
    public CommandBuilder WithParameter(string name, object? value, DbType dbType, int? size = null)
    {
        var p = GetOrAddParameter(name);
        p.DbType = dbType;
        if (size.HasValue)
            p.Size = size.Value;
        p.Value = DBNullHelper.ToDb(value);
        return this;
    }

    private IDbDataParameter GetOrAddParameter(string name)
    {
        if (Command.Parameters.Contains(name))
            return Command.Parameters[name];
        var p = Command.CreateParameter();
        p.ParameterName = name;
        Command.Parameters.Add(p);
        return p;
    }

    /// <summary>
    /// Adds a parameter created by the caller, such as a provider-specific parameter with its own type or direction.
    /// </summary>
    /// <param name="p">The parameter to add.</param>
    public CommandBuilder WithParameter<T>(T p) where T : IDbDataParameter
    {
        Command.Parameters.Add(p);
        return this;
    }

    /// <summary>
    /// Runs the command in the given transaction.
    /// </summary>
    /// <param name="tx">The transaction, begun on the command's connection.</param>
    public CommandBuilder InTransaction(DbTransaction tx)
    {
        Command.Transaction = tx;
        return this;
    }

    /// <summary>
    /// The raw IDbCommand instance
    /// </summary>
    public DbCommand Command => command;

    /// <summary>
    /// Executes the query and maps each row with the given function.
    /// Use it for types that do not carry <see cref="MapFromDataRecordAttribute"/>.
    /// </summary>
    /// <typeparam name="T"></typeparam>
    /// <param name="selector">mapping function that transforms a datarecord to an instance of type [T]</param>
    public IEnumerable<T> AsEnumerable<T>(Func<IDataRecord, T> selector)
    {
        var entry = BeginEntry(RecordedCommandKind.Reader);
        var reader = Execute.Reader(entry);
        if (entry is not null)
        {
            foreach (var item in RecordedRows(reader, entry, Unchecked(selector)))
                yield return item;
            yield break;
        }
        using (reader)
        {
            while (reader.Read())
                yield return selector(reader);
        }
    }

    /// <summary>
    /// Executes the query and maps each row with the generated mapper of <typeparamref name="T"/>
    /// (a partial type marked <see cref="MapFromDataRecordAttribute"/>).
    /// </summary>
    /// <typeparam name="T"></typeparam>
    /// <exception cref="MappingException">the result lacks a column that <typeparamref name="T"/> maps, or a column's type
    /// cannot be read into its property; thrown before the first row</exception>
    public IEnumerable<T> AsEnumerable<T>() where T : IMapFromDataRecord<T>
    {
        var entry = BeginEntry(RecordedCommandKind.Reader);
        var reader = Execute.Reader(entry);
        if (entry is not null)
        {
            foreach (var item in RecordedRows(reader, entry, CheckedMap<T>))
                yield return item;
            yield break;
        }
        using (reader)
        {
            CheckColumns<T>(reader);
            while (reader.Read())
                yield return T.Map(reader);
        }
    }

    /// <summary>
    /// Maps each row with reflection; used by the CRUD helpers. Columns are mapped to properties
    /// by name, using the mapping convention of the database (exact match first, then case-insensitive),
    /// or to the parameters of a single 'record-like' constructor.
    /// </summary>
    [RequiresUnreferencedCode(Trimming.ReflectionMessage)]
    [RequiresDynamicCode(Trimming.DynamicCodeMessage)]
    internal IEnumerable<T> AsEnumerableByReflection<T>()
    {
        var entry = BeginEntry(RecordedCommandKind.Reader);
        var reader = Execute.Reader(entry);
        if (entry is not null)
        {
            foreach (var item in RecordedRows(reader, entry, r => r.GetMapper<T>(config, Command.CommandText)))
                yield return item;
            yield break;
        }
        using (reader)
        {
            var mapper = reader.GetMapper<T>(config, Command.CommandText);
            while (reader.Read())
                yield return mapper(reader);
        }
    }

    /// <summary>
    /// Executes the query and returns the result sets as a tuple of collections, each row mapped with the
    /// generated mapper of its type. Each result set is checked against its type before its first row.
    /// </summary>
    /// <exception cref="MappingException">a result set lacks a column that its type maps, or a column's type cannot
    /// be read into its property</exception>
    public (IReadOnlyCollection<T1>, IReadOnlyCollection<T2>) AsMultiResultSet<T1, T2>()
        where T1 : IMapFromDataRecord<T1>
        where T2 : IMapFromDataRecord<T2>
    {
        var entry = BeginEntry(RecordedCommandKind.Reader);
        try
        {
            (IReadOnlyCollection<T1>, IReadOnlyCollection<T2>) result;
            using (var reader = Execute.Reader(entry))
            {
                var hasResult = true;
                result = (GetCheckedResultSet<T1>(reader, ref hasResult), GetCheckedResultSet<T2>(reader, ref hasResult));
            }
            entry?.CompleteRowsRead([result.Item1.Count, result.Item2.Count]);
            return result;
        }
        catch (Exception e) when (entry is not null && entry.RecordFailure(e))
        {
            throw;
        }
    }

    /// <inheritdoc cref="AsMultiResultSet{T1, T2}()"/>
    public (IReadOnlyCollection<T1>, IReadOnlyCollection<T2>, IReadOnlyCollection<T3>) AsMultiResultSet<T1, T2, T3>()
        where T1 : IMapFromDataRecord<T1>
        where T2 : IMapFromDataRecord<T2>
        where T3 : IMapFromDataRecord<T3>
    {
        var entry = BeginEntry(RecordedCommandKind.Reader);
        try
        {
            (IReadOnlyCollection<T1>, IReadOnlyCollection<T2>, IReadOnlyCollection<T3>) result;
            using (var reader = Execute.Reader(entry))
            {
                var hasResult = true;
                result = (GetCheckedResultSet<T1>(reader, ref hasResult), GetCheckedResultSet<T2>(reader, ref hasResult), GetCheckedResultSet<T3>(reader, ref hasResult));
            }
            entry?.CompleteRowsRead([result.Item1.Count, result.Item2.Count, result.Item3.Count]);
            return result;
        }
        catch (Exception e) when (entry is not null && entry.RecordFailure(e))
        {
            throw;
        }
    }

    /// <inheritdoc cref="AsMultiResultSet{T1, T2}()"/>
    public (IReadOnlyCollection<T1>, IReadOnlyCollection<T2>, IReadOnlyCollection<T3>, IReadOnlyCollection<T4>) AsMultiResultSet<T1, T2, T3, T4>()
        where T1 : IMapFromDataRecord<T1>
        where T2 : IMapFromDataRecord<T2>
        where T3 : IMapFromDataRecord<T3>
        where T4 : IMapFromDataRecord<T4>
    {
        var entry = BeginEntry(RecordedCommandKind.Reader);
        try
        {
            (IReadOnlyCollection<T1>, IReadOnlyCollection<T2>, IReadOnlyCollection<T3>, IReadOnlyCollection<T4>) result;
            using (var reader = Execute.Reader(entry))
            {
                var hasResult = true;
                result = (GetCheckedResultSet<T1>(reader, ref hasResult), GetCheckedResultSet<T2>(reader, ref hasResult), GetCheckedResultSet<T3>(reader, ref hasResult), GetCheckedResultSet<T4>(reader, ref hasResult));
            }
            entry?.CompleteRowsRead([result.Item1.Count, result.Item2.Count, result.Item3.Count, result.Item4.Count]);
            return result;
        }
        catch (Exception e) when (entry is not null && entry.RecordFailure(e))
        {
            throw;
        }
    }

    /// <inheritdoc cref="AsMultiResultSet{T1, T2}()"/>
    public (IReadOnlyCollection<T1>, IReadOnlyCollection<T2>, IReadOnlyCollection<T3>, IReadOnlyCollection<T4>, IReadOnlyCollection<T5>) AsMultiResultSet<T1, T2, T3, T4, T5>()
        where T1 : IMapFromDataRecord<T1>
        where T2 : IMapFromDataRecord<T2>
        where T3 : IMapFromDataRecord<T3>
        where T4 : IMapFromDataRecord<T4>
        where T5 : IMapFromDataRecord<T5>
    {
        var entry = BeginEntry(RecordedCommandKind.Reader);
        try
        {
            (IReadOnlyCollection<T1>, IReadOnlyCollection<T2>, IReadOnlyCollection<T3>, IReadOnlyCollection<T4>, IReadOnlyCollection<T5>) result;
            using (var reader = Execute.Reader(entry))
            {
                var hasResult = true;
                result = (GetCheckedResultSet<T1>(reader, ref hasResult), GetCheckedResultSet<T2>(reader, ref hasResult), GetCheckedResultSet<T3>(reader, ref hasResult), GetCheckedResultSet<T4>(reader, ref hasResult), GetCheckedResultSet<T5>(reader, ref hasResult));
            }
            entry?.CompleteRowsRead([result.Item1.Count, result.Item2.Count, result.Item3.Count, result.Item4.Count, result.Item5.Count]);
            return result;
        }
        catch (Exception e) when (entry is not null && entry.RecordFailure(e))
        {
            throw;
        }
    }

    /// <summary>
    /// Executes the query and returns the result sets as a tuple of collections, each result set mapped with
    /// its own function, in order.
    /// </summary>
    public (IReadOnlyCollection<T1>, IReadOnlyCollection<T2>) AsMultiResultSet<T1, T2>(
        Func<IDataRecord, T1> map1, Func<IDataRecord, T2> map2)
    {
        var entry = BeginEntry(RecordedCommandKind.Reader);
        try
        {
            (IReadOnlyCollection<T1>, IReadOnlyCollection<T2>) result;
            using (var reader = Execute.Reader(entry))
            {
                result = (GetResultSet(reader, map1), GetResultSet(reader, map2));
            }
            entry?.CompleteRowsRead([result.Item1.Count, result.Item2.Count]);
            return result;
        }
        catch (Exception e) when (entry is not null && entry.RecordFailure(e))
        {
            throw;
        }
    }

    /// <inheritdoc cref="AsMultiResultSet{T1, T2}(Func{IDataRecord, T1}, Func{IDataRecord, T2})"/>
    public (IReadOnlyCollection<T1>, IReadOnlyCollection<T2>, IReadOnlyCollection<T3>) AsMultiResultSet<T1, T2, T3>(
        Func<IDataRecord, T1> map1, Func<IDataRecord, T2> map2, Func<IDataRecord, T3> map3)
    {
        var entry = BeginEntry(RecordedCommandKind.Reader);
        try
        {
            (IReadOnlyCollection<T1>, IReadOnlyCollection<T2>, IReadOnlyCollection<T3>) result;
            using (var reader = Execute.Reader(entry))
            {
                result = (GetResultSet(reader, map1), GetResultSet(reader, map2), GetResultSet(reader, map3));
            }
            entry?.CompleteRowsRead([result.Item1.Count, result.Item2.Count, result.Item3.Count]);
            return result;
        }
        catch (Exception e) when (entry is not null && entry.RecordFailure(e))
        {
            throw;
        }
    }

    /// <inheritdoc cref="AsMultiResultSet{T1, T2}(Func{IDataRecord, T1}, Func{IDataRecord, T2})"/>
    public (IReadOnlyCollection<T1>, IReadOnlyCollection<T2>, IReadOnlyCollection<T3>, IReadOnlyCollection<T4>) AsMultiResultSet<T1, T2, T3, T4>(
        Func<IDataRecord, T1> map1, Func<IDataRecord, T2> map2, Func<IDataRecord, T3> map3, Func<IDataRecord, T4> map4)
    {
        var entry = BeginEntry(RecordedCommandKind.Reader);
        try
        {
            (IReadOnlyCollection<T1>, IReadOnlyCollection<T2>, IReadOnlyCollection<T3>, IReadOnlyCollection<T4>) result;
            using (var reader = Execute.Reader(entry))
            {
                result = (GetResultSet(reader, map1), GetResultSet(reader, map2), GetResultSet(reader, map3), GetResultSet(reader, map4));
            }
            entry?.CompleteRowsRead([result.Item1.Count, result.Item2.Count, result.Item3.Count, result.Item4.Count]);
            return result;
        }
        catch (Exception e) when (entry is not null && entry.RecordFailure(e))
        {
            throw;
        }
    }

    /// <inheritdoc cref="AsMultiResultSet{T1, T2}(Func{IDataRecord, T1}, Func{IDataRecord, T2})"/>
    public (IReadOnlyCollection<T1>, IReadOnlyCollection<T2>, IReadOnlyCollection<T3>, IReadOnlyCollection<T4>, IReadOnlyCollection<T5>) AsMultiResultSet<T1, T2, T3, T4, T5>(
        Func<IDataRecord, T1> map1, Func<IDataRecord, T2> map2, Func<IDataRecord, T3> map3, Func<IDataRecord, T4> map4, Func<IDataRecord, T5> map5)
    {
        var entry = BeginEntry(RecordedCommandKind.Reader);
        try
        {
            (IReadOnlyCollection<T1>, IReadOnlyCollection<T2>, IReadOnlyCollection<T3>, IReadOnlyCollection<T4>, IReadOnlyCollection<T5>) result;
            using (var reader = Execute.Reader(entry))
            {
                result = (GetResultSet(reader, map1), GetResultSet(reader, map2), GetResultSet(reader, map3), GetResultSet(reader, map4), GetResultSet(reader, map5));
            }
            entry?.CompleteRowsRead([result.Item1.Count, result.Item2.Count, result.Item3.Count, result.Item4.Count, result.Item5.Count]);
            return result;
        }
        catch (Exception e) when (entry is not null && entry.RecordFailure(e))
        {
            throw;
        }
    }

    // hasResult: whether the reader is on a result set, i.e. the previous NextResult() returned true. Some readers
    // (DataTableReader) stay on their last result set when there is no next one; that must not be checked or read
    // again for the next type.
    private IReadOnlyCollection<T> GetCheckedResultSet<T>(IDataReader reader, ref bool hasResult) where T : IMapFromDataRecord<T>
    {
        if (!hasResult)
            return [];
        CheckColumns<T>(reader);
        var list = new List<T>();
        while (reader.Read()) list.Add(T.Map(reader));
        hasResult = reader.NextResult();
        return list;
    }

    private async Task<(IReadOnlyCollection<T> ResultSet, bool HasNextResult)> GetCheckedResultSetAsync<T>(DbDataReader reader, bool hasResult, CancellationToken cancellationToken) where T : IMapFromDataRecord<T>
    {
        if (!hasResult)
            return ([], false);
        CheckColumns<T>(reader);
        var list = new List<T>();
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false)) list.Add(T.Map(reader));
        return (list, await reader.NextResultAsync(cancellationToken).ConfigureAwait(false));
    }

    /// <summary>
    /// Checks the columns of the reader's current result set against <typeparamref name="T"/>, before its first row.
    /// </summary>
    private void CheckColumns<T>(IDataRecord reader) where T : IMapFromDataRecord<T>
        => MappingValidation.Check(reader, typeof(T), T.Columns, config.CheckColumnTypes, Command.CommandText);

    /// <summary>Checks the columns and returns the generated mapper (for a recorded reader).</summary>
    private Func<IDataRecord, T> CheckedMap<T>(IDataRecord reader) where T : IMapFromDataRecord<T>
    {
        CheckColumns<T>(reader);
        return T.Map;
    }

    private static IReadOnlyCollection<T> GetResultSet<T>(IDataReader reader, Func<IDataRecord, T> map)
    {
        var list = new List<T>();
        while (reader.Read()) list.Add(map(reader));
        reader.NextResult();
        return list;
    }

    /// <summary>
    /// Executes the command, returning the first column of the first result, converted to the type T
    /// </summary>
    /// <typeparam name="T">return type</typeparam>
    public T? AsScalar<T>() => ConvertTo<T>.From(AsScalar());

    /// <summary>
    /// Executes the command, returning the first column of the first result
    /// </summary>
    public object? AsScalar() => Execute.Scalar(BeginEntry(RecordedCommandKind.Scalar));

    /// <summary>
    /// Executes the command as a SQL statement, returning the number of rows affected
    /// </summary>
    public int AsNonQuery() => Execute.NonQuery(BeginEntry(RecordedCommandKind.NonQuery));

    /// <summary>
    /// Executes the command as a datareader. Use this if you need best performance.
    /// The returned reader is a <see cref="DbDataReader"/>.
    /// </summary>
    public IDataReader AsReader()
    {
        var entry = BeginEntry(RecordedCommandKind.Reader);
        var reader = Execute.Reader(entry);
        entry?.CompleteUnknown();
        return reader;
    }

    /// <summary>
    /// Executes the query and returns its single row, mapped with the generated mapper of <typeparamref name="T"/>.
    /// Throws when the result has no rows or more than one.
    /// </summary>
    public T Single<T>() where T : IMapFromDataRecord<T> => AsEnumerable<T>().Single();

    private Executor Execute => new(Command, logger ?? NullLogger.Instance, LogParameterValues);

    /// <summary>
    /// Whether the parameter values are logged (at Trace level), or only their names. Set from <see cref="Db.LogParameterValues"/>.
    /// </summary>
    internal bool LogParameterValues { get; set; }

    /// <summary>
    /// Executes the command as a statement, returning the number of rows affected asynchronously
    /// </summary>
    public Task<int> AsNonQueryAsync(CancellationToken cancellationToken = default) => ExecuteAsync.NonQuery(BeginEntry(RecordedCommandKind.NonQuery), cancellationToken);

    /// <summary>
    /// Executes the command, returning the first column of the first result, converted to the type T asynchronously.
    /// </summary>
    /// <typeparam name="T">return type</typeparam>
    public async Task<T?> AsScalarAsync<T>(CancellationToken cancellationToken = default)
    {
        var result = await AsScalarAsync(cancellationToken).ConfigureAwait(false);
        return ConvertTo<T>.From(result);
    }

    /// <summary>
    /// Executes the command, returning the first column of the first result asynchronously.
    /// </summary>
    public Task<object?> AsScalarAsync(CancellationToken cancellationToken = default) => ExecuteAsync.Scalar(BeginEntry(RecordedCommandKind.Scalar), cancellationToken);

    /// <summary>
    /// Executes the command as a datareader asynchronously. The caller is responsible for disposing the reader.
    /// </summary>
    public Task<DbDataReader> AsReaderAsync(CancellationToken cancellationToken = default)
    {
        var entry = BeginEntry(RecordedCommandKind.Reader);
        return entry is null ? ExecuteAsync.Reader(null, cancellationToken) : RecordedReaderAsync(entry, cancellationToken);
    }

    /// <summary>
    /// Executes the query and maps each row with the given function, asynchronously.
    /// Use it for types that do not carry <see cref="MapFromDataRecordAttribute"/>.
    /// </summary>
    /// <typeparam name="T"></typeparam>
    /// <param name="selector">mapping function that transforms a datarecord to an instance of type [T]</param>
    /// <param name="cancellationToken"></param>
    public async IAsyncEnumerable<T> AsEnumerableAsync<T>(Func<IDataRecord, T> selector, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var entry = BeginEntry(RecordedCommandKind.Reader);
        var reader = await ExecuteAsync.Reader(entry, cancellationToken).ConfigureAwait(false);
        if (entry is not null)
        {
            await foreach (var item in RecordedRowsAsync(reader, entry, Unchecked(selector), cancellationToken).ConfigureAwait(false))
                yield return item;
            yield break;
        }
        await using var _ = reader.ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            yield return selector(reader);
    }

    /// <summary>
    /// Executes the query and maps each row with the generated mapper of <typeparamref name="T"/>
    /// (a partial type marked <see cref="MapFromDataRecordAttribute"/>), asynchronously.
    /// </summary>
    /// <typeparam name="T"></typeparam>
    /// <exception cref="MappingException">the result lacks a column that <typeparamref name="T"/> maps, or a column's type
    /// cannot be read into its property; thrown before the first row</exception>
    public async IAsyncEnumerable<T> AsEnumerableAsync<T>([EnumeratorCancellation] CancellationToken cancellationToken = default) where T : IMapFromDataRecord<T>
    {
        var entry = BeginEntry(RecordedCommandKind.Reader);
        var reader = await ExecuteAsync.Reader(entry, cancellationToken).ConfigureAwait(false);
        if (entry is not null)
        {
            await foreach (var item in RecordedRowsAsync(reader, entry, CheckedMap<T>, cancellationToken).ConfigureAwait(false))
                yield return item;
            yield break;
        }
        await using var _ = reader.ConfigureAwait(false);
        CheckColumns<T>(reader);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            yield return T.Map(reader);
    }

    /// <inheritdoc cref="AsEnumerableByReflection{T}()"/>
    [RequiresUnreferencedCode(Trimming.ReflectionMessage)]
    [RequiresDynamicCode(Trimming.DynamicCodeMessage)]
    internal async IAsyncEnumerable<T> AsEnumerableByReflectionAsync<T>([EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var entry = BeginEntry(RecordedCommandKind.Reader);
        var reader = await ExecuteAsync.Reader(entry, cancellationToken).ConfigureAwait(false);
        if (entry is not null)
        {
            await foreach (var item in RecordedRowsAsync(reader, entry, r => r.GetMapper<T>(config, Command.CommandText), cancellationToken).ConfigureAwait(false))
                yield return item;
            yield break;
        }
        await using var _ = reader.ConfigureAwait(false);
        var map = reader.GetMapper<T>(config, Command.CommandText);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            yield return map(reader);
    }

    /// <inheritdoc cref="Single{T}()"/>
    public ValueTask<T> SingleAsync<T>(CancellationToken cancellationToken = default) where T : IMapFromDataRecord<T>
        => AsyncEnumerableHelpers.SingleAsync(AsEnumerableAsync<T>(cancellationToken), cancellationToken);

    /// <inheritdoc cref="AsMultiResultSet{T1, T2}()"/>
    public async Task<(IReadOnlyCollection<T1>, IReadOnlyCollection<T2>)> AsMultiResultSetAsync<T1, T2>(CancellationToken cancellationToken = default)
        where T1 : IMapFromDataRecord<T1>
        where T2 : IMapFromDataRecord<T2>
    {
        var entry = BeginEntry(RecordedCommandKind.Reader);
        try
        {
            var reader = await ExecuteAsync.Reader(entry, cancellationToken).ConfigureAwait(false);
            (IReadOnlyCollection<T1>, IReadOnlyCollection<T2>) result;
            await using (reader.ConfigureAwait(false))
            {
                var (r1, hasResult1) = await GetCheckedResultSetAsync<T1>(reader, true, cancellationToken).ConfigureAwait(false);
                var (r2, _) = await GetCheckedResultSetAsync<T2>(reader, hasResult1, cancellationToken).ConfigureAwait(false);
                result = (r1, r2);
            }
            entry?.CompleteRowsRead([result.Item1.Count, result.Item2.Count]);
            return result;
        }
        catch (Exception e) when (entry is not null && entry.RecordFailure(e))
        {
            throw;
        }
    }

    /// <inheritdoc cref="AsMultiResultSet{T1, T2}()"/>
    public async Task<(IReadOnlyCollection<T1>, IReadOnlyCollection<T2>, IReadOnlyCollection<T3>)> AsMultiResultSetAsync<T1, T2, T3>(CancellationToken cancellationToken = default)
        where T1 : IMapFromDataRecord<T1>
        where T2 : IMapFromDataRecord<T2>
        where T3 : IMapFromDataRecord<T3>
    {
        var entry = BeginEntry(RecordedCommandKind.Reader);
        try
        {
            var reader = await ExecuteAsync.Reader(entry, cancellationToken).ConfigureAwait(false);
            (IReadOnlyCollection<T1>, IReadOnlyCollection<T2>, IReadOnlyCollection<T3>) result;
            await using (reader.ConfigureAwait(false))
            {
                var (r1, hasResult1) = await GetCheckedResultSetAsync<T1>(reader, true, cancellationToken).ConfigureAwait(false);
                var (r2, hasResult2) = await GetCheckedResultSetAsync<T2>(reader, hasResult1, cancellationToken).ConfigureAwait(false);
                var (r3, _) = await GetCheckedResultSetAsync<T3>(reader, hasResult2, cancellationToken).ConfigureAwait(false);
                result = (r1, r2, r3);
            }
            entry?.CompleteRowsRead([result.Item1.Count, result.Item2.Count, result.Item3.Count]);
            return result;
        }
        catch (Exception e) when (entry is not null && entry.RecordFailure(e))
        {
            throw;
        }
    }

    /// <inheritdoc cref="AsMultiResultSet{T1, T2}()"/>
    public async Task<(IReadOnlyCollection<T1>, IReadOnlyCollection<T2>, IReadOnlyCollection<T3>, IReadOnlyCollection<T4>)> AsMultiResultSetAsync<T1, T2, T3, T4>(CancellationToken cancellationToken = default)
        where T1 : IMapFromDataRecord<T1>
        where T2 : IMapFromDataRecord<T2>
        where T3 : IMapFromDataRecord<T3>
        where T4 : IMapFromDataRecord<T4>
    {
        var entry = BeginEntry(RecordedCommandKind.Reader);
        try
        {
            var reader = await ExecuteAsync.Reader(entry, cancellationToken).ConfigureAwait(false);
            (IReadOnlyCollection<T1>, IReadOnlyCollection<T2>, IReadOnlyCollection<T3>, IReadOnlyCollection<T4>) result;
            await using (reader.ConfigureAwait(false))
            {
                var (r1, hasResult1) = await GetCheckedResultSetAsync<T1>(reader, true, cancellationToken).ConfigureAwait(false);
                var (r2, hasResult2) = await GetCheckedResultSetAsync<T2>(reader, hasResult1, cancellationToken).ConfigureAwait(false);
                var (r3, hasResult3) = await GetCheckedResultSetAsync<T3>(reader, hasResult2, cancellationToken).ConfigureAwait(false);
                var (r4, _) = await GetCheckedResultSetAsync<T4>(reader, hasResult3, cancellationToken).ConfigureAwait(false);
                result = (r1, r2, r3, r4);
            }
            entry?.CompleteRowsRead([result.Item1.Count, result.Item2.Count, result.Item3.Count, result.Item4.Count]);
            return result;
        }
        catch (Exception e) when (entry is not null && entry.RecordFailure(e))
        {
            throw;
        }
    }

    /// <inheritdoc cref="AsMultiResultSet{T1, T2}()"/>
    public async Task<(IReadOnlyCollection<T1>, IReadOnlyCollection<T2>, IReadOnlyCollection<T3>, IReadOnlyCollection<T4>, IReadOnlyCollection<T5>)> AsMultiResultSetAsync<T1, T2, T3, T4, T5>(CancellationToken cancellationToken = default)
        where T1 : IMapFromDataRecord<T1>
        where T2 : IMapFromDataRecord<T2>
        where T3 : IMapFromDataRecord<T3>
        where T4 : IMapFromDataRecord<T4>
        where T5 : IMapFromDataRecord<T5>
    {
        var entry = BeginEntry(RecordedCommandKind.Reader);
        try
        {
            var reader = await ExecuteAsync.Reader(entry, cancellationToken).ConfigureAwait(false);
            (IReadOnlyCollection<T1>, IReadOnlyCollection<T2>, IReadOnlyCollection<T3>, IReadOnlyCollection<T4>, IReadOnlyCollection<T5>) result;
            await using (reader.ConfigureAwait(false))
            {
                var (r1, hasResult1) = await GetCheckedResultSetAsync<T1>(reader, true, cancellationToken).ConfigureAwait(false);
                var (r2, hasResult2) = await GetCheckedResultSetAsync<T2>(reader, hasResult1, cancellationToken).ConfigureAwait(false);
                var (r3, hasResult3) = await GetCheckedResultSetAsync<T3>(reader, hasResult2, cancellationToken).ConfigureAwait(false);
                var (r4, hasResult4) = await GetCheckedResultSetAsync<T4>(reader, hasResult3, cancellationToken).ConfigureAwait(false);
                var (r5, _) = await GetCheckedResultSetAsync<T5>(reader, hasResult4, cancellationToken).ConfigureAwait(false);
                result = (r1, r2, r3, r4, r5);
            }
            entry?.CompleteRowsRead([result.Item1.Count, result.Item2.Count, result.Item3.Count, result.Item4.Count, result.Item5.Count]);
            return result;
        }
        catch (Exception e) when (entry is not null && entry.RecordFailure(e))
        {
            throw;
        }
    }

    /// <inheritdoc cref="AsMultiResultSet{T1, T2}(Func{IDataRecord, T1}, Func{IDataRecord, T2})"/>
    public async Task<(IReadOnlyCollection<T1>, IReadOnlyCollection<T2>)> AsMultiResultSetAsync<T1, T2>(
        Func<IDataRecord, T1> map1, Func<IDataRecord, T2> map2, CancellationToken cancellationToken = default)
    {
        var entry = BeginEntry(RecordedCommandKind.Reader);
        try
        {
            var reader = await ExecuteAsync.Reader(entry, cancellationToken).ConfigureAwait(false);
            (IReadOnlyCollection<T1>, IReadOnlyCollection<T2>) result;
            await using (reader.ConfigureAwait(false))
            {
                result = (
                    await GetResultSetAsync(reader, map1, cancellationToken).ConfigureAwait(false),
                    await GetResultSetAsync(reader, map2, cancellationToken).ConfigureAwait(false));
            }
            entry?.CompleteRowsRead([result.Item1.Count, result.Item2.Count]);
            return result;
        }
        catch (Exception e) when (entry is not null && entry.RecordFailure(e))
        {
            throw;
        }
    }

    /// <inheritdoc cref="AsMultiResultSet{T1, T2}(Func{IDataRecord, T1}, Func{IDataRecord, T2})"/>
    public async Task<(IReadOnlyCollection<T1>, IReadOnlyCollection<T2>, IReadOnlyCollection<T3>)> AsMultiResultSetAsync<T1, T2, T3>(
        Func<IDataRecord, T1> map1, Func<IDataRecord, T2> map2, Func<IDataRecord, T3> map3, CancellationToken cancellationToken = default)
    {
        var entry = BeginEntry(RecordedCommandKind.Reader);
        try
        {
            var reader = await ExecuteAsync.Reader(entry, cancellationToken).ConfigureAwait(false);
            (IReadOnlyCollection<T1>, IReadOnlyCollection<T2>, IReadOnlyCollection<T3>) result;
            await using (reader.ConfigureAwait(false))
            {
                result = (
                    await GetResultSetAsync(reader, map1, cancellationToken).ConfigureAwait(false),
                    await GetResultSetAsync(reader, map2, cancellationToken).ConfigureAwait(false),
                    await GetResultSetAsync(reader, map3, cancellationToken).ConfigureAwait(false));
            }
            entry?.CompleteRowsRead([result.Item1.Count, result.Item2.Count, result.Item3.Count]);
            return result;
        }
        catch (Exception e) when (entry is not null && entry.RecordFailure(e))
        {
            throw;
        }
    }

    /// <inheritdoc cref="AsMultiResultSet{T1, T2}(Func{IDataRecord, T1}, Func{IDataRecord, T2})"/>
    public async Task<(IReadOnlyCollection<T1>, IReadOnlyCollection<T2>, IReadOnlyCollection<T3>, IReadOnlyCollection<T4>)> AsMultiResultSetAsync<T1, T2, T3, T4>(
        Func<IDataRecord, T1> map1, Func<IDataRecord, T2> map2, Func<IDataRecord, T3> map3, Func<IDataRecord, T4> map4, CancellationToken cancellationToken = default)
    {
        var entry = BeginEntry(RecordedCommandKind.Reader);
        try
        {
            var reader = await ExecuteAsync.Reader(entry, cancellationToken).ConfigureAwait(false);
            (IReadOnlyCollection<T1>, IReadOnlyCollection<T2>, IReadOnlyCollection<T3>, IReadOnlyCollection<T4>) result;
            await using (reader.ConfigureAwait(false))
            {
                result = (
                    await GetResultSetAsync(reader, map1, cancellationToken).ConfigureAwait(false),
                    await GetResultSetAsync(reader, map2, cancellationToken).ConfigureAwait(false),
                    await GetResultSetAsync(reader, map3, cancellationToken).ConfigureAwait(false),
                    await GetResultSetAsync(reader, map4, cancellationToken).ConfigureAwait(false));
            }
            entry?.CompleteRowsRead([result.Item1.Count, result.Item2.Count, result.Item3.Count, result.Item4.Count]);
            return result;
        }
        catch (Exception e) when (entry is not null && entry.RecordFailure(e))
        {
            throw;
        }
    }

    /// <inheritdoc cref="AsMultiResultSet{T1, T2}(Func{IDataRecord, T1}, Func{IDataRecord, T2})"/>
    public async Task<(IReadOnlyCollection<T1>, IReadOnlyCollection<T2>, IReadOnlyCollection<T3>, IReadOnlyCollection<T4>, IReadOnlyCollection<T5>)> AsMultiResultSetAsync<T1, T2, T3, T4, T5>(
        Func<IDataRecord, T1> map1, Func<IDataRecord, T2> map2, Func<IDataRecord, T3> map3, Func<IDataRecord, T4> map4, Func<IDataRecord, T5> map5, CancellationToken cancellationToken = default)
    {
        var entry = BeginEntry(RecordedCommandKind.Reader);
        try
        {
            var reader = await ExecuteAsync.Reader(entry, cancellationToken).ConfigureAwait(false);
            (IReadOnlyCollection<T1>, IReadOnlyCollection<T2>, IReadOnlyCollection<T3>, IReadOnlyCollection<T4>, IReadOnlyCollection<T5>) result;
            await using (reader.ConfigureAwait(false))
            {
                result = (
                    await GetResultSetAsync(reader, map1, cancellationToken).ConfigureAwait(false),
                    await GetResultSetAsync(reader, map2, cancellationToken).ConfigureAwait(false),
                    await GetResultSetAsync(reader, map3, cancellationToken).ConfigureAwait(false),
                    await GetResultSetAsync(reader, map4, cancellationToken).ConfigureAwait(false),
                    await GetResultSetAsync(reader, map5, cancellationToken).ConfigureAwait(false));
            }
            entry?.CompleteRowsRead([result.Item1.Count, result.Item2.Count, result.Item3.Count, result.Item4.Count, result.Item5.Count]);
            return result;
        }
        catch (Exception e) when (entry is not null && entry.RecordFailure(e))
        {
            throw;
        }
    }

    private static async Task<IReadOnlyCollection<T>> GetResultSetAsync<T>(DbDataReader reader, Func<IDataRecord, T> map, CancellationToken cancellationToken)
    {
        var list = new List<T>();
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false)) list.Add(map(reader));
        await reader.NextResultAsync(cancellationToken).ConfigureAwait(false);
        return list;
    }

    /// <summary>Disposes the underlying command.</summary>
    public void Dispose() => Command.Dispose();

    private AsyncExecutor ExecuteAsync => new(Command, logger ?? NullLogger.Instance, LogParameterValues);
}
