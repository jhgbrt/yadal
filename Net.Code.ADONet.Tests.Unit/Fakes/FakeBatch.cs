#nullable enable

using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Threading;
using System.Threading.Tasks;

namespace Net.Code.ADONet.Tests.Unit;

/// <summary>A connection that supports <see cref="DbBatch"/>; each batch affects one row per command, or throws.</summary>
class FakeBatchConnection : FakeConnection
{
    public List<FakeBatch> Batches { get; } = [];

    /// <summary>When set, executing a batch throws it.</summary>
    public Exception? BatchException { get; set; }

    public override bool CanCreateBatch => true;

    protected override DbBatch CreateDbBatch()
    {
        var batch = new FakeBatch(this);
        Batches.Add(batch);
        return batch;
    }
}

class FakeBatch(FakeBatchConnection connection) : DbBatch
{
    private readonly FakeBatchCommandCollection _commands = new();

    public override int Timeout { get; set; }
    protected override DbBatchCommandCollection DbBatchCommands => _commands;
    protected override DbConnection? DbConnection { get; set; } = connection;
    protected override DbTransaction? DbTransaction { get; set; }

    public override int ExecuteNonQuery() => connection.BatchException is { } e ? throw e : _commands.Count;
    public override Task<int> ExecuteNonQueryAsync(CancellationToken cancellationToken = default) => Task.FromResult(ExecuteNonQuery());
    public override object? ExecuteScalar() => throw new NotSupportedException();
    public override Task<object?> ExecuteScalarAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
    protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior) => throw new NotSupportedException();
    protected override Task<DbDataReader> ExecuteDbDataReaderAsync(CommandBehavior behavior, CancellationToken cancellationToken) => throw new NotSupportedException();
    public override void Prepare() { }
    public override Task PrepareAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    public override void Cancel() { }
    protected override DbBatchCommand CreateDbBatchCommand() => new FakeBatchCommand();
}

class FakeBatchCommand : DbBatchCommand
{
    private readonly FakeParameterCollection _parameters = new();
    public override string CommandText { get; set; } = "";
    public override CommandType CommandType { get; set; }
    public override int RecordsAffected => 1;
    protected override DbParameterCollection DbParameterCollection => _parameters;
}

class FakeBatchCommandCollection : DbBatchCommandCollection
{
    private readonly List<DbBatchCommand> _commands = [];
    public override int Count => _commands.Count;
    public override bool IsReadOnly => false;
    public override void Add(DbBatchCommand item) => _commands.Add(item);
    public override void Clear() => _commands.Clear();
    public override bool Contains(DbBatchCommand item) => _commands.Contains(item);
    public override void CopyTo(DbBatchCommand[] array, int arrayIndex) => _commands.CopyTo(array, arrayIndex);
    public override IEnumerator<DbBatchCommand> GetEnumerator() => _commands.GetEnumerator();
    public override int IndexOf(DbBatchCommand item) => _commands.IndexOf(item);
    public override void Insert(int index, DbBatchCommand item) => _commands.Insert(index, item);
    public override bool Remove(DbBatchCommand item) => _commands.Remove(item);
    public override void RemoveAt(int index) => _commands.RemoveAt(index);
    protected override DbBatchCommand GetBatchCommand(int index) => _commands[index];
    protected override void SetBatchCommand(int index, DbBatchCommand batchCommand) => _commands[index] = batchCommand;
}
