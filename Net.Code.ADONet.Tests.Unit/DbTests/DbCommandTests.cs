using System;
using System.Data;
using System.Linq;
using System.Text;
using Microsoft.Data.SqlClient;
using Net.Code.ADONet.Extensions.SqlClient;

namespace Net.Code.ADONet.Tests.Unit.DbTests
{
    public class DbCommandTests
    {
        private IDb _db;
        private FakeConnection _fakeConnection;

        public DbCommandTests()
        {
            _fakeConnection = new FakeConnection();
            _db = new Db(_fakeConnection, DbConfig.Default);
        }

        [After(Test)]
        public void Cleanup()
        {
            _db.Dispose();
            _fakeConnection.Dispose();
        }

        [Test]
        public async Task Sql_CommandBuilder_BuildsCommandWithCorrectText()
        {
            var result = _db.Sql("COMMANDTEXT").Command;
            await Assert.That(result.CommandText).IsEqualTo("COMMANDTEXT");
        }

        [Test]
        public async Task Sql_CommandBuilder_BuildsCommandOfCorrectType()
        {
            var result = _db.Sql("").Command;
            await Assert.That(result.CommandType).IsEqualTo(CommandType.Text);
        }

        [Test]
        public async Task StoredProcedure_CommandBuilder_BuildsCommandWithCorrectText()
        {
            var result = _db.StoredProcedure("COMMANDTEXT").Command;
            await Assert.That(result.CommandText).IsEqualTo("COMMANDTEXT");
        }

        [Test]
        public async Task StoredProcedure_CommandBuilder_BuildsCommandOfCorrectType()
        {
            var result = _db.StoredProcedure("").Command;
            await Assert.That(result.CommandType).IsEqualTo(CommandType.StoredProcedure);
        }

        [Test]
        public async Task Execute_ExecutesCommand()
        {
            _db.Execute("COMMANDTEXT");
            var fakeCommand = _fakeConnection.Commands.Single();
            await Assert.That(fakeCommand.CommandText).IsEqualTo("COMMANDTEXT");
            await Assert.That(fakeCommand.Mode).IsEqualTo(CommandMode.NonQuery);
        }
    }


    public class DbCommandBuilderTests
    {
        private SqlCommand _sqlCommand;
        private CommandBuilder _builder;

        public DbCommandBuilderTests()
        {
            _sqlCommand = new SqlCommand();
            _builder = new CommandBuilder(_sqlCommand, DbConfig.Default);
        }

        [After(Test)]
        public void Cleanup()
        {
            _builder.Dispose();
            _sqlCommand.Dispose();
        }

        [Test]
        public async Task WithParameter_AddsParameterWithCorrectNameAndValue()
        {
            _builder.WithParameter("myparam", "myvalue");
            await Assert.That(_sqlCommand.Parameters.Count).IsEqualTo(1);
            await Assert.That(_sqlCommand.Parameters[0].ParameterName).IsEqualTo("myparam");
            await Assert.That(_sqlCommand.Parameters[0].Value).IsEqualTo("myvalue");
        }

        [Test]
        public async Task WithParameters_AnonymousObject_AddsParameterWithCorrectNameAndValue()
        {
            _builder.WithParameters(new
            {
                myparam1 = "myvalue",
                myparam2 = 999
            });
            await Assert.That(_sqlCommand.Parameters.Count).IsEqualTo(2);
            await Assert.That(_sqlCommand.Parameters[0].ParameterName).IsEqualTo("myparam1");
            await Assert.That(_sqlCommand.Parameters[0].Value).IsEqualTo("myvalue");
            await Assert.That(_sqlCommand.Parameters[1].ParameterName).IsEqualTo("myparam2");
            await Assert.That(_sqlCommand.Parameters[1].Value).IsEqualTo(999);
        }

        [Test]
        public async Task WithTimeout_SetsCommandTimeOut()
        {
            var timeout = TimeSpan.FromMinutes(42);
            _builder.WithTimeout(timeout);
            await Assert.That(TimeSpan.FromSeconds(_sqlCommand.CommandTimeout)).IsEqualTo(timeout);
        }

        [Test]
        public async Task WithParameter_TableValued_SetsParameter()
        {
            var input = new[] { 1, 2, 3 };
            _builder.WithParameter("tableValuedParameter", input, "arrayOfInt");
            await Assert.That(_sqlCommand.Parameters.Count).IsEqualTo(1);
            await Assert.That(_sqlCommand.Parameters[0].ParameterName).IsEqualTo("tableValuedParameter");
            await Assert.That(_sqlCommand.Parameters[0].SqlDbType).IsEqualTo(SqlDbType.Structured);
            await Assert.That(_sqlCommand.Parameters[0].TypeName).IsEqualTo("arrayOfInt");
        }

        [Test]
        public async Task OfType_SetsCommandType()
        {
            _builder.OfType(CommandType.StoredProcedure);
            await Assert.That(_sqlCommand.CommandType).IsEqualTo(CommandType.StoredProcedure);
        }

        [Test]
        public async Task WithCommandText_SetsCommandText()
        {
            var text = "SELECT 42 FROM DUAL";
            _builder.WithCommandText(text);
            await Assert.That(_sqlCommand.CommandText).IsEqualTo(text);
        }
    }
}
