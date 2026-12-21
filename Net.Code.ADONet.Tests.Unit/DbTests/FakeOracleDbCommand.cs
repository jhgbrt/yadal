using System;
using System.Data;
using System.Diagnostics.CodeAnalysis;

namespace Net.Code.ADONet.Tests.Unit.DbTests
{
    public class FakeOracleDbCommand : IDbCommand
    {
        public bool BindByName { get; set; }

        #region IDbCommand implementation (not implemented)
        public void Dispose()
        {
            throw new NotImplementedException();
        }

        public void Prepare()
        {
            throw new NotImplementedException();
        }

        public void Cancel()
        {
            throw new NotImplementedException();
        }

        public IDbDataParameter CreateParameter()
        {
            throw new NotImplementedException();
        }

        public int ExecuteNonQuery()
        {
            throw new NotImplementedException();
        }

        public IDataReader ExecuteReader()
        {
            throw new NotImplementedException();
        }

        public IDataReader ExecuteReader(CommandBehavior behavior)
        {
            throw new NotImplementedException();
        }

        public object ExecuteScalar()
        {
            throw new NotImplementedException();
        }

        public IDbConnection? Connection { get; set; }
        public IDbTransaction? Transaction { get; set; }
        [AllowNull]
        public string CommandText { get; set; } = string.Empty;
        public int CommandTimeout { get; set; }
        public CommandType CommandType { get; set; }
        public IDataParameterCollection Parameters { get; set; } = null!;
        public UpdateRowSource UpdatedRowSource { get; set; }
        #endregion
    }
}
