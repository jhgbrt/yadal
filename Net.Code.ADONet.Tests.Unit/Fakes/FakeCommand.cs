using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;

namespace Net.Code.ADONet.Tests.Unit
{
    enum CommandMode
    {
        NonQuery,
        Scalar,
        Reader
    }

    class FakeCommand : DbCommand
    {
        private IDataReader? _dataReader;
        private object? _scalarValue;
        private int _nonQueryResult;

        public FakeCommand(FakeConnection fakeConnection)
        {
            Connection = fakeConnection;
        }

        public override void Prepare()
        {
        }

        [AllowNull]
        public override string CommandText { get; set; } = string.Empty;
        public override int CommandTimeout { get; set; }
        public override CommandType CommandType { get; set; }
        public override UpdateRowSource UpdatedRowSource { get; set; }
        protected override DbConnection? DbConnection { get; set; }

        protected override DbParameterCollection DbParameterCollection { get; } = new FakeParameterCollection();

        protected override DbTransaction? DbTransaction { get; set; }

        public override bool DesignTimeVisible { get; set; }

        public void SetResultSet<T>(IEnumerable<T> list) => _dataReader = list.AsDataReader();

        public void SetMultiResultSet<T>(IEnumerable<IEnumerable<T>> list) => _dataReader = list.AsMultiDataReader();

        public void SetScalarValue<T>(T value) => _scalarValue = value;

        public void SetNonQueryResult(int nonQueryResult) => _nonQueryResult = nonQueryResult;

        public override void Cancel() { }

        protected override DbParameter CreateDbParameter() => new FakeParameter();

        protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior)
        {
            Mode = CommandMode.Reader;
            OnExecute?.Invoke(this);
            return (DbDataReader)_dataReader!;
        }

        public List<(string name, object? value)[]> ExecutedNonQueries { get; } = new();

        public override int ExecuteNonQuery()
        {
            Mode = CommandMode.NonQuery;
            OnExecute?.Invoke(this);
            ExecutedNonQueries.Add(System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Select(System.Linq.Enumerable.Cast<IDataParameter>(Parameters), p => (p.ParameterName, p.Value))));
            return _nonQueryResult;
        }

        public CommandMode Mode { get; set; }

        /// <summary>Called when the command executes, e.g. to set output parameters.</summary>
        public System.Action<FakeCommand>? OnExecute { get; set; }
        public string? Comment { get; set; }

        public override object? ExecuteScalar()
        {
            Mode = CommandMode.Scalar;
            OnExecute?.Invoke(this);
            return _scalarValue;
        }
    }
}
